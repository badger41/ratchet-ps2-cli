namespace RatchetPs2.Games.SM.Disc;

public static class SmDiscLayout
{
	public static string GetArchiveDirectory(string path)
	{
		var normalized = path.ToLowerInvariant();
		var parts = normalized.Split('/');
		var name = parts.Last();
		var dot = name.LastIndexOf('.');
		var stem = dot < 0 ? name : name[..dot];
		if (parts.Length == 2 && parts[0] == "wad" && IsLevel(stem)) return $"levels/{stem}";
		if (parts.Length == 2 && parts[0] == "snd" && IsLevel(stem)) return $"levels/{stem}/level_audio";
		return $"global/{normalized}";
	}

	public static string GetFilePath(string path)
	{
		var normalized = path.ToLowerInvariant();
		var parts = normalized.Split('/');
		var name = parts.Last();
		var dot = name.LastIndexOf('.');
		var stem = dot < 0 ? name : name[..dot];
		if (parts.Length == 2 && parts[0] == "wad" && IsLevel(stem))
			return $"levels/{stem}/level_wad/level.wad";
		if (parts.Length == 2 && parts[0] == "snd" && IsLevel(stem))
			return $"levels/{stem}/level_audio/level_audio.bwd";
		if (parts.Length == 2 && parts[0] == "lvl" && stem.StartsWith("level_", StringComparison.Ordinal)
			&& IsLevel(stem[6..])) return $"levels/{stem[6..]}/code/code.rel";
		return $"disc/{path}";
	}

	private static bool IsLevel(string stem) =>
		(stem.Length == 2 || stem.Length == 3 && stem[2] == 'c')
		&& stem[0] is >= '0' and <= '9' && stem[1] is >= '0' and <= '9';
}
