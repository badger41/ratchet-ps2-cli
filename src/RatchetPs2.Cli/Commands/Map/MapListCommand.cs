using System.CommandLine;
using RatchetPs2.Cli.Abstractions;
using RatchetPs2.Core.Games;
using RatchetPs2.Games.SAC.Disc;
using RatchetPs2.Games.SAC.Level;
using RatchetPs2.Sdk;

namespace RatchetPs2.Cli.Commands.Map;

internal static class MapListCommand
{
	public static Command Build()
	{
		var game = CommonOptions.Game(); var input = CommonOptions.InputFile("Path to the game ISO.");
		var command = CliCommandBuilder.Create("list", "List available level IDs in an ISO.", game, input);
		command.SetAction(result =>
		{
			if (!MapGameFormats.TryParse(result.GetValue(game), out var id)) throw new ArgumentException("Unsupported map game.");
			using var iso = result.GetValue(input)!.OpenRead();
			if (id == GameId.SAC)
				foreach (var level in SacLevelArchiveReader.ReadCatalog(SacImageArchiveReader.ReadImage(iso))) Console.WriteLine($"{level.Id}: {level.Name}");
			else foreach (var level in LevelCatalogReader.FindAvailable(id, iso)) Console.WriteLine(level);
		});
		return command;
	}
}
