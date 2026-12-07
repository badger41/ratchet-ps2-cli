using RatchetPs2.Core.Textures;
using RatchetPs2.Core.Textures.Png;
using RatchetPs2.Core.Textures.Pif;
using static RatchetPs2.Core.IO.BinaryAssetReader;

namespace RatchetPs2.Core.Textures.Gim;

public static class GimTextureReader
{
	public static byte[] ExportPng(byte[] bytes) => TextureConverter.EncodePng(Decode(bytes));

	public static byte[] ExportPif(byte[] bytes) => PifWriter.Write(PifWriter.CreateIndexed8(Decode(bytes)));

	public static Rgba32Image Decode(byte[] bytes)
	{
		ArgumentNullException.ThrowIfNull(bytes);
		Bounds(bytes, 0, 16);
		if (!bytes.AsSpan(0, 12).SequenceEqual("MIG.00.1PSP\0"u8))
			throw new InvalidDataException("Expected a GIM texture.");
		var blocks = new Dictionary<int, int>();
		for (var offset = 16; offset <= bytes.Length - 16;)
		{
			var kind = Int32(bytes, offset);
			var size = Int32(bytes, offset + 4);
			var step = Int32(bytes, offset + 8);
			if (size == 0 && step == 0) break;
			Bounds(bytes, offset, size);
			if (size < 16 || step < 16 || step > size) throw new InvalidDataException("Invalid GIM block.");
			if (kind is 4 or 5)
			{
				if (blocks.ContainsKey(kind)) throw new NotSupportedException("Multiple GIM pictures are not supported.");
				blocks.Add(kind, offset);
			}
			offset += step;
		}
		if (!blocks.TryGetValue(4, out var image)) throw new InvalidDataException("Missing GIM image block.");
		Bounds(bytes, image, 80);
		var format = UInt16(bytes, image + 20);
		var order = UInt16(bytes, image + 22);
		var width = UInt16(bytes, image + 24);
		var height = UInt16(bytes, image + 26);
		int[] depths = [16, 16, 16, 32, 4, 8, 16, 32];
		if (format > 7 || order > 1 || width is 0 or > 4096 || height is 0 or > 4096
			|| UInt16(bytes, image + 28) != depths[format]) throw new InvalidDataException("Invalid GIM pixel layout.");
		var bits = depths[format];
		var stride = (width * bits + 7) / 8;
		var storedStride = order == 1 ? (stride + 15) & ~15 : stride;
		var storedHeight = order == 1 ? (height + 7) & ~7 : height;
		var start = checked(image + 16 + Int32(bytes, image + 44));
		if (start < image + 64 || start - image + (long)storedStride * storedHeight > Int32(bytes, image + 4))
			throw new InvalidDataException("GIM pixels exceed their block.");
		Bounds(bytes, start, checked(storedStride * storedHeight));
		var pixels = new byte[stride * height];
		for (var y = 0; y < height; y++)
			for (var x = 0; x < stride; x++)
				pixels[y * stride + x] = bytes[start + (order == 0 ? y * stride + x
					: ((y / 8) * (storedStride / 16) + x / 16) * 128 + y % 8 * 16 + x % 16)];
		byte[]? palette = null;
		if (format >= 4)
		{
			if (!blocks.TryGetValue(5, out var pal)) throw new InvalidDataException("Missing GIM palette.");
			Bounds(bytes, pal, 80);
			var entries = UInt16(bytes, pal + 24);
			if (bits < 16) entries = Math.Min(entries, 1 << bits);
			var paletteFormat = UInt16(bytes, pal + 20);
			var paletteOffset = checked(pal + 16 + Int32(bytes, pal + 44));
			if (entries == 0 || paletteFormat > 3 || paletteOffset < pal + 64
				|| paletteOffset - pal + (long)entries * (paletteFormat == 3 ? 4 : 2) > Int32(bytes, pal + 4))
				throw new InvalidDataException("Invalid GIM palette.");
			palette = Colors(bytes, paletteOffset, paletteFormat, entries);
		}
		if (format < 4) return new(width, height, Colors(pixels, 0, format, width * height));
		var rgba = new byte[width * height * 4];
		for (var y = 0; y < height; y++)
			for (var x = 0; x < width; x++)
			{
				var offset = y * stride + x * bits / 8;
				var index = bits switch { 4 => (pixels[offset] >> (x % 2 * 4)) & 15, 8 => pixels[offset],
					16 => UInt16(pixels, offset), _ => Int32(pixels, offset) };
				if (index < 0 || index >= palette!.Length / 4) throw new InvalidDataException("GIM palette index exceeds its table.");
				palette.AsSpan(index * 4, 4).CopyTo(rgba.AsSpan((y * width + x) * 4));
			}
		return new(width, height, rgba);
	}

	private static byte[] Colors(byte[] bytes, int offset, int format, int count)
	{
		Bounds(bytes, offset, checked(count * (format == 3 ? 4 : 2)));
		if (format == 3) return bytes.AsSpan(offset, count * 4).ToArray();
		var colors = new byte[count * 4];
		for (var index = 0; index < count; index++)
		{
			var value = UInt16(bytes, offset + index * 2);
			var p = index * 4;
			colors[p] = (byte)(format == 2 ? (value & 15) * 17 : (value & 31) * 255 / 31);
			colors[p + 1] = (byte)(format == 0 ? ((value >> 5) & 63) * 255 / 63 : format == 1 ? ((value >> 5) & 31) * 255 / 31 : ((value >> 4) & 15) * 17);
			colors[p + 2] = (byte)(format == 0 ? ((value >> 11) & 31) * 255 / 31 : format == 1 ? ((value >> 10) & 31) * 255 / 31 : ((value >> 8) & 15) * 17);
			colors[p + 3] = (byte)(format == 0 ? 255 : format == 1 ? (value >> 15) * 255 : (value >> 12) * 17);
		}
		return colors;
	}
}
