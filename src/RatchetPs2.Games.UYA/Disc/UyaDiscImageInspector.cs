using RatchetPs2.Core.Disc;
using RatchetPs2.Core.Games;

namespace RatchetPs2.Games.UYA.Disc;

internal static class UyaDiscImageInspector
{
    private const string SupportedSerial = "SCUS-97353";

    public static DiscImageProfile SupportedProfile { get; } = new(
        GameId.UYA,
        "NTSC-U",
        "1.00",
        SupportedSerial,
        4_379_377_664,
        "ba9f2b38c7346e7b6e5b8e87717d5893");

	public static DiscImageInfo Inspect(Stream source)
	{
		var metadata = PlayStation2DiscReader.Read(source);
		var region = metadata.Serial.ToUpperInvariant() switch
		{
			"SCUS-97353" or "SCUS-97518" or "SCUS-97411" or "SCUS-97413" => "NTSC-U",
			"SCES-52456" or "TCES-52456" or "SCED-52847" => "PAL",
			"SCPS-15084" or "SCPS-19309" or "SCAJ-20109" or "SCKA-20037" or "PAPX-90520" or "PCPX-96653" => "NTSC-J",
			_ => null
		};
		return new(
			region is not null ? GameId.UYA : null,
			region ?? metadata.Region,
			metadata.Revision,
			metadata.Serial,
			source.Length);
	}
}
