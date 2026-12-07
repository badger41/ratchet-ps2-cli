using RatchetPs2.Cli.Abstractions;
using RatchetPs2.Core.Disc;
using RatchetPs2.Core.Games;
using RatchetPs2.Core.Wad.Models;
using RatchetPs2.Games.SAC.Disc;
using RatchetPs2.Games.SAC.Level;
using RatchetPs2.Games.SAC.Wad;
using RatchetPs2.Sdk;

namespace RatchetPs2.Cli.Handlers;

internal static class SacDiscExtractionHandler
{
	public static int Extract(FileInfo input, DirectoryInfo output, bool originalLayout)
	{
		using var iso = input.OpenRead();
		if (DiscImageInspector.Inspect(GameId.SAC, iso).Game != GameId.SAC) throw new InvalidDataException("Not a recognized SAC disc.");
		var entries = Iso9660FileReader.ReadDirectory(iso); var count = 0;
		foreach (var entry in entries)
		{
			var bytes = Iso9660FileReader.ReadFile(iso, entry.Path);
			PackedFilePackageWriter.WriteFiles([new($"disc/{entry.Path}", bytes, "application/octet-stream")], output); count++;
			if (!entry.Path.Equals("IMAGE.ZIP", StringComparison.OrdinalIgnoreCase)) continue;
			var catalog = SacLevelArchiveReader.ReadCatalog(bytes);
			foreach (var file in SacImageArchiveReader.Read(bytes))
			{
				var level = catalog.FirstOrDefault(level => file.Path.Equals(level.ScenePath, StringComparison.OrdinalIgnoreCase)
					|| file.Path.Equals(level.WadPath, StringComparison.OrdinalIgnoreCase));
				var wad = file.Path.EndsWith(".wad", StringComparison.OrdinalIgnoreCase);
				var root = level is null ? $"global/{file.Path}" : $"levels/{level.Id:00}";
				var path = originalLayout ? $"image/{file.Path}" : level is null ? $"image/{file.Path}" : $"{root}/{(wad ? "level_wad/level.wad" : "assets/level.cooked")}";
				PackedFilePackageWriter.WriteFiles([new(path, file.Bytes, file.ContentType)], output); count++;
				if (!wad) continue;
				PackedFilePackageWriter.WriteFiles(SacWadReader.Unpack(file.Bytes, originalLayout),
					new DirectoryInfo(Path.Combine(output.FullName, originalLayout ? $"unpacked/{file.Path}" : root)));
			}
		}
		return count;
	}
}
