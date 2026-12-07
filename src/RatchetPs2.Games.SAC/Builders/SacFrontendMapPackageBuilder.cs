using System.Text.Json;
using RatchetPs2.Core.Gltf;
using RatchetPs2.Core.Textures;
using RatchetPs2.Core.Textures.Gim;
using RatchetPs2.Core.Wad.Models;
using RatchetPs2.Core.Wad;
using RatchetPs2.Games.SAC.Level;
using RatchetPs2.Games.SAC.Formats;
using RatchetPs2.Games.SAC.Wad;

namespace RatchetPs2.Games.SAC.Builders;

public static class SacFrontendMapPackageBuilder
{
	public static PackedFilePackage BuildLevelWad(byte[] bytes) => BuildLevelWadPart(bytes, FrontendMapAssetGroup.All);
	public static PackedFilePackage BuildLevelWadPart(byte[] bytes, FrontendMapAssetGroup group) =>
		PackedFilePackageBuilder.Pack(BuildFiles(Unpack(bytes), group));

	public static IReadOnlyList<PackedFile> Unpack(byte[] bytes, bool originalLayout = false)
	{
		ArgumentNullException.ThrowIfNull(bytes);
		if (bytes.Length >= 4 && bytes.AsSpan(0, 4).SequenceEqual("FORM"u8))
		{
			_ = new SacCookedReader(bytes);
			return [new("assets/level.cooked", bytes, "application/octet-stream")];
		}
		return SacWadReader.Unpack(bytes, originalLayout);
	}

	public static IReadOnlyList<PackedFile> BuildFiles(IReadOnlyList<PackedFile> source, FrontendMapAssetGroup group = FrontendMapAssetGroup.All)
	{
		ArgumentNullException.ThrowIfNull(source);
		if (!Enum.IsDefined(group)) throw new ArgumentOutOfRangeException(nameof(group));
		var files = new List<PackedFile>(); var warnings = new List<string>(); var routes = new List<object>();
		var scenes = source.Where(file => file.Path.EndsWith(".cooked", StringComparison.OrdinalIgnoreCase))
			.Select(file => new SceneSource(file.Path, new SacCookedReader(file.Bytes))).ToArray();
		var textures = new Dictionary<uint, List<TextureSource>>();
		var nativeAssets = HigAssetReader.Read(source);
		foreach (var asset in nativeAssets.Where(asset => asset.Bytes.Length >= 12 && asset.Bytes.AsSpan(0, 12).SequenceEqual("MIG.00.1PSP\0"u8)))
		{
			try
			{
				var path = $"assets/textures/hig/{asset.Signature:x8}.png";
				var png = GimTextureReader.ExportPng(asset.Bytes);
				files.RemoveAll(file => file.Path == path); files.Add(new(path, png, "image/png"));
				textures[asset.Signature] = [new(-1, $"../../../textures/hig/{asset.Signature:x8}.png")];
			}
			catch (Exception ex) when (IsAssetFailure(ex)) { warnings.Add($"{asset.Path}: {ex.Message}"); }
		}
		for (var i = 0; i < scenes.Length; i++)
			foreach (var texture in scenes[i].Reader.Textures)
			{
				try
				{
					var path = $"assets/textures/{i:000}/{texture.Signature:x8}.png";
					files.Add(new(path, TextureConverter.EncodePng(scenes[i].Reader.ReadTexture(texture.Signature)), "image/png"));
					if (!textures.TryGetValue(texture.Signature, out var entries)) { entries = []; textures.Add(texture.Signature, entries); }
					entries.Add(new(i, $"../../../textures/{i:000}/{texture.Signature:x8}.png"));
				}
				catch (Exception ex) when (IsAssetFailure(ex)) { warnings.Add($"{scenes[i].Path}/{texture.Name}: {ex.Message}"); }
			}
		var written = 0; var failed = 0;
		for (var i = 0; i < scenes.Length; i++)
		{
			var scene = scenes[i];
			foreach (var geometry in scene.Reader.Geometries)
			{
				var kind = Kind(geometry);
				if (!Included(group, kind)) continue;
				var root = $"models/{i:000}/{geometry.Signature:x8}";
				try
				{
					var model = scene.Reader.ReadModel(geometry.Signature);
					var uris = new Dictionary<uint, string>();
					foreach (var signature in model.Materials.Select(material => material.TextureSignature).Distinct())
					{
						if (signature is not uint value || value == 0) continue;
						if (textures.TryGetValue(value, out var candidates))
						{
							var match = candidates.FirstOrDefault(texture => texture.Scene == i)
								?? candidates.FirstOrDefault(texture => texture.Scene >= 0 && (scenes[texture.Scene].Path.EndsWith("/Common.san.cooked", StringComparison.OrdinalIgnoreCase)
									|| scenes[texture.Scene].Path.EndsWith("/RatchetCommon.san.cooked", StringComparison.OrdinalIgnoreCase)))
								?? (candidates.Count == 1 ? candidates[0] : null);
							if (match is not null) { uris[value] = match.Path; continue; }
						}
						warnings.Add($"{scene.Path}/{geometry.Name}: missing or ambiguous texture {value:x8}.");
					}
					foreach (var file in RenderModelGltfExporter.Export(model, uris)) files.Add(new($"assets/{root}/{file.Path}", file.Bytes, file.ContentType));
					routes.Add(new { Kind = kind, ModelId = unchecked((int)geometry.Signature), Name = geometry.Name, SourcePath = scene.Path,
						GltfPath = $"{root}/model.gltf", Status = "written" }); written++;
				}
				catch (Exception ex) when (IsAssetFailure(ex))
				{
					warnings.Add($"{scene.Path}/{geometry.Name}: {ex.Message}"); failed++;
					routes.Add(new { Kind = kind, ModelId = unchecked((int)geometry.Signature), SourcePath = scene.Path, GltfPath = $"{root}/model.gltf", Status = "error", Error = ex.Message });
				}
			}
			if (group is FrontendMapAssetGroup.All or FrontendMapAssetGroup.Common)
			{
				var instances = scene.Reader.ReadInstances();
				if (instances.Count > 0) AddJson(files, $"world/{i:000}/instances.json", instances);
			}
		}
		if (scenes.Length == 0) warnings.Add("SAC geometry and textures live in companion cooked files. Extract from the ISO to include them.");
		if (group is FrontendMapAssetGroup.All or FrontendMapAssetGroup.Common)
		{
			var module = source.FirstOrDefault(file => file.Path.EndsWith(".rel", StringComparison.OrdinalIgnoreCase))?.Bytes;
			var instances = new List<SacMobyInstance>();
			foreach (var asset in nativeAssets.Where(asset => asset.Bytes.Length >= 4 && asset.Bytes.AsSpan(0, 4).SequenceEqual("BOG "u8)))
				instances.AddRange(SacGameplayReader.Read(asset.Bytes, module));
			if (instances.Count > 0) AddJson(files, "world/moby_instances.json", instances);
			var unresolved = instances.Count(instance => instance.ModelName is null);
			if (unresolved > 0) warnings.Add($"{unresolved} moby forms have no saved model reference in the REL registry.");
		}
		var manifest = new { Game = "SAC", Source = "cooked_scene", RenderPackageVersion = 1, GltfExports = routes,
			GltfExportCount = written, GltfExportFailureCount = failed, Warnings = warnings };
		AddJson(files, "assets/render_manifest.json", manifest); AddJson(files, "manifest.json", manifest);
		return files;
	}

