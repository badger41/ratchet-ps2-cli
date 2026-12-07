using RatchetPs2.Core.LevelAssets;
using RatchetPs2.Core.Wad.Models;
using RatchetPs2.Games.SM.Models;
using RatchetPs2.Games.SM.Textures;
using RatchetPs2.Games.SM.Wad;

namespace RatchetPs2.Games.SM.Level;

public static class SmLevelAssetExtractor
{
	public static LevelAssetExtractionResult Extract(byte[] bytes) => Extract(SmWadReader.Unpack(bytes));

	public static LevelAssetExtractionResult Extract(IReadOnlyList<PackedFile> files)
	{
		var source = SmAssetReader.Read(files);
		var textures = source.Where(asset => asset.Type is 8 or 9).GroupBy(asset => asset.Signature)
			.ToDictionary(group => group.Key, group => group.Last());
		var converted = new Dictionary<uint, ExtractedLevelAssetTexture>();
		var assets = new List<ExtractedLevelAsset>(); var failures = 0;
		foreach (var asset in source.Where(asset => asset.Type is 5 or 6 or 7 && asset.Bytes.Length >= 4 && asset.Bytes.AsSpan(0, 4).SequenceEqual(new byte[] { 1, 0, 1, 0 })))
		{
			try
			{
				var model = SmModelReader.Read(asset.Bytes);
				var images = new List<ExtractedLevelAssetTexture>();
				foreach (var signature in model.Materials.Where(material => material.TextureSignature.HasValue).Select(material => material.TextureSignature!.Value).Distinct())
				{
					if (!converted.TryGetValue(signature, out var texture))
					{
						try
						{
							texture = textures.TryGetValue(signature, out var image)
								? new(0, SmTextureReader.ExportPif(image.Bytes))
								: new(0, null, $"Missing SM texture {signature:x8}.");
						}
						catch (Exception ex) when (ex is InvalidDataException or NotSupportedException or ArgumentException)
						{
							texture = new(0, null, ex.Message);
						}
						converted[signature] = texture;
					}
					images.Add(texture);
				}
				assets.Add(new(asset.Type == 5 ? FrontendAssetKind.Moby : asset.Type == 6 ? FrontendAssetKind.Tie : FrontendAssetKind.Shrub,
					unchecked((int)asset.Signature), assets.Count, asset.DefinitionBytes, asset.Bytes, images, asset.Path));
			}
			catch (Exception ex) when (ex is InvalidDataException or NotSupportedException or OverflowException) { failures++; }
		}
		return new(assets, failures);
	}
}
