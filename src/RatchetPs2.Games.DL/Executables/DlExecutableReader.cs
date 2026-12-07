using RatchetPs2.Core.Disc;
using RatchetPs2.Games.DL.Disc;
using RatchetPs2.Games.DL.Level;

namespace RatchetPs2.Games.DL.Executables;

public static class DlExecutableReader
{
	// Retained for callers using the original US reference image.
    public const string BootFileName = "SCUS_974.65";

    public static byte[] ReadBootElf(Stream isoStream)
    {
		var bootFileName = DlDiscImageInspector.ReadBootFileName(isoStream);
		return DlElfBuilder.BuildBoot(Iso9660RootReader.ReadFile(isoStream, bootFileName));
    }

    private static void ValidateProfile(Stream isoStream)
    {
		DlDiscImageInspector.ReadBootFileName(isoStream);
    }

    public static byte[] ReadOverlayElf(Stream isoStream, int levelIndex)
    {
        ValidateProfile(isoStream);
        var info = DlLevelInfoReader.ReadEntry(isoStream, levelIndex);
        if (info.LevelWad.IsEmpty) throw new InvalidDataException($"Level {levelIndex} has no WAD.");
        var header = DlLevelWadReader.ReadLevelWad(DlLevelInfoReader.ReadSectorHeader(
            isoStream, info.LevelWad, DlLevelConstants.LevelWadHeaderSectorCount));
        var core = DlLevelInfoReader.ReadSectorRelativeBlock(isoStream, header.Sector, header.Data);
        var code = DlCoreLevelSegmentReader.Read(core).SingleOrDefault(segment => segment.HeaderOffset == 8)
            ?? throw new InvalidDataException($"Level {levelIndex} has no executable segment.");
        return DlElfBuilder.BuildOverlay(code.PayloadBytes);
    }
}
