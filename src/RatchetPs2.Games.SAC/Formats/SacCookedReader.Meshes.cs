using System.Numerics;
using RatchetPs2.Core.Gltf;
using static RatchetPs2.Core.IO.BinaryAssetReader;

namespace RatchetPs2.Games.SAC.Formats;

public sealed partial class SacCookedReader
{
	private sealed record VifStream(int Address, int Bits, int Components, int[][] Values, int[] Row, int Mode);

	private IReadOnlyList<IReadOnlyList<VifStream>> Packets(int start, int size)
	{
		Bounds(_bytes, start, size); var end = start + size;
		var packets = new List<IReadOnlyList<VifStream>>(); var packet = new List<VifStream>(); var row = new int[4]; var mode = 0;
		while (start < end)
		{
			if (end - start < 4) throw new InvalidDataException("Truncated SAC VIF command.");
			var code = U32(start); start += 4;
			var command = (int)((code >> 24) & 127); var count = (int)((code >> 16) & 255); if (count == 0) count = 256;
			var immediate = (int)(code & 65535);
			if ((command & 0x60) == 0x60)
			{
				var components = ((command >> 2) & 3) + 1;
				var bits = (command & 3) switch { 0 => 32, 1 => 16, 2 => 8, _ => 5 };
				var length = bits == 5 ? count * 2 : count * components * bits / 8;
				if (length > end - start) throw new InvalidDataException("Truncated SAC VIF vectors.");
				var values = new int[count][];
				for (var i = 0; i < count; i++)
				{
					if (bits == 5)
					{
						var value = UInt16(_bytes, start + i * 2);
						values[i] = [(value & 31) * 8, ((value >> 5) & 31) * 8, ((value >> 10) & 31) * 8, (value >> 15) * 128];
					}
					else
					{
						values[i] = new int[components];
						for (var j = 0; j < components; j++)
						{
							var p = start + (i * components + j) * bits / 8;
							values[i][j] = bits == 32 ? Int32(_bytes, p) : bits == 16
								? (immediate & 0x4000) != 0 ? UInt16(_bytes, p) : unchecked((short)UInt16(_bytes, p))
								: (immediate & 0x4000) != 0 ? _bytes[p] : unchecked((sbyte)_bytes[p]);
						}
					}
				}
				packet.Add(new(immediate & 1023, bits, components, values, row.ToArray(), mode)); start += (length + 3) & ~3;
			}
			else if (command is 0x14 or 0x15 or 0x17) { if (packet.Count > 0) packets.Add(packet); packet = []; }
			else if (command == 0x30)
			{
				if (end - start < 16) throw new InvalidDataException("Truncated SAC VIF row.");
				for (var i = 0; i < 4; i++) row[i] = Int32(_bytes, start + i * 4); start += 16;
			}
			else if (command == 5) mode = immediate;
			else if (command is 0x20 or 0x31 or 0x4a or 0x50 or 0x51) start += command == 0x20 ? 4 : command == 0x31 ? 16 : command == 0x4a ? count * 8 : immediate * 16;
			else if (command is not (0 or 1 or 2 or 3 or 4 or 6 or 7 or 0x10 or 0x11 or 0x13)) throw new NotSupportedException($"Unsupported SAC VIF command {command:x2}.");
			if (start > end) throw new InvalidDataException("SAC VIF command exceeds its display list.");
		}
		if (packet.Count > 0) packets.Add(packet);
		return packets;
	}

