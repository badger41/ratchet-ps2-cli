using RatchetPs2.Cli.Abstractions;
using RatchetPs2.Games.SM.Models;

namespace RatchetPs2.Cli.Handlers;

internal static class SmModelExportHandler
{
	public static void Export(FileInfo input, FileInfo output, DirectoryInfo? textures, int? lod = null, bool minify = false)
	{
		var bytes = File.ReadAllBytes(input.FullName);
		var model = SmModelReader.Read(bytes);
		var uris = new Dictionary<uint, string>();
		var destination = output.Directory ?? new DirectoryInfo(Directory.GetCurrentDirectory());
		destination.Create();
		foreach (var signature in model.Materials.Select(material => material.TextureSignature).Distinct())
		{
			if (signature is not uint value) continue;
			var source = Path.Combine((textures ?? input.Directory!).FullName, $"{value:x8}.png");
			if (!File.Exists(source)) continue;
			var target = Path.Combine(destination.FullName, "textures", $"{value:x8}.png");
			Directory.CreateDirectory(Path.GetDirectoryName(target)!);
			if (!Path.GetFullPath(source).Equals(target, StringComparison.OrdinalIgnoreCase)) File.Copy(source, target, true);
			uris[value] = $"textures/{value:x8}.png";
		}
		PackedFilePackageWriter.WriteFiles(SmGltfExporter.Export(bytes, uris, lod, Path.GetFileNameWithoutExtension(output.Name), minify), destination);
		Console.WriteLine($"Exported SM model to '{output.FullName}'.");
	}
}
