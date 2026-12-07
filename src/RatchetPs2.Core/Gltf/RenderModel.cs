using System.Numerics;

namespace RatchetPs2.Core.Gltf;

public sealed record RenderMaterial(string Name, uint? TextureSignature, bool Transparent, float AlphaCutoff, Vector4? BaseColor = null);
public sealed record RenderBone(int Parent, float[] InverseBind, Quaternion Rotation, Vector3 Scale, Vector3 Translation);
public sealed record RenderMesh(int Material, int Lod, int Part, Vector3[] Positions, Vector2[] TexCoords,
	Vector3[] Normals, Vector4[] Colors, uint[] Indices, int[] Joints, float[][] Weights, bool Transparent = false);
public sealed record RenderModel(IReadOnlyList<RenderMaterial> Materials, IReadOnlyList<RenderMesh> Meshes,
	IReadOnlyList<RenderBone> Bones, int DefaultLod);
