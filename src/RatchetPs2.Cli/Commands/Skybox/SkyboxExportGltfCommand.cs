using RatchetPs2.Cli.Abstractions;
using RatchetPs2.Cli.GameSelection;
using RatchetPs2.Cli.Handlers;
using RatchetPs2.Core.Games;
using System.CommandLine;

namespace RatchetPs2.Cli.Commands.Skybox;

internal static class SkyboxExportGltfCommand
{
    public static Command Build()
    {
        var gameOption = CommonOptions.Game();
		var modelOption = CommonOptions.ModelSelection();
        var inputOption = CommonOptions.InputFile("Path to the sky.bin binary.");
        var outputOption = CommonOptions.OutputFile("Path to write the exported .gltf file.");
        var minifyOption = CommonOptions.MinifyGltf();

        var command = CliCommandBuilder.Create(
            "export-gltf",
            "Export skybox geometry to a glTF model.",
            gameOption,
			modelOption,
            inputOption,
            outputOption,
            minifyOption);

        command.SetAction(parseResult =>
        {
            var gameValue = parseResult.GetValue(gameOption);
            var inputFile = parseResult.GetValue(inputOption);
            var outputFile = parseResult.GetValue(outputOption);
            var minify = parseResult.GetValue(minifyOption);

            if (string.IsNullOrWhiteSpace(gameValue) || !GameIdParser.TryParse(gameValue, out var gameId))
            {
                parseResult.GetResult(gameOption)?.AddError(
                    $"Unsupported --game value '{gameValue}'. Expected {SkyboxGameFormats.SupportedSkyboxGames}, SM, or SAC for skybox glTF export.");
                return;
            }

			if (gameId == GameId.SAC && inputFile is not null && outputFile is not null)
			{
				SacModelExportHandler.Export(inputFile, outputFile, parseResult.GetValue(modelOption), null, null, minify);
				return;
			}
			if (parseResult.GetValue(modelOption) is not null && gameId != GameId.SAC)
				throw new ArgumentException("--model is supported only for SAC cooked files.");

			if (gameId == GameId.SM && inputFile is not null && outputFile is not null)
			{
				SmModelExportHandler.Export(inputFile, outputFile, null, minify: minify);
				return;
			}

            if (gameId is not (GameId.SM or GameId.SAC) && !SkyboxGameFormats.IsSupported(gameId))
            {
                parseResult.GetResult(gameOption)?.AddError(
                    $"Skybox glTF export currently supports only {SkyboxGameFormats.SupportedSkyboxGames}. Received {gameId}.");
                return;
            }

            if (inputFile is null)
            {
                parseResult.GetResult(inputOption)?.AddError("Missing required --input option.");
                return;
            }

            if (outputFile is null)
            {
                parseResult.GetResult(outputOption)?.AddError("Missing required --output option.");
                return;
            }

            if (!inputFile.Exists)
            {
                parseResult.GetResult(inputOption)?.AddError(
                    $"Input file '{inputFile.FullName}' does not exist.");
                return;
            }

            var levelNumber = SkyboxGameFormats.InferLevelNumber(inputFile.FullName);
            var fileExport = SkyboxExportWriter.Export(inputFile, outputFile, gameId, levelNumber, minify);

            Console.WriteLine(
                $"Exported {gameId} skybox glTF '{inputFile.FullName}' to '{outputFile.FullName}' with {fileExport.Export.Textures.Count} texture(s).");
        });

        return command;
    }
}
