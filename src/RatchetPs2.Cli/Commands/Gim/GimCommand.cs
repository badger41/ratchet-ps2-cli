using System.CommandLine;
using RatchetPs2.Cli.Abstractions;
using RatchetPs2.Core.Textures.Gim;

namespace RatchetPs2.Cli.Commands.Gim;

internal static class GimCommand
{
	public static Command Build()
	{
		var input = CommonOptions.InputFile("Path to an SM/SAC GIM texture.");
		var output = CommonOptions.OutputFile("Path to write the PNG image.");
		var convert = CliCommandBuilder.Create("to-png", "Convert an SM/SAC GIM texture to PNG.", input, output);
		convert.SetAction(result =>
		{
			var source = result.GetValue(input)!;
			var destination = result.GetValue(output)!;
			var png = GimTextureReader.ExportPng(File.ReadAllBytes(source.FullName));
			destination.Directory?.Create();
			File.WriteAllBytes(destination.FullName, png);
			Console.WriteLine($"Converted '{source.FullName}' to '{destination.FullName}'.");
		});
		var command = new Command("gim", "SM/SAC GIM texture tools.");
		command.Subcommands.Add(convert);
		return command;
	}
}
