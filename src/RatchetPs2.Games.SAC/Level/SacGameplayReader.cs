using System.Text;
using static RatchetPs2.Core.IO.BinaryAssetReader;

namespace RatchetPs2.Games.SAC.Level;

public sealed record SacMobyInstance(int Index, uint TypeSignature, int Form, string? ModelName, uint Flags, float[] Matrix);

public static class SacGameplayReader
{
	public static IReadOnlyList<SacMobyInstance> Read(byte[] bytes, byte[]? module = null)
	{
		ArgumentNullException.ThrowIfNull(bytes); Bounds(bytes, 0, 128);
		if (!bytes.AsSpan(0, 4).SequenceEqual("BOG "u8) || Int32(bytes, 4) != 58 || Int32(bytes, 8) != bytes.Length)
			throw new InvalidDataException("Expected SAC BOG version 58.");
		var types = Int32(bytes, 44); var typeCount = Int32(bytes, 48); var table = Int32(bytes, 52); var count = Int32(bytes, 56);
		Bounds(bytes, types, checked(typeCount * 80)); Bounds(bytes, table, checked(count * 128));
		var signatures = Enumerable.Range(0, typeCount).Select(i => unchecked((uint)Int32(bytes, types + i * 80 + 48))).ToHashSet();
		var registry = module is null ? new Dictionary<uint, string?[]>() : ReadRegistry(module, signatures);
		var result = new List<SacMobyInstance>();
		for (var i = 0; i < count; i++)
		{
			var p = table + i * 128; if (Int32(bytes, p + 92) == 0) continue;
			var type = Int32(bytes, p + 64);
			if (type < types || type >= types + typeCount * 80 || (type - types) % 80 != 0) throw new InvalidDataException("Invalid SAC moby type pointer.");
			var formCount = bytes[type + 72]; if (formCount == 0) continue;
			var form = bytes[p + 68]; if (form >= formCount) throw new InvalidDataException("Invalid SAC moby form.");
			Bounds(bytes, checked(Int32(bytes, type + 4) + form * 52), 52);
			var signature = unchecked((uint)Int32(bytes, type + 48));
			var name = registry.TryGetValue(signature, out var names) && form < names.Length ? names[form] : null;
			result.Add(new(i, signature, form, name, unchecked((uint)Int32(bytes, p + 100)),
				Enumerable.Range(0, 16).Select(j => Float(bytes, p + j * 4)).ToArray()));
		}
		return result;
	}

	private static Dictionary<uint, string?[]> ReadRegistry(byte[] bytes, HashSet<uint> signatures)
	{
		var registry = new Dictionary<uint, string?[]>();
		for (var p = 0; p <= bytes.Length - 136; p += 4)
		{
			var signature = unchecked((uint)Int32(bytes, p)); if (!signatures.Contains(signature)) continue;
			var info = Int32(bytes, p + 4); if (info <= 0 || info >= bytes.Length - 4 || ReadString(bytes, Int32(bytes, info)) is null) continue;
			var names = new string?[32]; var valid = true;
			for (var i = 0; i < 32; i++)
			{
				var pointer = Int32(bytes, p + 8 + i * 4); if (pointer == 0) continue;
				names[i] = ReadString(bytes, pointer); if (names[i] is null) { valid = false; break; }
			}
			if (!valid) continue;
			if (registry.TryGetValue(signature, out var previous) && !previous.SequenceEqual(names)) throw new InvalidDataException("Ambiguous SAC REL type registry.");
			registry[signature] = names;
		}
		return registry;
	}
	private static string? ReadString(byte[] bytes, int offset)
	{
		if (offset <= 0 || offset >= bytes.Length) return null;
		var end = offset;
		while (end < bytes.Length && end - offset < 100 && bytes[end] != 0)
		{
			if (bytes[end] < 32 || bytes[end] >= 127) return null; end++;
		}
		return end > offset && end < bytes.Length && bytes[end] == 0 ? Encoding.ASCII.GetString(bytes, offset, end - offset) : null;
	}
}
