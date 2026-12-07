using RatchetPs2.Core.Disc;
using RatchetPs2.Core.Games;

namespace RatchetPs2.Games.RC1.Disc;

internal static class Rc1DiscImageInspector
{
    private const string SupportedSerial = "SCUS-97199";
    // Retail image identity: https://retroachievements.org/forums/topic/18041
    public static DiscImageProfile SupportedProfile { get; } = new(
        GameId.RC1, "NTSC-U", "1.00", SupportedSerial, 4_214_095_872, "a62a8ae0e44c2580be38c82f48b7d181");

    public static DiscImageInfo Inspect(Stream source)
    {
        var metadata = PlayStation2DiscReader.Read(source);
		var region = metadata.Serial.ToUpperInvariant() switch
		{
			"SCUS-97199" or "SCUS-97209" or "SCUS-97240" => "NTSC-U",
			"SCES-50916" or "SCED-51075" => "PAL",
			"SCPS-15037" or "SCPS-19211" or "SCPS-19310" or "SCPS-19316"
				or "SCAJ-20001" or "PBPX-95516" => "NTSC-J",
			_ => null
		};
		return new(region is not null ? GameId.RC1 : null,
			region ?? metadata.Region, metadata.Revision, metadata.Serial, source.Length);
    }
}
