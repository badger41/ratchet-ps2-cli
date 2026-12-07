using RatchetPs2.Core.Wad;
using RatchetPs2.Core.Wad.Models;

namespace RatchetPs2.Games.SM.Wad;

public static class SmWadReader
{
	public const int HeaderSize = HigArchiveReader.HeaderSize;
	private static readonly HigArchiveLayout Layout = new(0x34, 0x3c, 0x40, 0x34);
	public static byte[] Decompress(byte[] archive) => HigArchiveReader.Decompress(archive, Layout);
	public static IReadOnlyList<PackedFile> Unpack(byte[] archive, bool originalLayout = false) =>
		HigArchiveReader.Unpack(archive, Layout, originalLayout);
	public static IReadOnlyList<PackedFile> UnpackPayload(byte[] archive, byte[] payload, bool originalLayout = false) =>
		HigArchiveReader.UnpackPayload(archive, payload, Layout, originalLayout);
}
