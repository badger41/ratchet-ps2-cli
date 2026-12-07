using RatchetPs2.Core.Disc;
using RatchetPs2.Core.Wad.Models;
using RatchetPs2.Games.SM.Wad;

namespace RatchetPs2.Games.SM.Level;

public static class SmLevelArchiveReader
{
	public static IReadOnlyList<PackedFile> ExtractFiles(Stream iso, int levelId,
		bool cooperative = false, bool originalLayout = false)
	{
		var archive = ExtractPrimary(iso, levelId, cooperative);
		var files = SmWadReader.Unpack(archive, originalLayout).ToList();
		files.Add(new(originalLayout ? "level.wad" : "level_wad/level.wad", archive, "application/octet-stream"));
		if (originalLayout) return files;
		var entries = Iso9660FileReader.ReadDirectory(iso);
		var shared = new List<PackedFile>();
		foreach (var name in new[] { "GLOBAL.WAD", levelId is >= 16 and <= 20 ? "MP.WAD" : "SP.WAD" })
		{
			var entry = entries.FirstOrDefault(file => file.Path.Equals(name, StringComparison.OrdinalIgnoreCase));
			if (entry is null) continue;
			foreach (var file in SmWadReader.Unpack(Iso9660FileReader.ReadFile(iso, entry.Path)))
				shared.Add(new($"shared/{name.ToLowerInvariant()}/{file.Path}", file.Bytes, file.ContentType));
		}
		files.InsertRange(0, shared);
		var stem = $"{levelId:00}{(cooperative ? "C" : "")}";
		foreach (var entry in entries)
		{
			var path = entry.Path.Equals($"LVL/LEVEL_{levelId:00}.REL", StringComparison.OrdinalIgnoreCase)
				? "code/code.rel"
				: entry.Path.Equals($"SND/{stem}.BWD", StringComparison.OrdinalIgnoreCase)
					? "level_audio/level_audio.bwd" : null;
			if (path is not null)
				files.Add(new(path, Iso9660FileReader.ReadFile(iso, entry.Path), "application/octet-stream"));
		}
		return files;
	}

	public static IReadOnlyList<int> FindAvailable(Stream iso) =>
		Iso9660FileReader.ReadDirectory(iso)
			.Where(file => file.Path.StartsWith("WAD/", StringComparison.OrdinalIgnoreCase)
				&& file.Path.EndsWith(".WAD", StringComparison.OrdinalIgnoreCase)
				&& file.Path.Length == 10 && file.Path[4] is >= '0' and <= '9' && file.Path[5] is >= '0' and <= '9')
			.Select(file => int.Parse(file.Path.Substring(4, 2)))
			.OrderBy(id => id).ToArray();

	public static byte[] ExtractPrimary(Stream iso, int levelId, bool cooperative = false)
	{
		if (levelId < 0 || levelId > 99) throw new ArgumentOutOfRangeException(nameof(levelId));
		return Iso9660FileReader.ReadFile(iso, $"WAD/{levelId:00}{(cooperative ? "C" : "")}.WAD");
	}
}
