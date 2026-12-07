using System.Buffers.Binary;

namespace RatchetPs2.Core.IO;

public static class BinaryAssetReader
{
	public static void Bounds(byte[] bytes, int offset, int length)
	{
		if (length == 0) return;
		if (offset < 0 || length < 0 || offset > bytes.Length || length > bytes.Length - offset)
			throw new InvalidDataException("Asset range exceeds its source.");
	}
	public static int Int32(byte[] bytes, int offset)
	{
		Bounds(bytes, offset, 4);
		return BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset));
	}
	public static int UInt16(byte[] bytes, int offset)
	{
		Bounds(bytes, offset, 2);
		return BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset));
	}
	public static float Float(byte[] bytes, int offset)
	{
		var value = BitConverter.Int32BitsToSingle(Int32(bytes, offset));
		if (!float.IsFinite(value)) throw new InvalidDataException("Asset contains a nonfinite float.");
		return value;
	}
}
