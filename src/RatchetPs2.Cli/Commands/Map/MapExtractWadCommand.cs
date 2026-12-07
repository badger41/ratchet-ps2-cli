using RatchetPs2.Cli.Abstractions;
using RatchetPs2.Cli.Handlers;
using RatchetPs2.Core.Games;
using RatchetPs2.Games.SM.Level;
using RatchetPs2.Games.SAC.Level;
using System.CommandLine;

namespace RatchetPs2.Cli.Commands.Map;

internal static class MapExtractWadCommand
{
    public static Command Build()
    {
        var gameOption = CommonOptions.Game();
		var cooperativeOption = CommonOptions.Cooperative();
        var inputOption = CommonOptions.InputFile("Path to the game ISO.");
        var levelOption = new Option<int>("--level")
        {
            Description = "Level ID/index to extract.",
            Required = true
        };
        var outputOption = CommonOptions.OutputFile("Path to write the loose level WAD.");

        var command = CliCommandBuilder.Create(
            "extract-wad",
            "Extract a self-contained primary level WAD from a game ISO.",
            gameOption,
			cooperativeOption,
            inputOption,
            levelOption,
            outputOption);

        command.SetAction(parseResult =>
        {
            var gameValue = parseResult.GetValue(gameOption);
            var inputFile = parseResult.GetValue(inputOption);
            var level = parseResult.GetValue(levelOption);
            var outputFile = parseResult.GetValue(outputOption);

            if (!MapGameFormats.TryParse(gameValue, out var gameId))
            {
                Console.Error.WriteLine(
                    $"Unsupported --game value '{gameValue}'. Map WAD extraction supports {MapGameFormats.SupportedGames}.");
                return 1;
            }

            if (inputFile is null)
            {
                Console.Error.WriteLine("Missing required --input option.");
                return 1;
            }

            if (outputFile is null)
            {
                Console.Error.WriteLine("Missing required --output option.");
                return 1;
            }

            try
            {
				var cooperative = parseResult.GetValue(cooperativeOption);
				if (cooperative && gameId != GameId.SM)
					throw new ArgumentException("--coop is supported only for SM.");
				if (gameId is GameId.SM or GameId.SAC)
				{
					using var iso = inputFile.OpenRead();
					var bytes = gameId == GameId.SAC ? SacLevelArchiveReader.ExtractPrimary(iso, level) : SmLevelArchiveReader.ExtractPrimary(iso, level, cooperative);
					outputFile.Directory?.Create();
					File.WriteAllBytes(outputFile.FullName, bytes);
					Console.WriteLine($"Extracted {gameId} level {level}{(cooperative ? " co-op" : "")} WAD to '{outputFile.FullName}' ({bytes.Length} bytes).");
					return 0;
				}
                outputFile.Directory?.Create();
                using var isoStream = inputFile.OpenRead();
                var wad = MapWadExtractionHandler.Extract(isoStream, gameId, level);
                File.WriteAllBytes(outputFile.FullName, wad.Bytes);
                Console.WriteLine(
                    $"Extracted {gameId} level {level} WAD to '{outputFile.FullName}' ({wad.SectorCount} sectors, {wad.Bytes.Length} bytes, header sector 0x{wad.HeaderSector:X}, payload base 0x{wad.PayloadBaseSector:X}).");
                return 0;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException)
            {
                Console.Error.WriteLine($"Map WAD extraction failed: {ex.Message}");
                return 1;
            }
        });

        return command;
    }
}
