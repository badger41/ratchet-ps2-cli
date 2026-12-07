using RatchetPs2.Core.Disc;
using RatchetPs2.Core.Games;

namespace RatchetPs2.Games.DL.Disc;

internal static class DlDiscImageInspector
{
	private static IReadOnlyList<string> SupportedSerials { get; } = Array.AsReadOnly<string>(
	[
		"SCUS-97465", "SCES-53285", "SCPS-15099", "SCPS-15100",
		"SCAJ-20157", "SCKA-20060", "SCUS-97485", "SCUS-97487"
	]);

	private static bool IsSupportedSerial(string serial) =>
		SupportedSerials.Contains(serial, StringComparer.OrdinalIgnoreCase);

	public static string ReadBootFileName(Stream source)
	{
		var metadata = PlayStation2DiscReader.Read(source);
		if (!IsSupportedSerial(metadata.Serial))
			throw new NotSupportedException($"Unrecognized Deadlocked disc serial '{metadata.Serial}'.");
		return metadata.Serial.Replace('-', '_').Insert(8, ".");
	}

    public static DiscImageProfile SupportedProfile { get; } = new(
        GameId.DL,
        "NTSC-U",
        "1.00",
        "SCUS-97465",
        4_356_898_816,
        "c1e1992076becc7de5aa70ef1de8bcd0");

    public static DiscImageInfo Inspect(Stream source)
    {
        var metadata = PlayStation2DiscReader.Read(source);
        return new(
            IsSupportedSerial(metadata.Serial) ? GameId.DL : null,
            metadata.Region,
            metadata.Revision,
            metadata.Serial,
            source.Length);
    }
}
