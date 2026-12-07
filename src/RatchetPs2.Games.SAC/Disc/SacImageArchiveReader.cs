using System.IO.Compression;
using RatchetPs2.Core.Disc;
using RatchetPs2.Core.IO;
using RatchetPs2.Core.Wad.Models;

namespace RatchetPs2.Games.SAC.Disc;

public sealed record SacImageEntry(string Path, int Length);

public static class SacImageArchiveReader
{
	public static byte[] ReadImage(Stream iso) => Iso9660FileReader.ReadFile(iso, "IMAGE.ZIP");

	public static IReadOnlyList<SacImageEntry> List(byte[] bytes)
	{
		using var input = new MemoryStream(bytes, writable: false);
		using var zip = new ZipArchive(input, ZipArchiveMode.Read);
		return Entries(zip).Select(entry => new SacImageEntry(entry.FullName, checked((int)entry.Length))).ToArray();
	}

	public static IReadOnlyList<PackedFile> Read(byte[] bytes, IReadOnlyList<string>? paths = null)
	{
		using var input = new MemoryStream(bytes, writable: false);
		using var zip = new ZipArchive(input, ZipArchiveMode.Read);
		var entries = Entries(zip);
		var selected = paths is null ? entries : paths.Select(path => entries.FirstOrDefault(entry => entry.FullName.Equals(path, StringComparison.OrdinalIgnoreCase))
			?? throw new InvalidDataException($"IMAGE.ZIP does not contain '{path}'.")).ToArray();
		var files = new List<PackedFile>();
		foreach (var entry in selected)
		{
			using var source = entry.Open();
			var data = new byte[checked((int)entry.Length)];
			source.ReadExactly(data);
			if (source.ReadByte() != -1) throw new InvalidDataException("ZIP entry exceeds its declared size.");
			if (Crc32.Compute(data) != entry.Crc32) throw new InvalidDataException($"ZIP CRC mismatch for '{entry.FullName}'.");
			files.Add(new(entry.FullName, data, "application/octet-stream"));
		}
		return files;
	}

	private static ZipArchiveEntry[] Entries(ZipArchive zip)
	{
		var files = new List<ZipArchiveEntry>();
		var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var entry in zip.Entries)
		{
			var path = entry.FullName;
			if (path.StartsWith("/", StringComparison.Ordinal) || path.Contains('\\') || path.Contains(':')
				|| path.Split('/').Any(part => part is "." or ".." || part.EndsWith(".", StringComparison.Ordinal)
					|| part.EndsWith(" ", StringComparison.Ordinal) || part.Any(c => c < 32 || "<>\"|?*".Contains(c))))
				throw new InvalidDataException("Unsafe IMAGE.ZIP filename.");
			if (path.EndsWith("/", StringComparison.Ordinal)) continue;
			if (path.Length == 0 || path.Split('/').Any(part => part.Length == 0) || !names.Add(path)
				|| entry.Length < 0 || entry.Length > 512 * 1024 * 1024)
				throw new InvalidDataException("Invalid or duplicate IMAGE.ZIP entry.");
			files.Add(entry);
		}
		return files.ToArray();
	}
}
