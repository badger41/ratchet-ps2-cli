using RatchetPs2.Core.LevelAssets;
using RatchetPs2.Core.Textures.Pif;
using RatchetPs2.Games.SM.Models;
using static RatchetPs2.Core.IO.BinaryAssetReader;

namespace RatchetPs2.Games.SM.Level;

public static class SmLevelAssetCanonicalizer
{
	public static byte[] NormalizeDefinition(ReadOnlySpan<byte> definition)
	{
		if (definition.Length != 0xc0) throw new InvalidDataException("SM asset records must be 0xc0 bytes.");
		var bytes = definition.ToArray();
		var type = Int32(bytes, 100);
		if (type is not (5 or 6 or 7)) throw new InvalidDataException("Expected an SM moby, tie or shrub record.");
		return bytes;
	}

	public static void Validate(ReadOnlySpan<byte> definition, ReadOnlySpan<byte> model, IReadOnlyList<FrontendAssetTexture> textures)
	{
		var record = NormalizeDefinition(definition);
		if (Int32(record, 104) != model.Length) throw new InvalidDataException("SM model size differs from its record.");
		var parsed = SmModelReader.Read(model.ToArray());
		ArgumentNullException.ThrowIfNull(textures);
		var count = parsed.Materials.Where(material => material.TextureSignature.HasValue).Select(material => material.TextureSignature).Distinct().Count();
		if (textures.Count != count || textures.Any(texture => texture is null || texture.Role != 0 || texture.PifBytes is null))
			throw new InvalidDataException("SM textures must match the model's distinct material signature order.");
		foreach (var texture in textures)
		{
			using var input = new MemoryStream(texture.PifBytes, writable: false);
			PifReader.Read(input);
		}
	}
}
