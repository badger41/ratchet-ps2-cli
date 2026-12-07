using System.Buffers.Binary;
using System.Text;

namespace RatchetPs2.Core.Disc;

public sealed record Iso9660File(string Path, long Offset, int Length);

public static class Iso9660FileReader
{
	public static IReadOnlyList<Iso9660File> ReadDirectory(Stream source)
	{
		ArgumentNullException.ThrowIfNull(source);
		if (!source.CanRead || !source.CanSeek)
			throw new ArgumentException("The ISO stream must be readable and seekable.", nameof(source));
		var descriptor = ReadRange(source, 16L * 2048, 2048);
		if (descriptor[0] != 1 || descriptor[6] != 1 || !descriptor.AsSpan(1, 5).SequenceEqual("CD001"u8))
			throw new InvalidDataException("Missing ISO 9660 primary volume descriptor.");
		var files = new List<Iso9660File>();
		Walk(source, descriptor.AsSpan(156, 34).ToArray(), "", new HashSet<long>(), files, 0);
		return files;
	}

	public static byte[] ReadFile(Stream source, string path)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(path);
		var entry = ReadDirectory(source).FirstOrDefault(file => file.Path.Equals(path, StringComparison.OrdinalIgnoreCase))
			?? throw new InvalidDataException($"ISO does not contain '{path}'.");
		return ReadRange(source, entry.Offset, entry.Length);
	}

	private static void Walk(Stream source, byte[] directoryRecord, string parent,
		HashSet<long> visited, List<Iso9660File> files, int depth)
	{
		var offset = (long)UInt32(directoryRecord, 2) * 2048;
		var size = UInt32(directoryRecord, 10);
		if (depth > 32 || size == 0 || size > 16 * 1024 * 1024 || !visited.Add(offset))
			throw new InvalidDataException("Invalid or cyclic ISO directory.");
		var bytes = ReadRange(source, offset, (int)size);
		var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		for (var position = 0; position < bytes.Length;)
		{
			var length = bytes[position];
			if (length == 0)
			{
				position = (position / 2048 + 1) * 2048;
				continue;
			}
			if (length < 34 || length > bytes.Length - position || position % 2048 + length > 2048)
				throw new InvalidDataException("Invalid ISO directory record.");
			var record = bytes.AsSpan(position, length).ToArray();
			position += length;
			if (33 + record[32] > length)
				throw new InvalidDataException("Invalid ISO filename length.");
			if (record[32] == 1 && record[33] <= 1) continue;
			var name = Encoding.ASCII.GetString(record, 33, record[32]).Split(';')[0];
			if (name.Length == 0 || name is "." or ".." || name.EndsWith(".", StringComparison.Ordinal) || name.EndsWith(" ", StringComparison.Ordinal)
				|| name.Any(c => c < 32 || "/\\:<>\"|?*".Contains(c)) || !names.Add(name))
				throw new InvalidDataException("Unsafe or duplicate ISO filename.");
			if (record[1] != 0 || record[26] != 0 || record[27] != 0 || (record[25] & 0x80) != 0)
				throw new InvalidDataException("Extended, interleaved, and multi-extent ISO files are not supported.");
			var path = parent.Length == 0 ? name : parent + "/" + name;
			if ((record[25] & 2) != 0)
				Walk(source, record, path, visited, files, depth + 1);
			else
			{
				var fileOffset = (long)UInt32(record, 2) * 2048;
				var fileLength = UInt32(record, 10);
				if (fileLength > int.MaxValue || fileOffset > source.Length || fileLength > source.Length - fileOffset)
					throw new InvalidDataException("ISO file exceeds the source image.");
				files.Add(new(path, fileOffset, (int)fileLength));
			}
		}
	}

	private static byte[] ReadRange(Stream source, long offset, int length)
	{
		if (offset < 0 || length < 0 || offset > source.Length || length > source.Length - offset)
			throw new InvalidDataException("ISO range exceeds the source image.");
		var bytes = new byte[length];
		source.Position = offset;
		source.ReadExactly(bytes);
		return bytes;
	}

	private static uint UInt32(byte[] bytes, int offset) =>
		BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
}
