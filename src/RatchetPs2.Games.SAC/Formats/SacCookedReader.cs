using System.Numerics;
using System.Text;
using RatchetPs2.Core.Gltf;
using RatchetPs2.Core.Textures.Png;
using static RatchetPs2.Core.IO.BinaryAssetReader;

namespace RatchetPs2.Games.SAC.Formats;

public sealed record SacChunk(string Tag, int Offset, int Length);
public sealed record SacGeometry(uint Signature, string Name, bool Skinned, int Offset, int Length);
public sealed record SacTexture(uint Signature, string Name, int Width, int Height, int Offset, int Length);
public sealed record SacInstance(uint Hash, uint GeometryHash, uint ParentHash, uint ParentPartHash, uint Flags, string Name, float[] Matrix);

public sealed partial class SacCookedReader
{
	private readonly byte[] _bytes;
	private readonly Dictionary<int, (int Offset, int Length)> _buffers = [];
	private readonly Dictionary<uint, SacChunk> _meshes = [];
	private readonly Dictionary<uint, RenderMaterial> _materials = [];
	private readonly int _block;
	public IReadOnlyList<SacChunk> Records { get; }
	public IReadOnlyList<SacGeometry> Geometries { get; }
	public IReadOnlyList<SacTexture> Textures { get; }

	public SacCookedReader(byte[] bytes)
	{
		ArgumentNullException.ThrowIfNull(bytes);
		Bounds(bytes, 0, 8);
		if (!bytes.AsSpan(0, 4).SequenceEqual("FORM"u8) || Int32(bytes, 4) != bytes.Length - 4)
			throw new InvalidDataException("Expected a SAC cooked FORM.");
		_bytes = bytes;
		Records = Chunks(8, bytes.Length - 8);
		var geometries = new List<SacGeometry>(); var textures = new List<SacTexture>();
		_block = -1;
		foreach (var chunk in Records)
		{
			if (chunk.Tag == "COOK")
			{
				if (chunk.Length < 12 || (chunk.Length - 12) % 12 != 0) throw new InvalidDataException("Invalid SAC buffer table.");
				for (var p = chunk.Offset + 12; p < chunk.Offset + chunk.Length; p += 12)
					_buffers.Add(Int32(bytes, p), (Int32(bytes, p + 4), Int32(bytes, p + 8)));
			}
			else if (chunk.Tag == "TBLK") _block = chunk.Offset + 8;
			else if (chunk.Tag == "TEXR")
			{
				var h = Header(chunk, "TXRH", 43);
				textures.Add(new(U32(h + 1), Text(h + 12, 31), UInt16(bytes, h + 5), UInt16(bytes, h + 7), chunk.Offset, chunk.Length));
			}
			else if (chunk.Tag == "MATL")
			{
				var h = Header(chunk, "MTLH", 81);
				_materials[U32(h + 21)] = new(Text(h + 25, 31), U32(h + 1), bytes[h + 57] is 2 or 3 or 4, bytes[h + 57] == 1 ? 0.5f : -1,
					new Vector4(bytes[h + 60], bytes[h + 61], bytes[h + 62], bytes[h + 63]) / 255);
			}
			else if (chunk.Tag == "MESH") _meshes.Add(U32(Header(chunk, "MSHH", 21) + 17), chunk);
			else if (chunk.Tag == "GEOB")
			{
				var h = Header(chunk, "GEOH", 68);
				geometries.Add(new(U32(h + 25), Text(h + 37, 31), Children(chunk).Any(child => child.Tag == "SKEL"), chunk.Offset, chunk.Length));
			}
		}
		foreach (var buffer in _buffers.Values)
		{
			if (_block < 0 || buffer.Offset < 0) throw new InvalidDataException("Missing SAC texture/mesh block.");
			Bounds(bytes, checked(_block + buffer.Offset), buffer.Length);
		}
		Geometries = geometries; Textures = textures;
	}

