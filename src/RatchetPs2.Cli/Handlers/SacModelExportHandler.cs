using System.Globalization;
using RatchetPs2.Cli.Abstractions;
using RatchetPs2.Core.Gltf;
using RatchetPs2.Core.Textures;
using RatchetPs2.Core.Wad.Models;
using RatchetPs2.Games.SAC.Formats;

namespace RatchetPs2.Cli.Handlers;

internal static class SacModelExportHandler
{
	public static void Export(FileInfo input, FileInfo output, string? selection, DirectoryInfo? textures = null, int? lod = null, bool minify = false)
	{
		var reader = new SacCookedReader(File.ReadAllBytes(input.FullName));
		var text = selection?.StartsWith("0x", StringComparison.OrdinalIgnoreCase) == true ? selection[2..] : selection;
		var hasSignature = uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var signature);
		var matches = reader.Geometries.Where(geometry => selection is null || geometry.Name.Equals(selection, StringComparison.OrdinalIgnoreCase)
			|| hasSignature && geometry.Signature == signature).ToArray();
		if (matches.Length != 1) throw new ArgumentException("Select one cooked geometry with --model <name-or-hex-signature>. Available: "
			+ string.Join(", ", reader.Geometries.Take(12).Select(geometry => $"{geometry.Signature:x8} ({geometry.Name})")));
		var model = reader.ReadModel(matches[0].Signature); var uris = new Dictionary<uint, string>(); var files = new List<PackedFile>();
		foreach (var key in model.Materials.Select(material => material.TextureSignature).Distinct())
		{
			if (key is not uint value || value == 0) continue;
			var external = textures is null ? null : Path.Combine(textures.FullName, $"{value:x8}.png");
			var png = external is not null && File.Exists(external) ? File.ReadAllBytes(external)
				: reader.Textures.Any(texture => texture.Signature == value) ? TextureConverter.EncodePng(reader.ReadTexture(value)) : null;
			if (png is null) { Console.Error.WriteLine($"Missing SAC texture {value:x8}."); continue; }
			uris[value] = $"textures/{value:x8}.png"; files.Add(new(uris[value], png, "image/png"));
		}
		files.AddRange(RenderModelGltfExporter.Export(model, uris, lod, Path.GetFileNameWithoutExtension(output.Name), minify));
		PackedFilePackageWriter.WriteFiles(files, output.Directory ?? new DirectoryInfo(Directory.GetCurrentDirectory()));
		Console.WriteLine($"Exported SAC '{matches[0].Name}' to '{output.FullName}'.");
	}
}
