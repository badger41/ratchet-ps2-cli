using RatchetPs2.Core.Disc;
using RatchetPs2.Core.Games;

namespace RatchetPs2.Games.SAC.Disc;

internal static class SacDiscImageInspector
{
	public static DiscImageProfile SupportedProfile { get; } = new(
		GameId.SAC, "NTSC-U", "1.00", "SCUS-97623", 4_268_916_736,
		"fc8f0dfe38eaa2d67746c0b41cd8d604");

	public static DiscImageInfo Inspect(Stream source)
	{
		var metadata = PlayStation2DiscReader.Read(source);
		var recognized = metadata.Serial.Equals("SCUS-97623", StringComparison.OrdinalIgnoreCase);
		if (!recognized && Iso9660FileReader.ReadDirectory(source).Any(entry => entry.Path.Equals("IMAGE.ZIP", StringComparison.OrdinalIgnoreCase)))
		{
			var files = SacImageArchiveReader.List(SacImageArchiveReader.ReadImage(source));
			recognized = files.Any(file => file.Path.Equals("Actors/Clank/Clank.san.cooked", StringComparison.OrdinalIgnoreCase))
				&& files.Any(file => file.Path.Equals("Levels/Level01_Exterior/Level.san.cooked", StringComparison.OrdinalIgnoreCase));
		}
		return new(recognized ? GameId.SAC : null, metadata.Region, metadata.Revision, metadata.Serial, source.Length);
	}
}
