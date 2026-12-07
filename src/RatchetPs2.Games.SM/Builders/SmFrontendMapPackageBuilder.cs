using System.Text.Json;
using RatchetPs2.Core.Wad.Models;
using RatchetPs2.Games.SM.Level;
using RatchetPs2.Games.SM.Models;
using RatchetPs2.Games.SM.Textures;
using RatchetPs2.Games.SM.Wad;

namespace RatchetPs2.Games.SM.Builders;

public static class SmFrontendMapPackageBuilder
{
	public static PackedFilePackage BuildLevelWad(byte[] bytes) => BuildLevelWadPart(bytes, FrontendMapAssetGroup.All);

	public static PackedFilePackage BuildLevelWadPart(byte[] bytes, FrontendMapAssetGroup group) =>
		PackedFilePackageBuilder.Pack(BuildFiles(SmWadReader.Unpack(bytes), group));

	public static IReadOnlyList<PackedFile> BuildFiles(IReadOnlyList<PackedFile> unpackedFiles,
		FrontendMapAssetGroup group = FrontendMapAssetGroup.All)
	{
		if (!Enum.IsDefined(group)) throw new ArgumentOutOfRangeException(nameof(group));
		var assets = SmAssetReader.Read(unpackedFiles);
		var files = new List<PackedFile>();
		var warnings = new List<string>();
		var textureUris = new Dictionary<uint, string>();
		foreach (var asset in assets.Where(asset => asset.Bytes.Length >= 12 && asset.Bytes.AsSpan(0, 12).SequenceEqual("MIG.00.1PSP\0"u8)))
		{
			try
			{
				var path = $"assets/textures/{asset.Signature:x8}.png";
				var png = SmTextureReader.ExportPng(asset.Bytes);
				if (textureUris.ContainsKey(asset.Signature)) files.RemoveAll(file => file.Path == path);
				files.Add(new(path, png, "image/png"));
				textureUris[asset.Signature] = $"../../textures/{asset.Signature:x8}.png";
			}
			catch (Exception ex) when (ex is InvalidDataException or NotSupportedException or OverflowException)
			{
				warnings.Add($"{asset.Path}: {ex.Message}");
			}
		}
		var routes = new List<object>();
		var models = new Dictionary<uint, string>();
		foreach (var asset in assets.Where(asset => asset.Bytes.Length >= 4 && asset.Bytes.AsSpan(0, 4).SequenceEqual(new byte[] { 1, 0, 1, 0 })))
		{
			if (!Included(group, asset.Type)) continue;
			var kind = asset.Type switch { 0 => "tfrag", 1 => "skybox", 5 => "moby", 6 => "tie", 7 => "shrub", _ => "model" };
			var root = $"{kind}/{asset.Signature:x8}"; var path = $"{root}/{kind}.gltf";
			try
			{
				var model = SmModelReader.Read(asset.Bytes);
				foreach (var signature in model.Materials.Select(material => material.TextureSignature).Distinct())
					if (signature is uint value && !textureUris.ContainsKey(value)) warnings.Add($"{asset.Path}: missing texture {value:x8}.");
				var exported = SmGltfExporter.Export(asset.Bytes, textureUris, name: kind);
				foreach (var file in exported)
				{
					var destination = $"assets/{root}/{file.Path}";
					files.RemoveAll(existing => existing.Path == destination);
					files.Add(new(destination, file.Bytes, file.ContentType));
				}
				models[asset.Signature] = $"assets/{path}";
				routes.Add(new { Kind = kind, ModelId = unchecked((int)asset.Signature), SourcePath = asset.Path,
					GltfPath = path, Status = "written", Lod = model.DefaultLod });
			}
			catch (Exception ex) when (ex is InvalidDataException or NotSupportedException or OverflowException or ArgumentException)
			{
				warnings.Add($"{asset.Path}: {ex.Message}");
				routes.Add(new { Kind = kind, ModelId = unchecked((int)asset.Signature), SourcePath = asset.Path,
					GltfPath = path, Status = "error", Error = ex.Message });
			}
		}
		if (group is FrontendMapAssetGroup.All or FrontendMapAssetGroup.Common)
		{
			var instances = new List<SmInstance>();
			foreach (var asset in assets.Where(asset => asset.Type == 3 && asset.Bytes.Length >= 4 && asset.Bytes.AsSpan(0, 4).SequenceEqual("BOG "u8)))
				instances.AddRange(SmGameplayReader.Read(asset.Bytes));
			AddJson(files, "world/instances.json", instances);
			AddJson(files, "world/manifest.json", new { Game = "SM", InstancesPath = "instances.json", InstanceCount = instances.Count });
			if (group == FrontendMapAssetGroup.All)
				foreach (var signature in instances.Select(instance => instance.Signature).Distinct())
					if (!models.ContainsKey(signature)) warnings.Add($"Missing placed geometry {signature:x8}; it may require a shared archive.");
		}
		var manifest = new { Game = "SM", Source = "loose_level_wad", RenderPackageVersion = 1,
			GltfExports = routes, GltfExportCount = models.Count, Textures = textureUris.Keys.ToArray(), Warnings = warnings };
		AddJson(files, "assets/render_manifest.json", manifest);
		AddJson(files, "manifest.json", manifest);
		return files;
	}

	private static bool Included(FrontendMapAssetGroup group, int type) => group switch
	{
		FrontendMapAssetGroup.All => true, FrontendMapAssetGroup.Common => type == 1,
		FrontendMapAssetGroup.Terrain => type == 0, FrontendMapAssetGroup.Mobys => type == 5,
		FrontendMapAssetGroup.Ties => type is 6 or 7, _ => false
	};

	private static void AddJson(List<PackedFile> files, string path, object value) =>
		files.Add(new(path, JsonSerializer.SerializeToUtf8Bytes(value), "application/json"));
}
