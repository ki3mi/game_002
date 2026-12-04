using System.Collections.Generic;
using UnityEngine;

namespace EcoElectry.Unity.Levels
{
    internal static class CorridorCreatureMask
    {
        private const int Rings = 21;
        private const int Sectors = 56;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
        private static readonly int Ambient = Shader.PropertyToID("_FaceAmbient");
        private static readonly int FaceMap = Shader.PropertyToID("_FaceMap");
        private static readonly int UseFaceMap = Shader.PropertyToID("_UseFaceMap");

        internal static Material BodyMaterial(bool whisperer)
        {
            var body = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                name = whisperer ? "Piel de pasadizo" : "Uniforme sin reflejos"
            };
            body.SetColor(BaseColor,whisperer ? new Color(.037f,.026f,.030f) : new Color(.009f,.011f,.014f));
            body.SetFloat(Smoothness,.06f);
            return body;
        }

        internal static Material FaceMaterial(bool whisperer)
        {
            Shader shader = Resources.Load<Shader>("WorkshopUi/CorridorCreatureFace");
            var face = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Lit"))
                { name = whisperer ? "Rostro oxidado" : "Rostro de cal" };
            if (face.HasProperty(Ambient)) face.SetFloat(Ambient,whisperer ? .31f : .42f);
            if (!whisperer && face.HasProperty(FaceMap))
            {
                Texture2D portrait = Resources.Load<Texture2D>("WorkshopUi/Parca_Rostro");
                if (portrait != null)
                {
                    face.SetTexture(FaceMap,portrait);
                    face.SetFloat(UseFaceMap,1f);
                }
            }
            return face;
        }

        internal static Mesh Create(bool whisperer)
        {
            var vertices = new List<Vector3>(Rings * Sectors + 2);
            var colors = new List<Color32>(vertices.Capacity);
            var uv = new List<Vector2>(vertices.Capacity);
            var triangles = new List<int>(Rings * Sectors * 6);
            Place(0f,0f);
            for (int ring = 1; ring <= Rings; ring++)
            {
                float radius = ring / (float)Rings;
                for (int i = 0; i < Sectors; i++)
                {
                    float angle = i * 2f * Mathf.PI / Sectors;
                    Place(Mathf.Cos(angle) * radius,Mathf.Sin(angle) * radius);
                }
            }

            int back = vertices.Count;
            vertices.Add(new Vector3(0f,0f,whisperer ? -.12f : -.085f));
            colors.Add(new Color32(14,12,14,0));
            uv.Add(new Vector2(.49f,.50f));
            for (int i = 0; i < Sectors; i++)
            {
                int next = (i + 1) % Sectors;
                triangles.Add(0); triangles.Add(1 + i); triangles.Add(1 + next);
                for (int ring = 1; ring < Rings; ring++)
                {
                    int inside = 1 + (ring - 1) * Sectors;
                    int outside = inside + Sectors;
                    triangles.Add(inside + i); triangles.Add(outside + i); triangles.Add(outside + next);
                    triangles.Add(inside + i); triangles.Add(outside + next); triangles.Add(inside + next);
                }
                int border = 1 + (Rings - 1) * Sectors;
                triangles.Add(border + next); triangles.Add(border + i); triangles.Add(back);
            }
            var result = new Mesh { name = whisperer ? "Máscara erosionada de Susurrador" : "Máscara de cal de Parca" };
            result.SetVertices(vertices);
            result.SetColors(colors);
            result.SetUVs(0,uv);
            result.SetTriangles(triangles,0);
            result.RecalculateNormals();
            result.RecalculateBounds();
            return result;

            void Place(float x,float y)
            {
                float radiusSqr = x * x + y * y;
                float left = Ellipse(x,y,-.43f,.17f,whisperer ? .34f : .30f,.29f);
                float right = Ellipse(x,y,.43f,whisperer ? .22f : .16f,.30f,.30f);
                float orbit = Mathf.Min(left,right);
                float crater = Mathf.Exp(-orbit * 1.58f);
                float mouthCenter = whisperer ? .028f - (y + .41f) * .18f : .021f;
                float mouth = Ellipse(x,y,mouthCenter,whisperer ? -.47f : -.43f,
                    whisperer ? .31f : .165f,whisperer ? .253f : .315f);
                float recessedMouth = Mathf.Exp(-mouth * 1.7f);
                float nose = Mathf.Exp(-Ellipse(x,y,0f,-.13f,.19f,.21f) * 1.2f);
                float nostrils = Mathf.Exp(-Mathf.Min(Ellipse(x,y,-.105f,-.245f,.06f,.042f),
                    Ellipse(x,y,.105f,-.245f,.06f,.042f)));
                float ridge = Mathf.Exp(-Ellipse(x,y,-.004f,.39f,.15f,.46f));
                float brow = Mathf.Exp(-Ellipse(Mathf.Abs(x),y,.41f,.46f,.43f,.11f));
                float fracture = Fault(x,y);
                float width = whisperer ? .142f : .119f;
                float height = whisperer ? .171f : .157f;
                float chin = Mathf.Lerp(whisperer ? .61f : .74f,1f,Mathf.InverseLerp(-.95f,-.17f,y));
                float curvature = Mathf.Sqrt(Mathf.Max(0f,1f - radiusSqr));
                float depth = (whisperer ? .072f : .058f) * curvature - (whisperer ? .036f : .026f) * crater +
                    .026f * nose + .013f * ridge + .008f * brow - .038f * recessedMouth;
                if (whisperer) depth -= fracture * (.005f + .004f * Mathf.Abs(x));
                float cheek = Mathf.Sin(y * 10f + x * 9f) * .0031f * (1f - Mathf.Min(1f,radiusSqr));
                float warpedEdge = whisperer ? 1f + Mathf.Sin(y * 17f + x * 4f) *
                    Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.28f,1f,radiusSqr)) * .058f : 1f;
                vertices.Add(new Vector3((x + y * (whisperer ? .062f : -.016f)) * width * chin * warpedEdge,
                    y * height * warpedEdge,depth + cheek));

