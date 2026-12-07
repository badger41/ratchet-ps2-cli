using System.CommandLine;

namespace RatchetPs2.Cli.Abstractions;

internal static class CommonOptions
{
	public static Option<string?> ModelSelection() => new("--model")
	{
		Description = "SAC cooked geometry name or hexadecimal signature. Required when the input contains multiple models."
	};
	public static Option<bool> Cooperative() => new("--coop")
	{
		Description = "Extract the SM co-op variant of the selected level."
	};

	public static Option<bool> OriginalLayout() => new("--original-layout")
	{
		Description = "Use SM/SAC's original extraction layout instead of the standard asset directories."
	};

    public static Option<string> Game() => new("--game")
    {
		Description = "Game id: 1, 2, 3, 4, 5, RC1, GC, UYA, DL, SM (RAC5), or SAC (6)",
        Required = true
    };

    public static Option<FileInfo> InputFile(string description = "Path to the input file") => new("--input")
    {
        Description = description,
        Required = true
    };

    public static Option<FileInfo> OutputFile(string description = "Path to the output file") => new("--output")
    {
        Description = description,
        Required = true
    };

    public static Option<bool> MinifyGltf() => new("--minify")
    {
        Description = "Write optimized minified runtime glTF, merge compatible primitives, and omit exporter-only metadata/diagnostics."
    };
}
