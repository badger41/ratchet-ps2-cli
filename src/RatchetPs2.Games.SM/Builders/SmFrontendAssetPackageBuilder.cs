using RatchetPs2.Core.LevelAssets;
using RatchetPs2.Core.Textures;
using RatchetPs2.Core.Textures.Pif;
using RatchetPs2.Core.Wad.Models;
using RatchetPs2.Games.SM.Models;

namespace RatchetPs2.Games.SM.Builders;

public static class SmFrontendAssetPackageBuilder
{
	public static PackedFilePackage Build(FrontendAssetKind kind, byte[] modelBytes, IReadOnlyList<FrontendAssetTexture> textures)
	{
		ArgumentNullException.ThrowIfNull(textures);
		if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
		var model = SmModelReader.Read(modelBytes);
		var signatures = model.Materials.Where(material => material.TextureSignature.HasValue)
			.Select(material => material.TextureSignature!.Value).Distinct().ToArray();
		if (textures.Count > signatures.Length || textures.Any(texture => texture is null || texture.Role != 0))
			throw new ArgumentException("SM textures must follow the model's distinct material signature order, with role zero.", nameof(textures));
		var files = new List<PackedFile>();
		var uris = new Dictionary<uint, string>();
		for (var i = 0; i < textures.Count; i++)
		{
			var path = $"textures/{signatures[i]:x8}.png";
			files.Add(new(path, PifAssetExporter.Export(textures[i].PifBytes, options: new TextureConversionOptions { DoubleAlpha = true }).PngBytes, "image/png"));
			uris[signatures[i]] = path;
		}
		files.AddRange(SmGltfExporter.Export(modelBytes, uris));
		return PackedFilePackageBuilder.Pack(files);
	}
}
