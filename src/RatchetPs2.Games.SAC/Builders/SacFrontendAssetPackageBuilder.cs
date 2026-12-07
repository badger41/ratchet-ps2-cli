using RatchetPs2.Core.Gltf;
using RatchetPs2.Core.LevelAssets;
using RatchetPs2.Core.Textures;
using RatchetPs2.Core.Textures.Pif;
using RatchetPs2.Core.Wad.Models;
using RatchetPs2.Games.SAC.Formats;

namespace RatchetPs2.Games.SAC.Builders;

public static class SacFrontendAssetPackageBuilder
{
	public static PackedFilePackage Build(FrontendAssetKind kind, byte[] bytes, IReadOnlyList<FrontendAssetTexture> textures, int? modelId = null)
	{
		if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
		ArgumentNullException.ThrowIfNull(textures);
		var reader = new SacCookedReader(bytes);
		var geometry = modelId.HasValue ? reader.Geometries.FirstOrDefault(geometry => geometry.Signature == unchecked((uint)modelId.Value))
			: reader.Geometries.Count == 1 ? reader.Geometries[0] : null;
		if (geometry is null) throw new ArgumentException("Select a SAC geometry with ModelId when the cooked file contains multiple models.", nameof(modelId));
		var model = reader.ReadModel(geometry.Signature);
		var signatures = model.Materials.Where(material => material.TextureSignature.HasValue && material.TextureSignature != 0).Select(material => material.TextureSignature!.Value).Distinct().ToArray();
		if (textures.Count != 0 && textures.Count != signatures.Length || textures.Any(texture => texture is null || texture.Role != 0))
			throw new ArgumentException("SAC textures must follow the model's distinct material signature order.", nameof(textures));
		var files = new List<PackedFile>(); var uris = new Dictionary<uint, string>();
		for (var i = 0; i < signatures.Length; i++)
		{
			var signature = signatures[i]; byte[]? png = null;
			if (textures.Count > 0) png = PifAssetExporter.Export(textures[i].PifBytes, options: new TextureConversionOptions { DoubleAlpha = true }).PngBytes;
			else if (reader.Textures.Any(texture => texture.Signature == signature)) png = TextureConverter.EncodePng(reader.ReadTexture(signature));
			if (png is null) continue;
			var path = $"textures/{signature:x8}.png"; uris[signature] = path; files.Add(new(path, png, "image/png"));
		}
		files.AddRange(RenderModelGltfExporter.Export(model, uris));
		return PackedFilePackageBuilder.Pack(files);
	}
}
