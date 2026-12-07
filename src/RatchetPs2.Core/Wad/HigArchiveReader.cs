using System.Buffers.Binary;
using System.Text;
using RatchetPs2.Core.Wad.Models;

namespace RatchetPs2.Core.Wad;

public sealed record HigArchiveLayout(int CrcOffset, int PayloadSizeOffset, int PackedSizeOffset, int SectionTableEnd);

public static class HigArchiveReader
{
	public const int HeaderSize = 0xc0;

	public static byte[] Decompress(byte[] archive, HigArchiveLayout layout)
	{
		ArgumentNullException.ThrowIfNull(archive);
		ValidateLayout(layout);
		if (archive.Length < HeaderSize || !archive.AsSpan(0, 4).SequenceEqual("HIG!"u8))
			throw new InvalidDataException("Expected a HIG archive.");
		var expected = UInt32(archive, layout.PayloadSizeOffset);
		if (expected > 512 * 1024 * 1024 || UInt32(archive, layout.PackedSizeOffset) != archive.Length - HeaderSize)
			throw new InvalidDataException("Invalid HIG archive sizes.");
		var output = new byte[(int)expected];
		var inputPosition = HeaderSize;
		var outputPosition = 0;
		ReadRaw(archive, ref inputPosition, output, ref outputPosition);
		while (inputPosition < archive.Length)
		{
			var first = ReadByte(archive, ref inputPosition);
			var second = ReadByte(archive, ref inputPosition);
			int length, distance, post;
			if ((first & 0xe0) < 0xc0)
			{
				length = (first >> 5) + 4;
				distance = ((first << 6) & 0x300) | second;
				post = first & 3;
			}
			else
			{
				var third = ReadByte(archive, ref inputPosition);
				if ((first & 0xe0) == 0xc0)
				{
					length = (first & 0x1f) + 4;
					distance = ((second << 6) & 0x3f00) | third;
					post = second & 3;
				}
				else if ((first & 0x0f) != 0)
				{
					length = (first & 0x0f) + 3;
					distance = ((first & 0x10) << 10) | ((second & 0xfc) << 6) | third;
					post = second & 3;
				}
				else
				{
					var fourth = ReadByte(archive, ref inputPosition);
					length = second + 0x12;
					if (second == 0)
					{
						length = (third << 8) | fourth;
						third = ReadByte(archive, ref inputPosition);
						fourth = ReadByte(archive, ref inputPosition);
					}
					distance = ((first & 0x10) << 10) | ((third & 0xfc) << 6) | fourth;
					post = third & 3;
				}
			}
			if (distance == 0 || distance > outputPosition || length > output.Length - outputPosition)
				throw new InvalidDataException("Invalid TJZIP dictionary reference.");
			for (var index = 0; index < length; index++)
			{
				output[outputPosition] = output[outputPosition - distance];
				outputPosition++;
			}
			if (inputPosition == archive.Length && outputPosition == output.Length) break;
			if (post == 0) ReadRaw(archive, ref inputPosition, output, ref outputPosition);
			else if (post != 3) CopyRaw(archive, ref inputPosition, output, ref outputPosition, post);
		}
		if (outputPosition != output.Length)
			throw new InvalidDataException("TJZIP output length does not match the HIG header.");
		if (RatchetPs2.Core.IO.Crc32.Compute(output, 0) != UInt32(archive, layout.CrcOffset))
			throw new InvalidDataException("HIG archive CRC does not match its decompressed payload.");
		return output;
	}

	public static IReadOnlyList<PackedFile> Unpack(byte[] archive, HigArchiveLayout layout, bool originalLayout = false)
		=> UnpackPayload(archive, Decompress(archive, layout), layout, originalLayout);

	public static IReadOnlyList<PackedFile> UnpackPayload(byte[] archive, byte[] payload, HigArchiveLayout layout, bool originalLayout = false)
	{
		ArgumentNullException.ThrowIfNull(archive);
		ValidateLayout(layout);
		ArgumentNullException.ThrowIfNull(payload);
		if (archive.Length < HeaderSize || !archive.AsSpan(0, 4).SequenceEqual("HIG!"u8)
			|| UInt32(archive, layout.PayloadSizeOffset) != payload.Length) throw new InvalidDataException("Invalid HIG header or payload size.");
		var files = new List<PackedFile>
		{
			new(originalLayout ? "header.bin" : "level_wad/header.bin", archive.AsSpan(0, HeaderSize).ToArray(), "application/octet-stream"),
			new(originalLayout ? "payload.bin" : "assets/asset_wad.bin", payload, "application/octet-stream")
		};
		var sections = new Dictionary<int, int>();
		for (var slot = 4; slot < layout.SectionTableEnd; slot += 4)
		{
			var offset = UInt32(archive, slot);
			if (offset == 0) continue;
			if (offset < HeaderSize || offset >= HeaderSize + payload.Length)
				throw new InvalidDataException("HIG section offset exceeds the decompressed archive.");
			if (!sections.ContainsKey((int)offset)) sections.Add((int)offset, slot);
		}
		var offsets = sections.Keys.OrderBy(offset => offset).ToArray();
		for (var index = 0; index < offsets.Length; index++)
		{
			var start = offsets[index];
			var end = index + 1 < offsets.Length ? offsets[index + 1] : HeaderSize + payload.Length;
			files.Add(new($"{(originalLayout ? "sections" : "level_wad/sections")}/{start:x8}_slot_{sections[start]:x2}.bin",
				payload.AsSpan(start - HeaderSize, end - start).ToArray(), "application/octet-stream"));
		}
		if (!originalLayout) AddAssets(files, payload);
		return files;
	}

