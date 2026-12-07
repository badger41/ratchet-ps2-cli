using System.Numerics;
using System.Text.Json;
using RatchetPs2.Core.Wad.Models;

namespace RatchetPs2.Core.Gltf;

public static class RenderModelGltfExporter
{
	public static IReadOnlyList<PackedFile> Export(RenderModel model, IReadOnlyDictionary<uint, string>? textureUris = null,
		int? lod = null, string name = "model", bool minify = true)
	{
		ArgumentNullException.ThrowIfNull(model);
		var selected = model.Meshes.Where(mesh => mesh.Lod == (lod ?? model.DefaultLod)).ToArray();
		if (selected.Length == 0) throw new ArgumentOutOfRangeException(nameof(lod), "Model does not contain this LOD.");
		using var stream = new MemoryStream();
		using var writer = new BinaryWriter(stream);
		var buffer = new GltfBufferWriter(writer);
		var materials = new List<object>();
		var images = new List<object>();
		var textures = new List<object>();
		var transparent = selected.Where(mesh => mesh.Transparent && !model.Materials[mesh.Material].Transparent)
			.Select(mesh => mesh.Material).Distinct().ToArray();
		foreach (var material in model.Materials.Concat(transparent.Select(index => model.Materials[index] with { Transparent = true })))
		{
			var pbr = new Dictionary<string, object> { ["metallicFactor"] = 0, ["roughnessFactor"] = 1 };
			if (material.BaseColor is Vector4 color) pbr["baseColorFactor"] = new[] { color.X, color.Y, color.Z, color.W };
			if (material.TextureSignature is uint signature && textureUris is not null && textureUris.TryGetValue(signature, out var uri))
			{
				pbr["baseColorTexture"] = new { index = textures.Count };
				textures.Add(new { source = images.Count });
				images.Add(new { uri });
			}
			materials.Add(new
			{
				name = material.Name, pbrMetallicRoughness = pbr, doubleSided = true,
				alphaMode = material.Transparent ? "BLEND" : material.AlphaCutoff >= 0 ? "MASK" : "OPAQUE",
				alphaCutoff = Math.Max(1 / 255f, material.AlphaCutoff)
			});
		}
		var primitives = new List<object>();
		foreach (var mesh in selected)
		{
			var attributes = new Dictionary<string, int>
			{
				["POSITION"] = buffer.WriteVector3Accessor(mesh.Positions, includeMinMax: true),
				["NORMAL"] = buffer.WriteVector3Accessor(Normals(mesh))
			};
			if (mesh.TexCoords.Length > 0) attributes["TEXCOORD_0"] = buffer.WriteVector2Accessor(mesh.TexCoords);
			if (mesh.Colors.Length > 0) attributes["COLOR_0"] = buffer.WriteNormalizedByteVector4Accessor(mesh.Colors);
			if (mesh.Joints.Length > 0)
			{
				var influences = mesh.Weights.Select(weights => Enumerable.Range(0, weights.Length).Where(i => weights[i] > 0).ToArray()).ToArray();
				if (influences.Any(row => row.Length is 0 or > 8)) throw new InvalidDataException("Expected one to eight bone influences per vertex.");
				for (var group = 0; group < 2; group++)
				{
					var offset = checked((int)stream.Position);
					foreach (var row in influences)
						for (var j = 0; j < 4; j++) writer.Write(checked((byte)(group * 4 + j < row.Length ? mesh.Joints[row[group * 4 + j]] : 0)));
					attributes[$"JOINTS_{group}"] = AddAccessor(buffer, offset, mesh.Positions.Length * 4, mesh.Positions.Length, "VEC4", 5121);
					var weights = mesh.Weights.Select((w, i) =>
					{
						var row = new float[4];
						for (var j = 0; j < 4; j++) if (group * 4 + j < influences[i].Length) row[j] = w[influences[i][group * 4 + j]] / w.Sum();
						return new Vector4(row[0], row[1], row[2], row[3]);
					}).ToArray();
					attributes[$"WEIGHTS_{group}"] = buffer.WriteVector4Accessor(weights);
				}
			}
			var materialIndex = mesh.Transparent && !model.Materials[mesh.Material].Transparent
				? model.Materials.Count + Array.IndexOf(transparent, mesh.Material) : mesh.Material;
			primitives.Add(new { attributes, indices = buffer.WriteUInt32IndexAccessor(mesh.Indices), material = materialIndex,
				extras = new { lod = mesh.Lod, part = mesh.Part } });
		}
		var nodes = new List<Dictionary<string, object>>();
		var roots = new List<int> { 0 };
		nodes.Add(new() { ["name"] = name, ["mesh"] = 0 });
		var document = new Dictionary<string, object>
		{
			["asset"] = new { version = "2.0", generator = "ratchet-ps2-cli" },
			["scene"] = 0, ["scenes"] = new[] { new { nodes = roots } }, ["nodes"] = nodes,
			["meshes"] = new[] { new { name, primitives } }, ["materials"] = materials
		};
		if (images.Count > 0) { document["images"] = images; document["textures"] = textures; }
		if (selected.Any(mesh => mesh.Joints.Length > 0))
		{
			nodes[0]["skin"] = 0;
			for (var i = 0; i < model.Bones.Count; i++)
			{
				var bone = model.Bones[i];
				var children = Enumerable.Range(0, model.Bones.Count).Where(j => model.Bones[j].Parent == i).Select(j => j + 1).ToArray();
				var node = new Dictionary<string, object>
				{
					["name"] = $"bone_{i}", ["rotation"] = new[] { bone.Rotation.X, bone.Rotation.Y, bone.Rotation.Z, bone.Rotation.W },
					["translation"] = new[] { bone.Translation.X, bone.Translation.Y, bone.Translation.Z },
					["scale"] = new[] { bone.Scale.X, bone.Scale.Y, bone.Scale.Z }
				};
				if (children.Length > 0) node["children"] = children;
				if (bone.Parent < 0) roots.Add(i + 1);
				nodes.Add(node);
			}
			var offset = checked((int)stream.Position);
			foreach (var bone in model.Bones) foreach (var value in bone.InverseBind) writer.Write(value);
			var accessor = AddAccessor(buffer, offset, model.Bones.Count * 64, model.Bones.Count, "MAT4", 5126);
			document["skins"] = new[] { new { joints = Enumerable.Range(1, model.Bones.Count).ToArray(), inverseBindMatrices = accessor } };
		}
		document["buffers"] = new[] { new { uri = $"{name}.buffer.bin", byteLength = stream.Length } };
		document["bufferViews"] = buffer.BufferViews; document["accessors"] = buffer.Accessors;
		return [new($"{name}.gltf", JsonSerializer.SerializeToUtf8Bytes(document, new JsonSerializerOptions { WriteIndented = !minify }), "model/gltf+json"),
			new($"{name}.buffer.bin", stream.ToArray(), "application/octet-stream")];
	}

	private static int AddAccessor(GltfBufferWriter buffer, int offset, int length, int count, string type, int componentType)
	{
		var index = buffer.Accessors.Count;
		buffer.Accessors.Add(new { bufferView = buffer.BufferViews.Count, componentType, count, type });
		buffer.BufferViews.Add(new { buffer = 0, byteOffset = offset, byteLength = length });
		return index;
	}

	private static Vector3[] Normals(RenderMesh mesh)
	{
		var normals = mesh.Normals.Length > 0 ? mesh.Normals.ToArray() : new Vector3[mesh.Positions.Length];
		if (mesh.Normals.Length == 0)
			for (var i = 0; i < mesh.Indices.Length; i += 3)
			{
				var a = mesh.Indices[i]; var b = mesh.Indices[i + 1]; var c = mesh.Indices[i + 2];
				var normal = Vector3.Cross(mesh.Positions[b] - mesh.Positions[a], mesh.Positions[c] - mesh.Positions[a]);
				normals[a] += normal; normals[b] += normal; normals[c] += normal;
			}
		return normals.Select(normal => normal.LengthSquared() > 0 ? Vector3.Normalize(normal) : Vector3.UnitZ).ToArray();
	}
}
