using RatchetPs2.Cli.Abstractions;
using RatchetPs2.Core.Games;
using RatchetPs2.Core.Wad.Models;
using RatchetPs2.Games.DL.Level;
using RatchetPs2.Games.GC.Skyboxes;
using RatchetPs2.Games.UYA.Level;
using RatchetPs2.Games.SM.Wad;
using RatchetPs2.Games.SM.Builders;
using RatchetPs2.Games.SAC.Builders;
using RatchetPs2.Games.SM.Level;
using RatchetPs2.Games.SAC.Level;

namespace RatchetPs2.Cli.Handlers;

internal static class MapWadHandler
{
	public static int ExtractSm(FileInfo input, int level, DirectoryInfo output, bool cooperative, bool originalLayout)
	{
		using var iso = input.OpenRead();
		var files = SmLevelArchiveReader.ExtractFiles(iso, level, cooperative, originalLayout);
		if (!originalLayout)
		{
			files = files.Concat(SmFrontendMapPackageBuilder.BuildFiles(files)).ToArray();
		}
		PackedFilePackageWriter.WriteFiles(files, output);
		return files.Count;
	}

	public static int ExtractSac(FileInfo input, int level, DirectoryInfo output, bool originalLayout)
	{
		using var iso = input.OpenRead();
		var files = SacLevelArchiveReader.ExtractFiles(iso, level, originalLayout);
		if (!originalLayout)
		{
			files = files.Concat(SacFrontendMapPackageBuilder.BuildFiles(files)).ToArray();
		}
		PackedFilePackageWriter.WriteFiles(files, output);
		return files.Count;
	}

    public static IReadOnlyList<PackedFile> BuildFiles(
        byte[] levelWadBytes,
        GameId gameId,
        bool render,
        bool includeMissions,
		bool originalLayout = false)
    {
        ArgumentNullException.ThrowIfNull(levelWadBytes);
		if (originalLayout && gameId is not (GameId.SM or GameId.SAC))
			throw new ArgumentException("--original-layout is supported only for SM and SAC.");

        return gameId switch
        {
			GameId.SM => BuildSmFiles(levelWadBytes, render, originalLayout),
			GameId.SAC => BuildSacFiles(levelWadBytes, render, originalLayout),
            GameId.RC1 => Rc1MapHandler.BuildFiles(levelWadBytes, render),
            GameId.GC or GameId.UYA => BuildUyaFiles(levelWadBytes, gameId, render),
            GameId.DL => BuildDlFiles(levelWadBytes, render, includeMissions),
            _ => throw new ArgumentOutOfRangeException(nameof(gameId), gameId, "Unsupported map game.")
        };
    }

	private static IReadOnlyList<PackedFile> BuildSmFiles(byte[] bytes, bool render, bool originalLayout)
	{
		var files = SmWadReader.Unpack(bytes, originalLayout);
		return render ? files.Concat(SmFrontendMapPackageBuilder.BuildFiles(
			originalLayout ? SmWadReader.Unpack(bytes) : files)).ToArray() : files;
	}

	private static IReadOnlyList<PackedFile> BuildSacFiles(byte[] bytes, bool render, bool originalLayout)
	{
		var files = SacFrontendMapPackageBuilder.Unpack(bytes, originalLayout);
		return render ? files.Concat(SacFrontendMapPackageBuilder.BuildFiles(
			originalLayout ? SacFrontendMapPackageBuilder.Unpack(bytes) : files)).ToArray() : files;
	}

    private static IReadOnlyList<PackedFile> BuildUyaFiles(
        byte[] levelWadBytes,
        GameId gameId,
        bool render)
    {
        var package = UyaLevelWadUnpacker.Unpack(levelWadBytes);
        if (!render)
        {
            return package.Files;
        }

        return UyaLevelWadRenderPackageBuilder.BuildFiles(
            package.LevelWad.Level,
            package.Files,
            assets => DlLevelWadRenderPackageBuilder.BuildAssetFiles(
                gameId,
                package.LevelWad.Level,
                assets.HeaderBytes,
                assets.PaletteBytes,
                assets.AssetWadBytes,
                BrowserOptions,
                assets.ChunkWads,
                gameId == GameId.GC
                    ? GcSkyRotationReader.ReadRadiansPerFrame(assets.CodeBytes)
                    : null),
            gameId);
    }

    private static IReadOnlyList<PackedFile> BuildDlFiles(
        byte[] levelWadBytes,
        bool render,
        bool includeMissions)
    {
        return render
            ? DlLevelWadRenderPackageBuilder.BuildFiles(
                levelWadBytes,
                BrowserOptions with { IncludeMissionMobys = includeMissions })
            : DlLevelWadUnpacker.Unpack(levelWadBytes).Files;
    }

    private static DlLevelWadRenderPackageBuildOptions BrowserOptions =>
        DlLevelWadRenderPackageBuildOptions.Browser with
        {
            IncludeDiagnostics = true,
            MobyLodIndex = null
        };
}
