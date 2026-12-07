using RatchetPs2.Core.Disc;
using RatchetPs2.Core.Wad.Models;
using RatchetPs2.Games.SAC.Disc;
using RatchetPs2.Games.SAC.Wad;

namespace RatchetPs2.Games.SAC.Level;

public sealed record SacLevelInfo(int Id, string Name, string ScenePath, string? WadPath);

public static class SacLevelArchiveReader
{
	public static IReadOnlyList<SacLevelInfo> ReadCatalog(byte[] image)
	{
		var entries = SacImageArchiveReader.List(image);
		var scenes = entries.Where(entry => entry.Path.StartsWith("Levels/", StringComparison.OrdinalIgnoreCase)
			&& entry.Path.Split('/').Length == 3 && entry.Path.EndsWith(".cooked", StringComparison.OrdinalIgnoreCase))
			.OrderBy(entry => entry.Path.Split('/')[1].StartsWith("level", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
			.ThenBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase).ToArray();
		return scenes.Select((entry, index) =>
		{
			var folder = entry.Path.Split('/')[1];
			var wadFolder = folder.Equals("Level01_Exterior", StringComparison.OrdinalIgnoreCase) ? "level01_Museum" : folder;
			var wad = entries.FirstOrDefault(file => file.Path.StartsWith($"Levels/{wadFolder}/", StringComparison.OrdinalIgnoreCase)
				&& file.Path.EndsWith(".wad", StringComparison.OrdinalIgnoreCase));
			return new SacLevelInfo(index, folder, entry.Path, wad?.Path);
		}).ToArray();
	}

	public static IReadOnlyList<int> FindAvailable(Stream iso) => ReadCatalog(SacImageArchiveReader.ReadImage(iso)).Select(level => level.Id).ToArray();

	public static byte[] ExtractPrimary(Stream iso, int levelId)
	{
		var image = SacImageArchiveReader.ReadImage(iso);
		var level = RequireLevel(image, levelId);
		if (level.WadPath is null) throw new InvalidDataException($"SAC level '{level.Name}' has no companion HIG WAD.");
		return SacImageArchiveReader.Read(image, [level.WadPath])[0].Bytes;
	}

	public static IReadOnlyList<PackedFile> ExtractFiles(Stream iso, int levelId, bool originalLayout = false)
	{
		var image = SacImageArchiveReader.ReadImage(iso);
		var level = RequireLevel(image, levelId);
		var paths = SacImageArchiveReader.List(image).Where(entry => entry.Path.Equals(level.ScenePath, StringComparison.OrdinalIgnoreCase)
			|| entry.Path.Equals(level.WadPath, StringComparison.OrdinalIgnoreCase)
			|| entry.Path.Equals("Levels/Common.san.cooked", StringComparison.OrdinalIgnoreCase)
			|| entry.Path.Equals("Levels/RatchetCommon.san.cooked", StringComparison.OrdinalIgnoreCase)
			|| entry.Path.StartsWith("Actors/", StringComparison.OrdinalIgnoreCase) && entry.Path.EndsWith(".cooked", StringComparison.OrdinalIgnoreCase))
			.Select(entry => entry.Path).ToArray();
		var files = new List<PackedFile>();
		foreach (var file in SacImageArchiveReader.Read(image, paths))
		{
			var scene = file.Path.Equals(level.ScenePath, StringComparison.OrdinalIgnoreCase);
			if (file.Path.Equals(level.WadPath, StringComparison.OrdinalIgnoreCase))
			{
				files.Add(new(originalLayout ? $"image/{file.Path}" : "level_wad/level.wad", file.Bytes, file.ContentType));
				foreach (var part in SacWadReader.Unpack(file.Bytes, originalLayout))
					files.Add(new(originalLayout ? $"unpacked/{file.Path}/{part.Path}" : part.Path, part.Bytes, part.ContentType));
			}
			else files.Add(new(originalLayout ? $"image/{file.Path}" : scene ? "assets/level.cooked" : $"shared/{file.Path}", file.Bytes, file.ContentType));
		}
		// Keep the REL whose embedded archive path identifies this gameplay module.
		if (level.WadPath is not null)
			foreach (var entry in Iso9660FileReader.ReadDirectory(iso).Where(entry => entry.Path.EndsWith(".REL", StringComparison.OrdinalIgnoreCase)))
			{
				var bytes = Iso9660FileReader.ReadFile(iso, entry.Path);
				if (!System.Text.Encoding.ASCII.GetString(bytes).Contains(level.WadPath, StringComparison.OrdinalIgnoreCase)) continue;
				files.Add(new(originalLayout ? $"disc/{entry.Path}" : "code/code.rel", bytes, "application/octet-stream"));
				break;
			}
		return files;
	}

	private static SacLevelInfo RequireLevel(byte[] image, int id) => ReadCatalog(image).FirstOrDefault(level => level.Id == id)
		?? throw new ArgumentOutOfRangeException(nameof(id), "SAC level ID is not in the scene catalog.");
}
