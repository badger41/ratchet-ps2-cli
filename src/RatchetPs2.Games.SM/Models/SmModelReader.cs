using RatchetPs2.Core.Gltf;
using System.Numerics;
using System.Text;
using static RatchetPs2.Core.IO.BinaryAssetReader;

namespace RatchetPs2.Games.SM.Models;

public sealed record SmModel(int Variant, IReadOnlyList<RenderMaterial> Materials, IReadOnlyList<RenderMesh> Meshes,
	IReadOnlyList<RenderBone> Bones, int DefaultLod);

public static class SmModelReader
{
	public static SmModel Read(byte[] bytes)
	{
		ArgumentNullException.ThrowIfNull(bytes);
		Bounds(bytes, 0, 60);
		if (Int32(bytes, 0) != 0x10001) throw new InvalidDataException("Expected an SM PS2 GDE mesh.");
		var variant = Int32(bytes, 4);
		var data = Int32(bytes, 28);
		Bounds(bytes, data, 48);
		var materials = ReadMaterials(bytes);
		var meshes = new List<RenderMesh>();
		var bones = new List<RenderBone>();
		if (variant == 0x10000004)
		{
			if (Int32(bytes, data) != 3) throw new NotSupportedException("Unsupported SM static mesh version.");
			var count = Int32(bytes, data + 4);
			if (count is < 1 or > 7) throw new InvalidDataException("Invalid SM static LOD count.");
			for (var lod = 0; lod < count; lod++)
			{
				var row = data + 8 + lod * 36;
				Bounds(bytes, row, 36);
				var scale = Float(bytes, row + 4) / 32768 * 0.01f;
				var packets = Int32(bytes, row + 12);
				var table = Int32(bytes, row + 16);
				Bounds(bytes, table, checked(packets * 12));
				for (var i = 0; i < packets; i++)
				{
					var p = table + i * 12;
					AddPackets(meshes, bytes, Int32(bytes, p + 8), Int32(bytes, p + 4), scale, bytes[p + 2], lod, bytes[p + 3]);
				}
				AddDeferred(meshes, bytes, Int32(bytes, row + 24), UInt16(bytes, row + 20), lod, 0);
			}
		}
		else if (variant == 0x10000003)
		{
			if (Int32(bytes, data) != 2) throw new NotSupportedException("Unsupported SM shrub version.");
			AddPackets(meshes, bytes, Int32(bytes, data + 40), Int32(bytes, data + 36), Float(bytes, data + 8) / 32768 * 0.01f, 0, 0, 0);
		}
		else if (variant == 0x10000000)
		{
			if (Int32(bytes, data) != 3) throw new NotSupportedException("Unsupported SM scene mesh version.");
			var count = Int32(bytes, data + 16);
			var table = Int32(bytes, data + 20);
			Bounds(bytes, table, checked(count * 8));
			for (var i = 0; i < count; i++)
			{
				var row = table + i * 8;
				var material = UInt16(bytes, row);
				var parts = UInt16(bytes, row + 2);
				var partTable = Int32(bytes, row + 4);
				Bounds(bytes, partTable, checked(parts * 16));
				for (var j = 0; j < parts; j++)
				{
					var p = partTable + j * 16;
					var part = UInt16(bytes, p);
					var packets = UInt16(bytes, p + 2);
					var packetTable = Int32(bytes, p + 4);
					Bounds(bytes, packetTable, checked(packets * 24));
					for (var k = 0; k < packets; k++)
					{
						var q = packetTable + k * 24;
						if (UInt16(bytes, q + 2) != 0)
							AddPackets(meshes, bytes, Int32(bytes, q + 4), UInt16(bytes, q + 2), Float(bytes, data + 4) * 0.01f, material, 0, part, scene: true);
					}
					AddDeferred(meshes, bytes, Int32(bytes, p + 12), UInt16(bytes, p + 8), 0, part);
				}
			}
		}
		else if (variant == 0x10000001)
		{
			if (Int32(bytes, data) != 2) throw new NotSupportedException("Unsupported SM skin version.");
			ReadBones(bones, bytes, Int32(bytes, 32), Float(bytes, data + 16));
			for (var lod = 0; lod < 6; lod++)
			{
				var command = Int32(bytes, data + 24 + lod * 4);
				if (command == 0) continue;
				var material = 0;
				var part = 0;
				var slots = new int[6];
				var ended = false;
				for (var i = 0; i < 100000; i++)
				{
					var word = unchecked((uint)Int32(bytes, command));
					command += 4;
					var op = word >> 24;
					if (op == 0xfe) { ended = true; break; }
					if (op == 0xfc) material = (int)(word & 15);
					else if (op == 0xf9) part = (int)(word & 15);
					else if (op is 0xfa or 0xfb)
					{
						var slot = (int)((word >> 16) & 15);
						var bone = (int)(word & 65535);
						if (slot >= slots.Length || bone >= bones.Count) throw new InvalidDataException("Invalid SM bone slot.");
						slots[slot] = bone;
					}
					else if (op == 1)
					{
						var p = (int)(word & 0xffffff);
						AddPackets(meshes, bytes, Int32(bytes, p + 12), Int32(bytes, p + 8), Float(bytes, data + 16) / 16384,
							material, lod, part, slots: slots, skinUv: new(Float(bytes, data + 8), -Float(bytes, data + 12)));
					}
				}
				if (!ended) throw new InvalidDataException("Unterminated SM skin command stream.");
			}
		}
		else throw new NotSupportedException($"Unsupported SM mesh variant 0x{variant:x8}.");
		if (meshes.Count == 0) throw new InvalidDataException("SM mesh has no drawable triangles.");
		foreach (var mesh in meshes)
		{
			if (mesh.Material < 0 || mesh.Material >= materials.Count) throw new InvalidDataException("SM material index exceeds its table.");
			if (mesh.Positions.Any(p => !float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)
				|| MathF.Abs(p.X) >= 10000000 || MathF.Abs(p.Y) >= 10000000 || MathF.Abs(p.Z) >= 10000000))
				throw new InvalidDataException("Invalid SM vertex coordinates.");
		}
		var bestLod = meshes.GroupBy(mesh => mesh.Lod).OrderByDescending(group => group.Sum(mesh => mesh.Indices.Length)).First().Key;
		return new(variant, materials, meshes, bones, bestLod);
	}

	private static List<RenderMaterial> ReadMaterials(byte[] bytes)
	{
		var count = Int32(bytes, 8);
		var table = Int32(bytes, 12);
		var textureCount = Int32(bytes, 16);
		var textures = Int32(bytes, 20);
		Bounds(bytes, table, checked(count * 248));
		Bounds(bytes, textures, checked(textureCount * 20));
		var materials = new List<RenderMaterial>();
		for (var i = 0; i < count; i++)
		{
			var p = table + i * 248;
			uint? signature = null;
			var layers = Int32(bytes, p + 108);
			if (layers > 0 && UInt16(bytes, p + 112) != 0)
			{
				var index = UInt16(bytes, p + 116);
				if (index < textureCount) signature = unchecked((uint)Int32(bytes, textures + index * 20));
			}
			var test = layers > 0 ? bytes[p + 165] : 2;
			materials.Add(new(Encoding.ASCII.GetString(bytes, p, 96).Split('\0')[0], signature,
				(Int32(bytes, p + 104) & 1) != 0, test == 1 ? 0.5f : test == 0 ? 0 : -1));
		}
		return materials;
	}

	private sealed record VifStream(int Address, int Bits, int Components, int[][] Values);

	private static List<List<VifStream>> ReadVif(byte[] bytes, int offset, int size)
	{
		Bounds(bytes, offset, size);
		var end = offset + size;
		var groups = new List<List<VifStream>>();
		var group = new List<VifStream>();
		while (offset < end)
		{
			if (end - offset < 4) throw new InvalidDataException("Truncated SM VIF command.");
			var code = unchecked((uint)Int32(bytes, offset)); offset += 4;
			var command = (int)((code >> 24) & 127);
			var count = (int)((code >> 16) & 255); if (count == 0) count = 256;
			var immediate = (int)(code & 65535);
			if ((command & 0x60) == 0x60)
			{
				var components = ((command >> 2) & 3) + 1;
				var bits = (command & 3) switch { 0 => 32, 1 => 16, 2 => 8, _ => throw new NotSupportedException("Packed SM VIF vectors are not supported.") };
				var length = count * components * bits / 8;
				if (length > end - offset) throw new InvalidDataException("Truncated SM VIF vectors.");
				var values = new int[count][];
				for (var i = 0; i < count; i++)
				{
					values[i] = new int[components];
					for (var j = 0; j < components; j++)
					{
						var p = offset + (i * components + j) * bits / 8;
						values[i][j] = bits == 32 ? Int32(bytes, p) : bits == 16
							? (immediate & 0x4000) != 0 ? UInt16(bytes, p) : unchecked((short)UInt16(bytes, p))
							: (immediate & 0x4000) != 0 ? bytes[p] : unchecked((sbyte)bytes[p]);
					}
				}
				group.Add(new(immediate & 0x3ff, bits, components, values));
				offset += (length + 3) & ~3;
			}
			else if (command is 0x14 or 0x15 or 0x17)
			{
				if (group.Count > 0) groups.Add(group);
				group = [];
			}
			else if (command is 0x20 or 0x30 or 0x31 or 0x4a or 0x50 or 0x51)
				offset += command == 0x20 ? 4 : command is 0x30 or 0x31 ? 16 : command == 0x4a ? count * 8 : immediate * 16;
			else if (command is not (0 or 1 or 2 or 3 or 4 or 5 or 6 or 7 or 0x10 or 0x11 or 0x13))
				throw new NotSupportedException($"Unsupported SM VIF command 0x{command:x2}.");
			if (offset > end) throw new InvalidDataException("SM VIF command exceeds its packet.");
		}
		if (group.Count > 0) groups.Add(group);
		return groups;
	}

	private static void AddPackets(List<RenderMesh> meshes, byte[] bytes, int offset, int size, float scale,
		int material, int lod, int part, bool scene = false, int[]? slots = null, Vector2 skinUv = default)
	{
		if (!float.IsFinite(scale) || scale <= 0) throw new InvalidDataException("Invalid SM vertex scale.");
		foreach (var group in ReadVif(bytes, offset, size))
		{
			var position = group.FirstOrDefault(s => s.Components == (scene ? 4 : 3) && s.Bits == 16);
			if (position is null) continue;
			var count = position.Values.Length;
			var positions = position.Values.Select(v => new Vector3(v[0] - (slots is null ? 0 : 16384), v[1] - (slots is null ? 0 : 16384), v[2] - (slots is null ? 0 : 16384)) * scale).ToArray();
			var uv = group.FirstOrDefault(s => s.Address == (slots is null ? 1 : 3) && s.Bits == 16);
			var normal = group.FirstOrDefault(s => !scene && s.Address == 2 && s.Bits == 8);
			var color = group.FirstOrDefault(s => slots is null && s.Address == (scene ? 2 : 3) && s.Bits == 8);
			if (uv is not null && (uv.Values.Length != count || uv.Components < 2)
				|| normal is not null && (normal.Values.Length != count || normal.Components < 3)
				|| color is not null && (color.Values.Length != count || color.Components < 4)) throw new InvalidDataException("SM vertex stream counts differ.");
			var texCoords = uv is null ? [] : uv.Values.Select(v => new Vector2(v[0], v[1]) / (scene ? 256 : 1024)).ToArray();
			var weights = Array.Empty<float[]>();
			if (slots is not null)
			{
				var weight = group.FirstOrDefault(s => s.Address == 1 && s.Bits == 8);
				if (weight is null || weight.Values.Length != count || weight.Components != 4 || uv is null || uv.Components != 4)
					throw new InvalidDataException("Missing SM skin weights.");
				weights = Enumerable.Range(0, count).Select(i => weight.Values[i].Select(v => (v & 255) / 127f)
					.Concat(uv.Values[i].Skip(2).Select(v => v / 127f)).ToArray()).ToArray();
				if (weights.Any(w => w.Any(v => v < 0) || MathF.Abs(w.Sum() - 1) > 0.025f)) throw new InvalidDataException("Invalid SM skin weights.");
				texCoords = texCoords.Select(v => new Vector2((v.X - 1) * skinUv.X, v.Y * skinUv.Y)).ToArray();
			}
			var indices = new List<uint>();
			for (var i = 2; i < count; i++)
			{
				var a = i % 2 == 0 ? i - 2 : i - 1;
				var b = i % 2 == 0 ? i - 1 : i - 2;
				if (positions[a] == positions[b] || positions[a] == positions[i] || positions[b] == positions[i]) continue;
				indices.Add((uint)a); indices.Add((uint)b); indices.Add((uint)i);
			}
			if (indices.Count == 0) continue;
			var normals = normal is null ? [] : normal.Values.Select(v => new Vector3(unchecked((sbyte)v[0]), unchecked((sbyte)v[1]), unchecked((sbyte)v[2])) / 127).ToArray();
			var colors = color is null ? [] : color.Values.Select(v => new Vector4((v[0] & 255) / 128f, (v[1] & 255) / 128f, (v[2] & 255) / 128f, Math.Min(1, (v[3] & 255) / 128f))).ToArray();
			meshes.Add(new(material, lod, part, positions, texCoords, normals, colors, indices.ToArray(), slots?.ToArray() ?? [], weights));
		}
	}

	private static void AddDeferred(List<RenderMesh> meshes, byte[] bytes, int table, int count, int lod, int part)
	{
		Bounds(bytes, table, checked(count * 32));
		for (var i = 0; i < count; i++)
		{
			var p = table + i * 32;
			var vertices = UInt16(bytes, p + 16) * 3;
			var offset = Int32(bytes, p + 28);
			Bounds(bytes, offset, checked(vertices * 48));
			if (vertices == 0) continue;
			var positions = new Vector3[vertices]; var uv = new Vector2[vertices]; var colors = new Vector4[vertices];
			for (var j = 0; j < vertices; j++)
			{
				var q = offset + j * 48;
				positions[j] = new Vector3(Float(bytes, q + 32), Float(bytes, q + 36), Float(bytes, q + 40)) * 0.01f;
				uv[j] = new(Float(bytes, q), Float(bytes, q + 4));
				colors[j] = new(Math.Max(0, Float(bytes, q + 16) / 128), Math.Max(0, Float(bytes, q + 20) / 128), Math.Max(0, Float(bytes, q + 24) / 128), Math.Clamp(Float(bytes, q + 28) / 128, 0, 1));
			}
			meshes.Add(new(Int32(bytes, p + 20), lod, part, positions, uv, [], colors, Enumerable.Range(0, vertices).Select(v => (uint)v).ToArray(), [], [], true));
		}
	}

	private static void ReadBones(List<RenderBone> bones, byte[] bytes, int offset, float scale)
	{
		if (Int32(bytes, offset) != 0x44444444) throw new InvalidDataException("Invalid SM skeleton header.");
		var count = Int32(bytes, offset + 4); var table = Int32(bytes, offset + 8); var defaults = Int32(bytes, offset + 12);
		if (count is < 1 or > 128) throw new InvalidDataException("Invalid SM bone count.");
		Bounds(bytes, table, count * 80); Bounds(bytes, defaults, count * 48);
		for (var i = 0; i < count; i++)
		{
			var p = table + i * 80; var d = defaults + i * 48; var parent = bytes[p + 68];
			if (parent != 255 && parent >= i) throw new InvalidDataException("Invalid SM skeleton hierarchy.");
			var matrix = Enumerable.Range(0, 16).Select(j => Float(bytes, p + j * 4)).ToArray();
			for (var j = 12; j < 15; j++) matrix[j] *= scale;
			var rotation = new Quaternion(Float(bytes, d), Float(bytes, d + 4), Float(bytes, d + 8), Float(bytes, d + 12));
			if (rotation.LengthSquared() < 0.000001f) throw new InvalidDataException("Invalid SM bone rotation.");
			bones.Add(new(parent == 255 ? -1 : parent, matrix, Quaternion.Normalize(rotation),
				new(Float(bytes, d + 16), Float(bytes, d + 20), Float(bytes, d + 24)),
				new Vector3(Float(bytes, d + 32), Float(bytes, d + 36), Float(bytes, d + 40)) / 800 * scale));
		}
	}
}
