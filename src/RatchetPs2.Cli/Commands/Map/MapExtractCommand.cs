using RatchetPs2.Cli.Abstractions;
using RatchetPs2.Cli.Handlers;
using RatchetPs2.Core.Games;
using System.CommandLine;

namespace RatchetPs2.Cli.Commands.Map;

internal static class MapExtractCommand
{
    public static Command Build()
    {
        var gameOption = CommonOptions.Game();
		var originalLayoutOption = CommonOptions.OriginalLayout();
		var cooperativeOption = CommonOptions.Cooperative();
        var inputOption = CommonOptions.InputFile("Path to the game ISO.");
        var levelOption = new Option<int>("--level")
        {
            Description = "Level ID/index to extract.",
            Required = true
        };
        var outputOption = new Option<DirectoryInfo>("--output")
        {
            Description = "Directory to write the extracted map files.",
            Required = true
        };

        var command = CliCommandBuilder.Create(
            "extract",
            "Extract a map from a game ISO into a game-specific file package.",
            gameOption,
			originalLayoutOption,
			cooperativeOption,
            inputOption,
            levelOption,
            outputOption);

        command.SetAction(parseResult =>
        {
            var gameValue = parseResult.GetValue(gameOption);
            var inputFile = parseResult.GetValue(inputOption);
            var level = parseResult.GetValue(levelOption);
            var outputDirectory = parseResult.GetValue(outputOption);

            if (!MapGameFormats.TryParse(gameValue, out var gameId))
            {
                Console.Error.WriteLine(
                    $"Unsupported --game value '{gameValue}'. Map extraction supports {MapGameFormats.SupportedGames}.");
                return 1;
            }

            if (inputFile is null)
            {
                Console.Error.WriteLine("Missing required --input option.");
                return 1;
            }

            if (outputDirectory is null)
            {
                Console.Error.WriteLine("Missing required --output option.");
                return 1;
            }

            try
            {
				var cooperative = parseResult.GetValue(cooperativeOption);
				var originalLayout = parseResult.GetValue(originalLayoutOption);
				if (originalLayout && gameId is not (GameId.SM or GameId.SAC))
					throw new ArgumentException("--original-layout is supported only for SM and SAC.");
				if (cooperative && gameId != GameId.SM)
					throw new ArgumentException("--coop is supported only for SM.");
				if (gameId == GameId.SAC)
				{
					var fileCount = MapWadHandler.ExtractSac(inputFile, level, outputDirectory, originalLayout);
					Console.WriteLine($"Extracted SAC scene {level} to '{outputDirectory.FullName}' ({fileCount} files).");
					return 0;
				}
				if (gameId == GameId.SM)
				{
					var fileCount = MapWadHandler.ExtractSm(inputFile, level, outputDirectory, cooperative, originalLayout);
					Console.WriteLine($"Extracted SM level {level}{(cooperative ? " co-op" : "")} to '{outputDirectory.FullName}' ({fileCount} files, CRC verified).");
					return 0;
				}
                if (gameId == GameId.RC1)
                {
                    var summary = Rc1MapHandler.Extract(inputFile, level, outputDirectory);
                    Console.WriteLine(
                        $"Extracted RC1 level {level} to '{summary.OutputDirectory}' ({summary.FileCount} files, {summary.SectorCount} sectors).");
                    return 0;
                }

                if (gameId == GameId.UYA)
                {
                    var summary = UyaMapExtractionWriter.Extract(inputFile, level, outputDirectory);
                    Console.WriteLine(
                        $"Extracted UYA level {level} to '{summary.OutputDirectory}' ({summary.FileCount} files, {summary.SectorCount} sectors).");
                    return 0;
                }

                if (gameId == GameId.GC)
                {
                    var summary = UyaMapExtractionWriter.ExtractGc(inputFile, level, outputDirectory);
                    Console.WriteLine(
                        $"Extracted GC level {level} to '{summary.OutputDirectory}' ({summary.FileCount} files, {summary.SectorCount} sectors).");
                    return 0;
                }

                var dlSummary = DlMapExtractionWriter.Extract(inputFile, level, outputDirectory);
                Console.WriteLine(
                    $"Extracted DL level {level} to '{dlSummary.OutputDirectory}' ({dlSummary.CoreSegmentCount} core segments, {dlSummary.TextureCount} textures).");
                return 0;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException)
            {
                Console.Error.WriteLine($"Map extraction failed: {ex.Message}");
                return 1;
            }
        });

        return command;
    }
}
