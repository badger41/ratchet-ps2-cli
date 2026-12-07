using System.Buffers.Binary;
using RatchetPs2.Core.LevelAssets;
using RatchetPs2.Core.Textures.Pif;
using RatchetPs2.Games.SAC.Formats;

namespace RatchetPs2.Games.SAC.Level;

public static class SacLevelAssetCanonicalizer
{
	public static byte[] NormalizeDefinition(ReadOnlySpan<byte> definition)
	{
		ReadSignature(definition);
		return definition.ToArray();
	}
	public static void Validate(ReadOnlySpan<byte> definition, ReadOnlySpan<byte> model, IReadOnlyList<FrontendAssetTexture> textures)
	{
		var signature = ReadSignature(definition); var reader = new SacCookedReader(model.ToArray());
		var geometry = reader.Geometries.FirstOrDefault(geometry => geometry.Signature == signature);
		if (geometry is null || !model.Slice(geometry.Offset, geometry.Length).SequenceEqual(definition)) throw new InvalidDataException("SAC geometry does not match its cooked source.");
		var parsed = reader.ReadModel(signature);
		ArgumentNullException.ThrowIfNull(textures);
		var count = parsed.Materials.Where(material => material.TextureSignature.HasValue && material.TextureSignature != 0).Select(material => material.TextureSignature).Distinct().Count();
		if (textures.Count != 0 && textures.Count != count || textures.Any(texture => texture is null || texture.Role != 0 || texture.PifBytes is null))
			throw new InvalidDataException("SAC texture list does not match its model.");
		foreach (var texture in textures) PifReader.Read(texture.PifBytes);
	}
	private static uint ReadSignature(ReadOnlySpan<byte> bytes)
	{
		if (bytes.Length < 8 || !bytes[..4].SequenceEqual("GEOB"u8) || BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]) != bytes.Length - 4)
			throw new InvalidDataException("Expected a SAC GEOB definition.");
		for (var offset = 8; offset <= bytes.Length - 8;)
		{
			var size = checked(BinaryPrimitives.ReadInt32LittleEndian(bytes[(offset + 4)..]) + 4);
			if (size < 8 || size > bytes.Length - offset) throw new InvalidDataException("Invalid SAC geometry chunk.");
			if (bytes.Slice(offset, 4).SequenceEqual("GEOH"u8) && size >= 37) return BinaryPrimitives.ReadUInt32LittleEndian(bytes[(offset + 33)..]);
			offset += size;
		}
		throw new InvalidDataException("Missing SAC geometry header.");
	}
}
