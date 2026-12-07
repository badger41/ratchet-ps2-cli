using RatchetPs2.Core.LevelAssets;
using RatchetPs2.Core.Textures.Pif;
using RatchetPs2.Core.Wad.Models;
using RatchetPs2.Games.SAC.Builders;
using RatchetPs2.Games.SAC.Formats;

namespace RatchetPs2.Games.SAC.Level;

public static class SacLevelAssetExtractor
{
	public static LevelAssetExtractionResult Extract(byte[] bytes) => Extract(SacFrontendMapPackageBuilder.Unpack(bytes));

	public static LevelAssetExtractionResult Extract(IReadOnlyList<PackedFile> files)
	{
		ArgumentNullException.ThrowIfNull(files);
		var sources = files.Where(file => file.Path.EndsWith(".cooked", StringComparison.OrdinalIgnoreCase)).ToArray();
		var readers = sources.Select(file => new SacCookedReader(file.Bytes)).ToArray();
		var cache = new Dictionary<string, ExtractedLevelAssetTexture>(); var assets = new List<ExtractedLevelAsset>(); var failed = 0;
		for (var i = 0; i < readers.Length; i++)
			foreach (var geometry in readers[i].Geometries)
			{
				try
				{
					var model = readers[i].ReadModel(geometry.Signature); var textures = new List<ExtractedLevelAssetTexture>();
					foreach (var signature in model.Materials.Where(material => material.TextureSignature.HasValue && material.TextureSignature != 0).Select(material => material.TextureSignature!.Value).Distinct())
					{
						var candidates = Enumerable.Range(0, readers.Length).Where(j => readers[j].Textures.Any(texture => texture.Signature == signature)).ToArray();
						var selected = candidates.Contains(i) ? i : candidates.FirstOrDefault(j => sources[j].Path.EndsWith("/Common.san.cooked", StringComparison.OrdinalIgnoreCase)
							|| sources[j].Path.EndsWith("/RatchetCommon.san.cooked", StringComparison.OrdinalIgnoreCase), -1);
						if (selected < 0 && candidates.Length == 1) selected = candidates[0];
						var key = $"{selected}:{signature:x8}";
						if (!cache.TryGetValue(key, out var texture))
						{
							try
							{
								texture = selected < 0 ? new(0, null, $"Missing or ambiguous SAC texture {signature:x8}.")
									: new(0, PifWriter.Write(PifWriter.CreateIndexed8(readers[selected].ReadTexture(signature))));
							}
							catch (Exception ex) when (ex is InvalidDataException or NotSupportedException or ArgumentException) { texture = new(0, null, ex.Message); }
							cache.Add(key, texture);
						}
						textures.Add(texture);
					}
					assets.Add(new(geometry.Skinned ? FrontendAssetKind.Moby : FrontendAssetKind.Tie, unchecked((int)geometry.Signature), assets.Count,
						sources[i].Bytes.AsSpan(geometry.Offset, geometry.Length).ToArray(), sources[i].Bytes, textures, sources[i].Path));
				}
				catch (Exception ex) when (ex is InvalidDataException or NotSupportedException or OverflowException or ArgumentException) { failed++; }
			}
		return new(assets, failed);
	}
}
