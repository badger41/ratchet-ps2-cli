using static RatchetPs2.Core.IO.BinaryAssetReader;

namespace RatchetPs2.Games.SM.Level;

public sealed record SmInstance(uint Signature, string Kind, int Index, float[] Matrix);

public static class SmGameplayReader
{
	public static IReadOnlyList<SmInstance> Read(byte[] bytes)
	{
		ArgumentNullException.ThrowIfNull(bytes);
		Bounds(bytes, 0, 128);
		if (Int32(bytes, 0) != 0x20474f42 || Int32(bytes, 4) != 60 || Int32(bytes, 8) != bytes.Length)
			throw new InvalidDataException("Expected SM BOG version 60 gameplay.");
		var instances = new List<SmInstance>();
		var types = Int32(bytes, 44); var typeCount = Int32(bytes, 48);
		var table = Int32(bytes, 52); var count = Int32(bytes, 56);
		var forms = Int32(bytes, 36); var formCount = Int32(bytes, 40);
		Bounds(bytes, types, checked(typeCount * 68)); Bounds(bytes, table, checked(count * 128));
		Bounds(bytes, forms, checked(formCount * 52));
		for (var i = 0; i < count; i++)
		{
			var p = table + i * 128;
			if (Int32(bytes, p + 92) == 0) continue;
			var type = Int32(bytes, p + 64);
			if (type < types || type >= types + typeCount * 68 || (type - types) % 68 != 0)
				throw new InvalidDataException("Invalid SM moby type pointer.");
			if (bytes[type + 60] == 0) continue;
			var form = bytes[p + 68]; var pointer = checked(Int32(bytes, type + 4) + form * 52);
			if (form >= bytes[type + 60] || pointer < forms || pointer >= forms + formCount * 52 || (pointer - forms) % 52 != 0)
				throw new InvalidDataException("Invalid SM moby form pointer.");
			instances.Add(new(unchecked((uint)Int32(bytes, pointer + 4)), "moby", i, Matrix(bytes, p)));
		}
		AddScenery(instances, bytes, 84, 100, 98, "tie");
		AddScenery(instances, bytes, 100, 84, 81, "shrub");
		return instances;
	}

	private static void AddScenery(List<SmInstance> instances, byte[] bytes, int header, int size, int lights, string kind)
	{
		var table = Int32(bytes, header); var count = Int32(bytes, header + 4); var total = 0;
		Bounds(bytes, table, checked(count * 24));
		for (var i = 0; i < count; i++)
		{
			var row = table + i * 24; var p = Int32(bytes, row + 16); var placements = Int32(bytes, row + 20);
			if (placements < 0 || placements > bytes.Length / size) throw new InvalidDataException("Invalid SM scenery count.");
			for (var j = 0; j < placements; j++)
			{
				Bounds(bytes, p, size); var stride = size + bytes[p + lights] * 8; Bounds(bytes, p, stride);
				instances.Add(new(unchecked((uint)Int32(bytes, row + 4)), kind, total++, Matrix(bytes, p)));
				p += stride;
			}
		}
		if (total != Int32(bytes, header + 12)) throw new InvalidDataException("SM scenery count differs from its header.");
	}

	private static float[] Matrix(byte[] bytes, int offset)
	{
		Bounds(bytes, offset, 64);
		var matrix = Enumerable.Range(0, 16).Select(i => Float(bytes, offset + i * 4)).ToArray();
		if (MathF.Abs(matrix[3]) > 0.00001f || MathF.Abs(matrix[7]) > 0.00001f
			|| MathF.Abs(matrix[11]) > 0.00001f || MathF.Abs(matrix[15] - 1) > 0.00001f)
			throw new InvalidDataException("Invalid SM instance matrix.");
		return matrix;
	}
}
