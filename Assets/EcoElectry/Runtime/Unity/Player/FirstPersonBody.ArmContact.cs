using System;
using System.Collections.Generic;
using UnityEngine;

namespace EcoElectry.Unity.Player
{
    internal sealed partial class FirstPersonBody
    {
        private ArmClothingContact armClothing;

        private sealed class ArmClothingContact
        {
            private const float RowSize = .05f;
            private const float LargestContactRadius = .085f;

            private struct Triangle
            {
                internal Vector3 A, B, C;
                internal float MinX, MaxX, MinY, MaxY, MinZ, MaxZ;
            }

            private readonly SkinnedMeshRenderer skin;
            private readonly Mesh baked = new() { name = "Superficie de contacto de ropa" };
            private readonly List<Vector3> vertices;
            private readonly int[] indices;
            private readonly Triangle[] triangles;
            private readonly List<int>[] rows = new List<int>[40];
            private Matrix4x4 worldToContact;

            internal ArmClothingContact(SkinnedMeshRenderer skin, Vector3[] rest, Transform basis, float hipsY,
                Transform leftArm, Transform rightArm)
            {
                this.skin = skin;
                var mesh = skin.sharedMesh;
                vertices = new List<Vector3>(rest.Length);
                BoneWeight[] weights = mesh.boneWeights;
                Transform[] bones = skin.bones;
                var armBones = Array.ConvertAll(bones, bone => bone != null &&
                    (bone.IsChildOf(leftArm) || bone.IsChildOf(rightArm)));
                var excluded = new bool[rest.Length];
                for (int i = 0; i < rest.Length; i++)
                {
                    float y = basis.InverseTransformPoint(skin.transform.TransformPoint(rest[i])).y;
                    var w = weights[i];
                    float armWeight = (armBones[w.boneIndex0] ? w.weight0 : 0f) +
                        (armBones[w.boneIndex1] ? w.weight1 : 0f) + (armBones[w.boneIndex2] ? w.weight2 : 0f) +
                        (armBones[w.boneIndex3] ? w.weight3 : 0f);
                    excluded[i] = y < hipsY - .45f || y > hipsY + .48f || armWeight > .18f;
                }
                int[] faces = mesh.triangles;
                var usable = new List<int>();
                for (int i = 0; i < faces.Length; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                    if (excluded[a] || excluded[b] || excluded[c]) continue;
                    usable.Add(a);
                    usable.Add(b);
                    usable.Add(c);
                }
                indices = usable.ToArray();
                triangles = new Triangle[indices.Length / 3];
                for (int row = 0; row < rows.Length; row++)
                    rows[row] = new List<int>(triangles.Length / 3);
            }

            internal void Update(Vector3 center, Quaternion rotation)
            {
                worldToContact = Matrix4x4.TRS(center, rotation, Vector3.one).inverse;
                skin.BakeMesh(baked);
                baked.GetVertices(vertices);
                var local = worldToContact * skin.transform.localToWorldMatrix;
                foreach (var row in rows) row.Clear();
                for (int i = 0; i < triangles.Length; i++)
                {
                    int face = i * 3;
                    Vector3 a = local.MultiplyPoint3x4(vertices[indices[face]]);
                    Vector3 b = local.MultiplyPoint3x4(vertices[indices[face + 1]]);
                    Vector3 c = local.MultiplyPoint3x4(vertices[indices[face + 2]]);
                    var triangle = new Triangle
                    {
                        A = a, B = b, C = c,
                        MinX = Mathf.Min(a.x, Mathf.Min(b.x, c.x)),
                        MaxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x)),
                        MinY = Mathf.Min(a.y, Mathf.Min(b.y, c.y)),
                        MaxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y)),
                        MinZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z)),
                        MaxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z))
                    };
                    triangles[i] = triangle;
                    int first = Row(triangle.MinY - LargestContactRadius);
                    int last = Row(triangle.MaxY + LargestContactRadius);
                    for (int row = first; row <= last; row++)
                        rows[row].Add(i);
                }
            }

            private int Row(float y) => Mathf.Clamp(Mathf.FloorToInt(y / RowSize), 0, rows.Length - 1);

            internal float Overlap(Vector3 point, float radius, int side)
            {
                Vector3 p = worldToContact.MultiplyPoint3x4(point);
                float push = 0f;
                foreach (int index in rows[Row(p.y)])
                {
                    ref Triangle face = ref triangles[index];
                    float limit = side > 0 ? face.MaxX - p.x : p.x - face.MinX;
                    if (limit + radius <= push) continue;
                    if (p.y + radius < face.MinY || p.y - radius > face.MaxY ||
                        p.z + radius < face.MinZ || p.z - radius > face.MaxZ) continue;
                    Vector3 ab = face.B - face.A, ac = face.C - face.A, offset = p - face.A;
                    float det = ab.y * ac.z - ab.z * ac.y;
                    if (Mathf.Abs(det) > .00000001f)
                    {
                        float dy = side * (ab.x * ac.z - ab.z * ac.x) / det;
                        float dz = side * (ab.y * ac.x - ab.x * ac.y) / det;
                        float cap = radius / Mathf.Sqrt(1f + dy * dy + dz * dz);
                        offset.y += dy * cap;
                        offset.z += dz * cap;
                        float u = (offset.y * ac.z - offset.z * ac.y) / det;
                        float v = (ab.y * offset.z - ab.z * offset.y) / det;
                        if (u >= 0f && v >= 0f && u + v <= 1f)
                        {
                            float surface = face.A.x + u * ab.x + v * ac.x;
                            push = Mathf.Max(push, side * (surface - p.x) + cap);
                        }
                    }
                    push = Mathf.Max(push, EdgePush(p, face.A, face.B, side, radius));
                    push = Mathf.Max(push, EdgePush(p, face.B, face.C, side, radius));
                    push = Mathf.Max(push, EdgePush(p, face.C, face.A, side, radius));
                }
                return push;
            }

            private static float EdgePush(Vector3 p, Vector3 a, Vector3 b, int side, float radius)
            {
                Vector3 line = b - a;
                float length = line.y * line.y + line.z * line.z;
                Vector3 offset = p - a;
                float t;
                if (length > .00000001f)
                {
                    float along = (offset.y * line.y + offset.z * line.z) / length;
                    float y = offset.y - along * line.y, z = offset.z - along * line.z;
                    float band = radius * radius - y * y - z * z;
                    if (band <= 0f) return 0f;
                    t = Mathf.Clamp01(along + side * line.x * Mathf.Sqrt(band / (length * (length + line.x * line.x))));
                }
                else t = side * line.x > 0f ? 1f : 0f;
                offset -= line * t;
                float available = radius * radius - offset.y * offset.y - offset.z * offset.z;
                return available > 0f ? Mathf.Sqrt(available) - side * offset.x : 0f;
            }

            internal void Dispose() => UnityEngine.Object.Destroy(baked);
        }
    }
}
