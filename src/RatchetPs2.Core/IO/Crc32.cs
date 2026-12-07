namespace RatchetPs2.Core.IO;

public static class Crc32
{
	public static uint Compute(byte[] bytes, uint initial = uint.MaxValue)
	{
		ArgumentNullException.ThrowIfNull(bytes);
		var table = new uint[256];
		for (var i = 0; i < table.Length; i++)
		{
			var value = (uint)i;
			for (var bit = 0; bit < 8; bit++) value = (value >> 1) ^ ((value & 1) != 0 ? 0xedb88320 : 0);
			table[i] = value;
		}
		var crc = initial;
		foreach (var value in bytes) crc = (crc >> 8) ^ table[(crc ^ value) & 255];
		return ~crc;
	}
}