	private static RenderMesh? DecodePacket(IReadOnlyList<VifStream> packet, int[] palette, int boneCount, int material, int lod, int part)
	{
		var streams = new Dictionary<int, VifStream>(); foreach (var stream in packet) streams[stream.Address] = stream;
		if (!streams.TryGetValue(0, out var header) || header.Values.Length != 2) return null;
		if (!streams.TryGetValue(4, out var position) || position.Components != 3) throw new InvalidDataException("Unknown SAC packet position layout.");
		streams.TryGetValue(2, out var uv); streams.TryGetValue(3, out var normal);
		var count = position.Values.Length;
		if (uv is null || uv.Components < 2 || uv.Values.Length != count || normal is not null && normal.Values.Length != count)
			throw new InvalidDataException("SAC packet attribute counts differ.");
		var bias = header.Values[1].Length >= 4 ? BitConverter.Int32BitsToSingle(header.Values[1][3]) : 0;
		var positions = position.Values.Select(v =>
		{
			if (position.Bits == 32) return new Vector3(BitConverter.Int32BitsToSingle(v[0]), BitConverter.Int32BitsToSingle(v[1]), BitConverter.Int32BitsToSingle(v[2]));
			if (position.Mode != 1) throw new NotSupportedException("Unknown SAC quantized position encoding.");
			return new Vector3(BitConverter.Int32BitsToSingle(unchecked(v[0] + position.Row[0])) + bias,
				BitConverter.Int32BitsToSingle(unchecked(v[1] + position.Row[1])) + bias, BitConverter.Int32BitsToSingle(unchecked(v[2] + position.Row[2])) + bias);
		}).ToArray();
		var texCoords = uv.Values.Select(v => new Vector2(v[0], uv.Components == 2 ? v[1] & ~1 : v[1]) / 4096).ToArray();
		var skin = palette.Length > 0 && boneCount > 0 && uv.Components == 3;
		if (skin && (normal is null || normal.Components < 4)) throw new InvalidDataException("Missing SAC skin normals.");
		var indices = new List<uint>();
		for (var i = 2; i < count; i++)
		{
			var skip = skin ? (normal!.Values[i][^1] & 0x8000) != 0 : uv.Components == 4 ? (uv.Values[i][3] & 0x8000) != 0 : (uv.Values[i][1] & 1) == 0;
			if (skip) continue;
			indices.Add((uint)(i % 2 == 0 ? i - 2 : i - 1)); indices.Add((uint)(i % 2 == 0 ? i - 1 : i - 2)); indices.Add((uint)i);
		}
		var colors = Array.Empty<Vector4>(); var normals = Array.Empty<Vector3>(); var weights = Array.Empty<float[]>();
		if (normal is not null && normal.Bits is 5 or 8 && normal.Components == 4)
			colors = normal.Values.Select(v => new Vector4(v[0] / 128f, v[1] / 128f, v[2] / 128f, Math.Clamp(v[3] / 128f, 0, 1))).ToArray();
		else if (normal is not null && normal.Bits == 16 && normal.Components == 3)
			normals = normal.Values.Select(v => new Vector3(v[0], v[1], v[2]) / 32768).ToArray();
		if (skin)
		{
			normals = normal!.Values.Select(v => new Vector3(v[0], v[1], v[2]) / 32767).ToArray();
			weights = new float[count][];
			for (var i = 0; i < count; i++)
			{
				var first = (uv.Values[i][2] & 255) / 4; var second = (normal.Values[i][3] & 255) / 4; var weight = (uv.Values[i][2] & 0xff00) / 32768f;
				if (first >= palette.Length || second >= palette.Length || palette[first] >= boneCount || palette[second] >= boneCount || weight > 1)
					throw new InvalidDataException("Invalid SAC skin palette index or weight.");
				weights[i] = new float[palette.Length]; weights[i][first] += weight; weights[i][second] += 1 - weight;
			}
		}
		return new(material, lod, part, positions, texCoords, normals, colors, indices.ToArray(), skin ? palette.Select(v => v < boneCount ? v : 0).ToArray() : [], weights);
	}