                Color mid = whisperer ? new Color(.63f,.214f,.174f) : new Color(.82f,.84f,.79f);
                Color fleck = whisperer ? new Color(.97f,.51f,.32f) : new Color(.95f,.94f,.84f);
                Color cavity = whisperer ? new Color(.038f,.016f,.024f) : new Color(.022f,.027f,.031f);
                float patina = Mathf.PerlinNoise(x * 5.64f + 2.7f,y * 8.7f + .62f) * .71f +
                    Mathf.PerlinNoise(x * 28.22f + .9f,y * 27.32f + 4.65f) * .29f;
                Color color = Color.Lerp(mid,fleck,Mathf.SmoothStep(0f,1f,patina) * .56f);
                float socketInk = 1f - Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.35f,1.34f,orbit));
                float shade = Mathf.Max(socketInk * .97f,Mathf.Clamp01(recessedMouth * 1.21f + nostrils * .52f));
                color = Color.Lerp(color,cavity,Mathf.Clamp01(shade + (whisperer ? fracture * .76f : .0f)));
                // A pale ring is painted deep inside the physical socket. Its center stays black.
                float iris = Mathf.Exp(-Mathf.Pow((Mathf.Sqrt(orbit) - (whisperer ? .46f : .49f)) * 10f,2f));
                color = Color.Lerp(color,whisperer ? new Color(.87f,.46f,.37f) : new Color(.67f,.69f,.62f),
                    iris * .78f);
                color = Color.Lerp(color,cavity,Mathf.Exp(-orbit * 14f) * .89f);
                if (whisperer)
                {
                    float grit = Mathf.PerlinNoise((x + .12f) * 43.2f,7.23f - y * 14f);
                    float teeth = Mathf.Exp(-Ellipse(x,y,mouthCenter,-.35f,.24f,.055f) * 1.3f) *
                        Mathf.InverseLerp(.49f,.78f,grit);
                    color = Color.Lerp(color,new Color(.62f,.45f,.29f),teeth * .96f);
                }
                // Dark edge conceals the join to the black player skull from side and top views.
                color = Color.Lerp(color,cavity,Mathf.InverseLerp(.77f,1.03f,radiusSqr));
                color.a = 1f - Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.82f,1f,radiusSqr));
                colors.Add(color);

                // Align the photographed rings and mouth with the recessed features on the mask.
                float portraitY = y < -.43f ? Mathf.Lerp(.035f,.269f,Mathf.InverseLerp(-1f,-.43f,y)) :
                    y < .165f ? Mathf.Lerp(.269f,.617f,Mathf.InverseLerp(-.43f,.165f,y)) :
                    Mathf.Lerp(.617f,.983f,Mathf.InverseLerp(.165f,1f,y));
                uv.Add(new Vector2(.492f + x * .447f,portraitY));
            }
        }

        private static float Ellipse(float x,float y,float cx,float cy,float sx,float sy)
        {
            float dx = (x - cx) / sx, dy = (y - cy) / sy;
            return dx * dx + dy * dy;
        }

        private static float Fault(float x,float y)
        {
            float forehead = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.32f,.55f,y));
            float streak = Mathf.Abs(x + .22f + Mathf.Sin(y * 16f) * .082f + (y - .59f) * .21f);
            float cheek = Mathf.Abs(y + x * .31f + Mathf.Sin(x * 16f + 1f) * .034f + .33f);
            float lower = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.29f,.63f,Mathf.Abs(x)));
            return Mathf.Max(Mathf.Exp(-streak * 38f) * forehead,Mathf.Exp(-cheek * 42f) * lower * .83f);
        }
    }
}
