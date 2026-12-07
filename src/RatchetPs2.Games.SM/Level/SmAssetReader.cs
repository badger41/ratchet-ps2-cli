using RatchetPs2.Core.Wad;
using RatchetPs2.Core.Wad.Models;

namespace RatchetPs2.Games.SM.Level;

public static class SmAssetReader
{
	public static IReadOnlyList<HigAsset> Read(IReadOnlyList<PackedFile> files) => HigAssetReader.Read(files);
}