	private static string Kind(SacGeometry geometry)
	{
		if (geometry.Skinned) return "moby";
		var name = geometry.Name.ToLowerInvariant();
		if (new[] { "skybox", "skydome", "sky_dome", "horizon", "nebula", "starsphere", "starscape", "moon", "cloud", "planet" }.Any(name.Contains)) return "skybox";
		if (new[] { "bush", "shrub", "foliage", "grass", "tree", "fern", "flower", "plant", "leaf", "leaves" }.Any(name.Contains)) return "shrub";
		return name.StartsWith("inst_", StringComparison.Ordinal) || name.StartsWith("def_", StringComparison.Ordinal) ? "tie" : "tfrag";
	}
	private static bool Included(FrontendMapAssetGroup group, string kind) => group switch
	{
		FrontendMapAssetGroup.All => true, FrontendMapAssetGroup.Common => kind == "skybox",
		FrontendMapAssetGroup.Terrain => kind == "tfrag", FrontendMapAssetGroup.Mobys => kind == "moby",
		FrontendMapAssetGroup.Ties => kind is "tie" or "shrub", _ => false
	};
	private static bool IsAssetFailure(Exception ex) => ex is InvalidDataException or NotSupportedException or OverflowException or ArgumentException;
	private static void AddJson(List<PackedFile> files, string path, object value) => files.Add(new(path, JsonSerializer.SerializeToUtf8Bytes(value), "application/json"));
	private sealed record SceneSource(string Path, SacCookedReader Reader);
	private sealed record TextureSource(int Scene, string Path);
}
