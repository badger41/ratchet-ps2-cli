using RatchetPs2.Cli.Abstractions;
using RatchetPs2.Cli.GameSelection;
using RatchetPs2.Cli.Handlers;
using RatchetPs2.Core.Games;
using System.CommandLine;

namespace RatchetPs2.Cli.Commands.Shrub;

internal static class ShrubExportGltfCommand
{
    public static Command Build()
    {
        var gameOption = CommonOptions.Game();
		var modelOption = CommonOptions.ModelSelection();
        var inputOption = CommonOptions.InputFile("Path to a packed shrub class binary, such as core.bin.");
        var outputOption = CommonOptions.OutputFile("Path to write the exported .gltf file.");
        var textureDirectoryOption = new Option<DirectoryInfo?>("--texture-directory")
        {
            Description = "Directory containing external packed-shrub PNG textures. Defaults to the input shrub's directory."
        };
        var minifyOption = CommonOptions.MinifyGltf();

        var command = CliCommandBuilder.Create(
            "export-gltf",
            "Export shrub geometry to a glTF model.",
            gameOption,
			modelOption,
            inputOption,
            outputOption,
            textureDirectoryOption,
            minifyOption);

        command.SetAction(parseResult =>
        {
            var gameValue = parseResult.GetValue(gameOption);
            var inputFile = parseResult.GetValue(inputOption);
            var outputFile = parseResult.GetValue(outputOption);
            var textureDirectory = parseResult.GetValue(textureDirectoryOption);
            var minify = parseResult.GetValue(minifyOption);

            if (string.IsNullOrWhiteSpace(gameValue) || !GameIdParser.TryParse(gameValue, out var gameId))
            {
                parseResult.GetResult(gameOption)?.AddError(
                    $"Unsupported --game value '{gameValue}'. Expected {ShrubGameFormats.SupportedShrubGames}, SM, or SAC for shrub glTF export.");
                return;
            }

			if (gameId == GameId.SAC && inputFile is not null && outputFile is not null)
			{
				SacModelExportHandler.Export(inputFile, outputFile, parseResult.GetValue(modelOption), textureDirectory, null, minify);
				return;
			}
			if (parseResult.GetValue(modelOption) is not null && gameId != GameId.SAC)
				throw new ArgumentException("--model is supported only for SAC cooked files.");

			if (gameId == GameId.SM && inputFile is not null && outputFile is not null)
			{
				SmModelExportHandler.Export(inputFile, outputFile, textureDirectory, minify: minify);
				return;
			}

            if (gameId is not (GameId.SM or GameId.SAC) && !ShrubGameFormats.IsSupported(gameId))
            {
                parseResult.GetResult(gameOption)?.AddError(
                    $"Shrub glTF export currently supports only {ShrubGameFormats.SupportedShrubGames}. Received {gameId}.");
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

            var fileExport = ShrubExportWriter.Export(inputFile, outputFile, gameId, textureDirectory, minify);
            Console.WriteLine(
                $"Exported {gameId} shrub glTF '{inputFile.FullName}' to '{outputFile.FullName}' ({fileExport.ModelInfo.TriangleCount} triangle(s), {fileExport.Textures.Count} texture(s)).");
        });

        return command;
    }
}