	public RenderModel ReadModel(uint signature)
	{
		var geometry = Geometries.FirstOrDefault(geometry => geometry.Signature == signature)
			?? throw new InvalidDataException($"Missing SAC geometry {signature:x8}.");
		var chunk = new SacChunk("GEOB", geometry.Offset, geometry.Length);
		var skeleton = Children(chunk).FirstOrDefault(child => child.Tag == "SKEL");
		var bones = skeleton is null ? [] : ReadBones(skeleton);
		var materials = new List<RenderMaterial>(); var ids = new Dictionary<uint, int>(); var meshes = new List<RenderMesh>();
		var lod = 0;
		foreach (var level in Children(chunk).Where(child => child.Tag == "GLOD"))
		{
			if (level.Length < 13 || !_meshes.TryGetValue(U32(level.Offset + 9), out var mesh)) throw new InvalidDataException("Missing SAC LOD mesh.");
			foreach (var sub in Children(mesh).Where(child => child.Tag == "SMSH"))
			{
				var h = Header(sub, "MHDR", 27);
				if (_bytes[h] != 3) throw new NotSupportedException("Unsupported SAC submesh header.");
				var material = U32(h + 6);
				if (!ids.TryGetValue(material, out var index))
				{
					index = materials.Count; ids.Add(material, index);
					materials.Add(_materials.GetValueOrDefault(material) ?? new($"{material:x8}", null, false, -1));
				}
				var paletteChunk = Children(sub).FirstOrDefault(child => child.Tag == "MPAL");
				var palette = Array.Empty<int>();
				if (paletteChunk is not null)
				{
					if (paletteChunk.Length < 136) throw new InvalidDataException("Truncated SAC bone palette.");
					palette = Enumerable.Range(0, 64).Select(i => UInt16(_bytes, paletteChunk.Offset + 8 + i * 2)).ToArray();
				}
				var size = Int32(_bytes, h + 23);
				if (size != 0)
				{
					var start = BufferRange(1, Int32(_bytes, h + 19), size);
					foreach (var packet in Packets(start, size))
					{
						var decoded = DecodePacket(packet, palette, bones.Count, index, lod, _bytes[h + 18]);
						if (decoded is not null && decoded.Indices.Length > 0) meshes.Add(decoded);
					}
				}
				else if (Children(sub).Any(child => child.Tag == "MVTX"))
				{
					var decoded = ReadRawMesh(sub, palette, bones.Count, index, lod, _bytes[h + 18]);
					if (decoded.Indices.Length > 0) meshes.Add(decoded);
				}
			}
			lod++;
		}
		if (!meshes.Any(mesh => mesh.Lod == 0)) throw new InvalidDataException("SAC model has no drawable LOD 0 geometry.");
		foreach (var mesh in meshes)
			if (mesh.Positions.Any(v => !float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z)
				|| MathF.Abs(v.X) >= 10000000 || MathF.Abs(v.Y) >= 10000000 || MathF.Abs(v.Z) >= 10000000))
				throw new InvalidDataException("Invalid SAC vertex coordinates.");
		return new(materials, meshes, bones, 0);
	}

	public Rgba32Image ReadTexture(uint signature)
	{
		var texture = Textures.FirstOrDefault(texture => texture.Signature == signature) ?? throw new InvalidDataException("Missing SAC texture.");
		if (texture.Width is <= 0 or > 4096 || texture.Height is <= 0 or > 4096) throw new InvalidDataException("Invalid SAC texture dimensions.");
		var h = Header(new("TEXR", texture.Offset, texture.Length), "TPS2", 118);
		var format = _bytes[h + 117]; var count = texture.Width * texture.Height;
		var length = format == 19 ? count : format == 20 ? (count + 1) / 2 : format == 0 ? count * 4 : throw new NotSupportedException($"Unsupported SAC texture PSM {format}.");
		var start = BufferRange(2, Int32(_bytes, h + 32), length);
		var palette = format == 0 ? 0 : BufferRange(2, Int32(_bytes, h + 96), format == 19 ? 1024 : 64);
		var pixels = new byte[count * 4];
		for (var i = 0; i < count; i++)
		{
			var index = format == 0 ? i : format == 19 ? _bytes[start + i] : (_bytes[start + i / 2] >> (4 * (i % 2))) & 15;
			if (format == 19) index = (index & ~24) | ((index & 8) << 1) | ((index & 16) >> 1);
			var source = (format == 0 ? start : palette) + index * 4;
			_bytes.AsSpan(source, 4).CopyTo(pixels.AsSpan(i * 4));
			pixels[i * 4 + 3] = (byte)Math.Min(255, pixels[i * 4 + 3] * 2);
		}
		return new(texture.Width, texture.Height, pixels);
	}

	public IReadOnlyList<SacInstance> ReadInstances()
	{
		var instances = new List<SacInstance>();
		foreach (var chunk in Records.Where(chunk => chunk.Tag == "GINS"))
		{
			var h = Header(chunk, "GINH", 116);
			if (_bytes[h + 1] != 1) throw new NotSupportedException("Unsupported SAC GINH version.");
			var x = Vector(h + 2); var z = Vector(h + 14); var position = Vector(h + 26); var scale = Vector(h + 38);
			var y = Vector3.Cross(z, x); x *= scale.X; y *= scale.Y; z *= scale.Z;
			instances.Add(new(U32(h + 54), U32(h + 94), U32(h + 98), U32(h + 102), U32(h + 50), Text(h + 62, 32),
				[x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, position.X, position.Y, position.Z, 1]));
		}
		return instances;
	}

	private List<RenderBone> ReadBones(SacChunk skeleton)
	{
		var h = Header(skeleton, "SKHD", 3); var count = UInt16(_bytes, h + 1);
		var bones = Require(skeleton, "BONS");
		if (count > 256 || bones.Length - 8 != count * 76) throw new InvalidDataException("Invalid SAC skeleton table.");
		var result = new List<RenderBone>(); var ids = new Dictionary<uint, int>(); var world = new List<Matrix4x4>();
		for (var i = 0; i < count; i++)
		{
			var p = bones.Offset + 8 + i * 76; var key = U32(p); var parentKey = U32(p + 4);
			var x = Vector(p + 8); var z = Vector(p + 20); var position = Vector(p + 32); var y = Vector3.Cross(z, x);
			var matrix = new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, position.X, position.Y, position.Z, 1);
			if (!Matrix4x4.Invert(matrix, out var inverse)) throw new InvalidDataException("Singular SAC bone transform.");
			var parent = ids.TryGetValue(parentKey, out var parentIndex) ? parentIndex : -1;
			var local = matrix;
			if (parent >= 0) { Matrix4x4.Invert(world[parent], out var inverseParent); local = matrix * inverseParent; }
			if (!Matrix4x4.Decompose(local, out var scale, out var rotation, out var translation)) throw new InvalidDataException("Invalid SAC local bone transform.");
			result.Add(new(parent, MatrixValues(inverse), rotation, scale, translation));
			ids[key] = i; world.Add(matrix);
		}
		return result;
	}

	private int BufferRange(int kind, int offset, int length)
	{
		if (!_buffers.TryGetValue(kind, out var buffer) || offset < 0 || length < 0 || offset > buffer.Length || length > buffer.Length - offset)
			throw new InvalidDataException("SAC data exceeds its cooked buffer.");
		return checked(_block + buffer.Offset + offset);
	}
	private uint U32(int offset) => unchecked((uint)Int32(_bytes, offset));
	private Vector3 Vector(int p) => new(Float(_bytes, p), Float(_bytes, p + 4), Float(_bytes, p + 8));
	private string Text(int p, int size) { Bounds(_bytes, p, size); return Encoding.ASCII.GetString(_bytes, p, size).Split('\0')[0]; }
	private IReadOnlyList<SacChunk> Children(SacChunk chunk) => Chunks(chunk.Offset + 8, chunk.Length - 8);
	private SacChunk Require(SacChunk chunk, string tag) => Children(chunk).FirstOrDefault(child => child.Tag == tag) ?? throw new InvalidDataException($"Missing SAC {tag} chunk.");
	private int Header(SacChunk chunk, string tag, int size)
	{
		var header = Require(chunk, tag);
		if (header.Length - 8 < size) throw new InvalidDataException($"Truncated SAC {tag} header.");
		return header.Offset + 8;
	}
	private IReadOnlyList<SacChunk> Chunks(int start, int length)
	{
		Bounds(_bytes, start, length); var end = start + length; var chunks = new List<SacChunk>();
		while (start < end)
		{
			if (end - start < 8) throw new InvalidDataException("Truncated SAC IFF chunk.");
			var size = checked(Int32(_bytes, start + 4) + 4);
			if (size < 8 || size > end - start) throw new InvalidDataException("Invalid SAC IFF chunk bounds.");
			chunks.Add(new(Text(start, 4), start, size)); start += size;
		}
		return chunks;
	}
	private static float[] MatrixValues(Matrix4x4 m) =>
		[m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44];
}