	private RenderMesh ReadRawMesh(SacChunk sub, int[] palette, int boneCount, int material, int lod, int part)
	{
		var header = Require(sub, "MHDR"); var h = header.Offset + 8; var count = UInt16(_bytes, h + 1);
		var vertex = Require(sub, "MVTX"); var attributes = new Dictionary<int, float[][]>();
		for (var p = h + 27; p < header.Offset + header.Length - 9; p += 10)
		{
			var usage = _bytes[p]; if (usage is not (0 or 1 or 2 or 3 or 5 or 9)) continue;
			var type = _bytes[p + 2]; var components = _bytes[p + 3]; var stride = _bytes[p + 5]; var offset = Int32(_bytes, p + 6);
			var size = type == 0 ? 4 : type == 3 ? 2 : type is 2 or 4 ? 1 : throw new NotSupportedException($"Unsupported SAC vertex declaration {type}.");
			if (components is < 1 or > 4 || offset < 0) throw new InvalidDataException("Invalid SAC vertex declaration.");
			if (usage is 0 or 3 && components < 3 || usage == 5 && components < 2) throw new InvalidDataException("Incomplete SAC vertex attribute.");
			var rows = new float[count][];
			for (var i = 0; i < count; i++)
			{
				var source = checked(vertex.Offset + 8 + i * stride + offset);
				if (source > vertex.Offset + vertex.Length - size * components) throw new InvalidDataException("Raw SAC vertex exceeds its buffer.");
				rows[i] = new float[components];
				for (var j = 0; j < components; j++) rows[i][j] = type == 0 ? Float(_bytes, source + j * size) : type == 3 ? unchecked((short)UInt16(_bytes, source + j * size)) : _bytes[source + j];
			}
			attributes[usage] = rows;
		}
		if (!attributes.TryGetValue(0, out var positions) || positions.Any(v => v.Length < 3)) throw new InvalidDataException("Missing SAC raw vertex positions.");
		var indexChunk = Require(sub, "MIDX");
		if ((indexChunk.Length - 8) % 2 != 0) throw new InvalidDataException("Invalid SAC raw index length.");
		var strip = Enumerable.Range(0, (indexChunk.Length - 8) / 2).Select(i => UInt16(_bytes, indexChunk.Offset + 8 + i * 2)).ToArray();
		var indices = new List<uint>();
		for (var i = 2; i < strip.Length; i++)
		{
			var a = strip[i - 2]; var b = strip[i - 1]; var c = strip[i]; if (a == b || a == c || b == c) continue;
			if (a >= count || b >= count || c >= count) throw new InvalidDataException("SAC raw index exceeds its vertex table.");
			indices.Add((uint)(i % 2 == 0 ? a : c)); indices.Add((uint)b); indices.Add((uint)(i % 2 == 0 ? c : a));
		}
		var skin = boneCount > 0 && attributes.ContainsKey(1) && attributes.ContainsKey(2);
		var weights = new float[skin ? count : 0][];
		if (skin)
			for (var i = 0; i < count; i++)
			{
				weights[i] = new float[palette.Length]; var source = attributes[1][i]; var joints = attributes[2][i];
				for (var j = 0; j < Math.Min(source.Length, joints.Length); j++)
				{
					if (source[j] == 0) continue; var joint = (int)joints[j];
					if (joint < 0 || joint >= palette.Length || palette[joint] >= boneCount) throw new InvalidDataException("Invalid SAC raw bone palette.");
					weights[i][joint] += source[j] / 255;
				}
				var total = weights[i].Sum(); if (total <= 0) throw new InvalidDataException("SAC vertex has no skin weights.");
				for (var j = 0; j < weights[i].Length; j++) weights[i][j] /= total;
			}
		return new(material, lod, part, positions.Select(v => new Vector3(v[0], v[1], v[2])).ToArray(),
			attributes.TryGetValue(5, out var uv) ? uv.Select(v => new Vector2(v[0], v[1])).ToArray() : [],
			attributes.TryGetValue(3, out var normals) ? normals.Select(v => new Vector3(v[0], v[1], v[2])).ToArray() : [],
			[], indices.ToArray(), skin ? palette.Select(v => v < boneCount ? v : 0).ToArray() : [], weights);
	}
}