	private static void AddAssets(List<PackedFile> files, byte[] payload)
	{
		// HIG asset records contain a signature, a 96-byte source name, type and
		// payload length in a 0xc0-byte header. Records are 16-byte aligned.
		for (var offset = 0; offset <= payload.Length - HeaderSize; offset += 16)
		{
			var drive = payload[offset + 4];
			if (!((drive >= 'A' && drive <= 'Z') || (drive >= 'a' && drive <= 'z'))
				|| payload[offset + 5] != ':' || payload[offset + 6] != '\\') continue;
			var type = UInt32(payload, offset + 100);
			var size = UInt32(payload, offset + 104);
			if (type > 100 || size == 0 || size > payload.Length - offset - HeaderSize) continue;
			var source = Encoding.ASCII.GetString(payload, offset + 4, 96).Split('\0')[0];
			if (source.Any(c => c < 32 || c > 126)) continue;
			var name = source.Replace('\\', '/').Split('/').Last();
			name = new string(name.Select(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-' ? c : '_').ToArray());
			if (name.Length == 0 || name is "." or "..") name = "asset.bin";
			var root = type switch
			{
				0 => "tfrag", 1 => "skybox", 2 => "collision", 3 => "gameplay",
				4 => "sound", 5 => "moby", 6 => "tie", 7 => "shrub",
				8 => "textures", 9 => "fx/textures", _ => "assets/unknown"
			};
			var path = $"{root}/{UInt32(payload, offset):x8}_{offset:x8}";
			files.Add(new($"{path}/record.bin", payload.AsSpan(offset, HeaderSize).ToArray(), "application/octet-stream"));
			files.Add(new($"{path}/data_{name.TrimEnd('.', ' ')}", payload.AsSpan(offset + HeaderSize, (int)size).ToArray(), "application/octet-stream"));
			// Embedded paths within this asset's data are not additional records.
			offset += (HeaderSize + (int)size - 1) / 16 * 16;
		}
	}

	private static void ValidateLayout(HigArchiveLayout layout)
	{
		ArgumentNullException.ThrowIfNull(layout);
		if (layout.CrcOffset < 4 || layout.CrcOffset > HeaderSize - 4
			|| layout.PayloadSizeOffset < 4 || layout.PayloadSizeOffset > HeaderSize - 4
			|| layout.PackedSizeOffset < 4 || layout.PackedSizeOffset > HeaderSize - 4
			|| layout.SectionTableEnd < 4 || layout.SectionTableEnd > HeaderSize || layout.SectionTableEnd % 4 != 0)
			throw new ArgumentException("Invalid HIG header layout.", nameof(layout));
	}

	private static int ReadByte(byte[] input, ref int position)
	{
		if (position >= input.Length) throw new InvalidDataException("Truncated TJZIP stream.");
		return input[position++];
	}

	private static void ReadRaw(byte[] input, ref int inputPosition, byte[] output, ref int outputPosition)
	{
		var code = ReadByte(input, ref inputPosition);
		var length = code == 0
			? ReadByte(input, ref inputPosition) | (ReadByte(input, ref inputPosition) << 8)
			: code + 2;
		CopyRaw(input, ref inputPosition, output, ref outputPosition, length);
	}

	private static void CopyRaw(byte[] input, ref int inputPosition, byte[] output, ref int outputPosition, int length)
	{
		if (length > input.Length - inputPosition || length > output.Length - outputPosition)
			throw new InvalidDataException("TJZIP literal range exceeds the input or output.");
		input.AsSpan(inputPosition, length).CopyTo(output.AsSpan(outputPosition));
		inputPosition += length;
		outputPosition += length;
	}

	private static uint UInt32(byte[] bytes, int offset) =>
		BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
}
