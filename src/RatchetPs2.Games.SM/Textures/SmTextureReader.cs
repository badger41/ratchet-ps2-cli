using RatchetPs2.Core.Textures.Gim;
using RatchetPs2.Core.Textures.Png;

namespace RatchetPs2.Games.SM.Textures;

public static class SmTextureReader
{
	public static Rgba32Image Decode(byte[] bytes) => GimTextureReader.Decode(bytes);
	public static byte[] ExportPng(byte[] bytes) => GimTextureReader.ExportPng(bytes);
	public static byte[] ExportPif(byte[] bytes) => GimTextureReader.ExportPif(bytes);
}
