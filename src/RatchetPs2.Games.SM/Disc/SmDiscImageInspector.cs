using RatchetPs2.Core.Disc;
using RatchetPs2.Core.Games;

namespace RatchetPs2.Games.SM.Disc;

internal static class SmDiscImageInspector
{
	public static DiscImageProfile SupportedProfile { get; } = new(
		GameId.SM, "NTSC-U", "1.00", "SCUS-97615", 1_744_764_928,
		"0a5f0875bdc609f4726a19df0fe6bb7b");

	public static DiscImageInfo Inspect(Stream source)
	{
		var metadata = PlayStation2DiscReader.Read(source);
		var region = metadata.Serial.ToUpperInvariant() switch
		{
			"SCUS-97615" => "NTSC-U",
			"SCES-55019" => "PAL",
			"SCPS-15120" or "SCKA-20120" => "NTSC-J",
			_ => null
		};
		return new(region is not null ? GameId.SM : null,
			region ?? metadata.Region, metadata.Revision, metadata.Serial, source.Length);
	}
}
