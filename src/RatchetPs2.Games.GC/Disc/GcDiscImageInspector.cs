using RatchetPs2.Core.Disc;
using RatchetPs2.Core.Games;

namespace RatchetPs2.Games.GC.Disc;

internal static class GcDiscImageInspector
{
    private const string SupportedSerial = "SCUS-97268";

    public static DiscImageProfile SupportedProfile { get; } = new(
        GameId.GC,
        "NTSC-U",
        "1.01",
        SupportedSerial,
        3_828_350_976,
        "3cbbb5127ee8a0be93ef0876f7781ee8");

	public static DiscImageInfo Inspect(Stream source)
	{
		var metadata = PlayStation2DiscReader.Read(source);
		var region = metadata.Serial.ToUpperInvariant() switch
		{
			"SCUS-97268" or "SCUS-97513" or "SCUS-97322" or "SCUS-97323" or "SCUS-97381" => "NTSC-U",
			"SCES-51607" or "SCED-51878" => "PAL",
			"SCPS-15056" or "SCPS-19302" or "SCPS-19317" or "SCAJ-20052" or "SCKA-20011" or "SCKA-20046" => "NTSC-J",
			_ => null
		};
		return new(
			region is not null ? GameId.GC : null,
			region ?? metadata.Region,
			metadata.Revision,
			metadata.Serial,
			source.Length);
	}
}
