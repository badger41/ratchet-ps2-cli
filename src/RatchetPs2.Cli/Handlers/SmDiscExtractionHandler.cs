using RatchetPs2.Cli.Abstractions;
using RatchetPs2.Core.Games;
using RatchetPs2.Core.Wad.Models;
using RatchetPs2.Sdk;
using RatchetPs2.Games.SM.Disc;

namespace RatchetPs2.Cli.Handlers;

internal static class SmDiscExtractionHandler
{
	public static int Extract(FileInfo input, DirectoryInfo output, bool originalLayout = false)
	{
		using var iso = input.OpenRead();
		var entries = DiscArchiveReader.FindFiles(GameId.SM, iso);
		foreach (var entry in entries)
		{
			var bytes = DiscArchiveReader.ReadFile(GameId.SM, iso, entry.Path);
			var path = originalLayout ? $"disc/{entry.Path}" : SmDiscLayout.GetFilePath(entry.Path);
			PackedFilePackageWriter.WriteFiles([new PackedFile(path, bytes, "application/octet-stream")], output);
			if (bytes.Length >= 4 && bytes.AsSpan(0, 4).SequenceEqual("HIG!"u8))
			{
				var files = DiscArchiveReader.Unpack(GameId.SM, bytes, originalLayout);
				var directory = originalLayout ? $"unpacked/{entry.Path}" : SmDiscLayout.GetArchiveDirectory(entry.Path);
				PackedFilePackageWriter.WriteFiles(files,
					new DirectoryInfo(Path.Combine(output.FullName, directory)));
			}
		}
		return entries.Count;
	}
}
