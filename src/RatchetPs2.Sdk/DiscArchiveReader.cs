using RatchetPs2.Core.Disc;
using RatchetPs2.Core.Games;
using RatchetPs2.Core.Wad.Models;
using RatchetPs2.Games.SM.Wad;
using RatchetPs2.Games.SAC.Wad;
using RatchetPs2.Games.SAC.Disc;

namespace RatchetPs2.Sdk;

public static class DiscArchiveReader
{
	public static IReadOnlyList<Iso9660File> FindFiles(GameId gameId, Stream iso)
	{
		if (gameId is not (GameId.SM or GameId.SAC)) throw new NotSupportedException($"Disc file extraction is not supported for {gameId}.");
		if (DiscImageInspector.Inspect(gameId, iso).Game != gameId)
			throw new InvalidDataException($"The ISO is not a recognized {gameId} PS2 disc.");
		return Iso9660FileReader.ReadDirectory(iso);
	}

	public static byte[] ReadFile(GameId gameId, Stream iso, string path)
	{
		if (gameId is not (GameId.SM or GameId.SAC)) throw new NotSupportedException($"Disc file extraction is not supported for {gameId}.");
		return Iso9660FileReader.ReadFile(iso, path);
	}

	public static IReadOnlyList<PackedFile> Unpack(GameId gameId, byte[] archive, bool originalLayout = false) => gameId switch
	{
		GameId.SM => SmWadReader.Unpack(archive, originalLayout),
		GameId.SAC => SacWadReader.Unpack(archive, originalLayout),
		_ => throw new NotSupportedException($"Disc archive unpacking is not supported for {gameId}.")
	};

	public static IReadOnlyList<PackedFile> ReadImageArchive(GameId gameId, byte[] archive) => gameId switch
	{
		GameId.SAC => SacImageArchiveReader.Read(archive),
		_ => throw new NotSupportedException($"Image ZIP extraction is not supported for {gameId}.")
	};
}
