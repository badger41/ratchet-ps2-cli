using RatchetPs2.Cli.Abstractions;
using System.CommandLine;

namespace RatchetPs2.Cli.Commands.Disc;

internal static class DiscCommand
{
	public static Command Build() => CliCommandBuilder.Create(
		"disc", "Work with game disc files.", DiscExtractCommand.Build());
}
