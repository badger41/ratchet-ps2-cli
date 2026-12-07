using RatchetPs2.Core.Wad.Models;
using static RatchetPs2.Core.IO.BinaryAssetReader;

namespace RatchetPs2.Core.Wad;

public sealed record HigAsset(uint Signature, int Type, string Path, byte[] DefinitionBytes, byte[] Bytes);

public static class HigAssetReader
{
	public static IReadOnlyList<HigAsset> Read(IReadOnlyList<PackedFile> files)
	{
		ArgumentNullException.ThrowIfNull(files);
		var records = files.Where(file => file.Path.EndsWith("/record.bin", StringComparison.Ordinal))
			.ToDictionary(file => file.Path[..^11], file => file.Bytes, StringComparer.Ordinal);
		var assets = new List<HigAsset>();
		foreach (var file in files)
		{
			var separator = file.Path.LastIndexOf('/');
			if (separator < 0 || !file.Path[(separator + 1)..].StartsWith("data_", StringComparison.Ordinal)
				|| !records.TryGetValue(file.Path[..separator], out var record)) continue;
			Bounds(record, 0, 0xc0);
			if (Int32(record, 104) != file.Bytes.Length) throw new InvalidDataException("HIG asset size differs from its record.");
			assets.Add(new(unchecked((uint)Int32(record, 0)), Int32(record, 100), file.Path, record, file.Bytes));
		}
		return assets;
	}
}
