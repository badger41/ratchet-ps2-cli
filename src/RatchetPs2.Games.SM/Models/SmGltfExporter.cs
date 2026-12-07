using RatchetPs2.Core.Gltf;
using RatchetPs2.Core.Wad.Models;

namespace RatchetPs2.Games.SM.Models;

public static class SmGltfExporter
{
	public static IReadOnlyList<PackedFile> Export(byte[] bytes, IReadOnlyDictionary<uint, string>? textureUris = null,
		int? lod = null, string name = "model", bool minify = true)
	{
		var model = SmModelReader.Read(bytes);
		return RenderModelGltfExporter.Export(new(model.Materials, model.Meshes, model.Bones, model.DefaultLod), textureUris, lod, name, minify);
	}
}
