using RatchetPs2.Cli.Abstractions;
using RatchetPs2.Cli.GameSelection;
using RatchetPs2.Cli.Handlers;
using RatchetPs2.Core.Games;
using System.CommandLine;

namespace RatchetPs2.Cli.Commands.Disc;

internal static class DiscExtractCommand
{
	public static Command Build()
	{
		var gameOption = CommonOptions.Game();
		var originalLayoutOption = CommonOptions.OriginalLayout();
		var inputOption = CommonOptions.InputFile("Path to the game ISO.");
		var outputOption = new Option<DirectoryInfo>("--output")
		{
			Description = "Directory to write disc files and unpacked HIG archives.",
			Required = true
		};
		var command = CliCommandBuilder.Create("extract", "Extract SM/SAC disc files and checksum-verified archives.",
			gameOption, inputOption, outputOption, originalLayoutOption);
		command.SetAction(result =>
		{
			if (!GameIdParser.TryParse(result.GetValue(gameOption) ?? "", out var game) || game is not (GameId.SM or GameId.SAC))
			{
				Console.Error.WriteLine("Disc extraction currently supports SM (RAC5) and SAC.");
				return 1;
			}
			try
			{
				var input = result.GetValue(inputOption) ?? throw new ArgumentException("Missing --input.");
				var output = result.GetValue(outputOption) ?? throw new ArgumentException("Missing --output.");
				var count = game == GameId.SAC ? SacDiscExtractionHandler.Extract(input, output, result.GetValue(originalLayoutOption))
					: SmDiscExtractionHandler.Extract(input, output, result.GetValue(originalLayoutOption));
				Console.WriteLine($"Extracted {game} disc to '{output.FullName}' ({count} files; archive CRCs verified).");
				return 0;
			}
			catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or NotSupportedException)
			{
				Console.Error.WriteLine($"Disc extraction failed: {ex.Message}");
				return 1;
			}
		});
		return command;
	}
}
