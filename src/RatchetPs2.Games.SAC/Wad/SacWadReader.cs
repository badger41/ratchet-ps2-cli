using RatchetPs2.Core.Wad;
using RatchetPs2.Core.Wad.Models;

namespace RatchetPs2.Games.SAC.Wad;

public static class SacWadReader
{
	private static readonly HigArchiveLayout Layout = new(0x38, 0x40, 0x44, 0x38);
	public static byte[] Decompress(byte[] archive) => HigArchiveReader.Decompress(archive, Layout);
	public static IReadOnlyList<PackedFile> Unpack(byte[] archive, bool originalLayout = false) =>
		HigArchiveReader.Unpack(archive, Layout, originalLayout);
	public static IReadOnlyList<PackedFile> UnpackPayload(byte[] header, byte[] payload, bool originalLayout = false) =>
		HigArchiveReader.UnpackPayload(header, payload, Layout, originalLayout);
}
