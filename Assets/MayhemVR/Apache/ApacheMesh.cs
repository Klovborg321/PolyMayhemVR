using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MayhemVR
{
    /// <summary>Builds flat-shaded, vertex-coloured meshes. Lighting is baked into the colours, so the
    /// whole island can be one unlit draw call and still read as a sculpted low-poly place.</summary>
    public sealed class ApacheMeshBuilder
    {
        readonly List<Vector3> vertices = new List<Vector3>(8192);
        readonly List<Color> colours = new List<Color>(8192);
        readonly List<int> triangles = new List<int>(16384);
        public Vector3 SunDirection = new Vector3(-0.35f, 0.72f, -0.55f);
        public float Ambient = 0.42f;
        public float SunStrength = 0.72f;

        public int VertexCount => vertices.Count;
        public int TriangleCount => triangles.Count / 3;

        public static Color Shade(Color colour, Vector3 normal, Vector3 sunDirection, float ambient, float sunStrength)
        {
            float light = Mathf.Clamp01(Vector3.Dot(normal.normalized, sunDirection.normalized) * 0.5f + 0.5f);
            // Lift the sky-facing side a little more; this is the only "lighting" most surfaces get.
            float sky = Mathf.Clamp01(normal.y * 0.5f + 0.5f);
            float brightness = Mathf.Lerp(ambient, 1.0f, light * 0.82f + sky * 0.18f);
            brightness *= sunStrength;
            return new Color(colour.r * brightness, colour.g * brightness, colour.b * brightness, colour.a);
        }

        Color Lit(Color colour, Vector3 normal) => Shade(colour, normal, SunDirection, Ambient, SunStrength);

        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Color colour, bool lit = true)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-9f) return;
            normal.Normalize();
            Color shaded = lit ? Lit(colour, normal) : colour;
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            colours.Add(shaded); colours.Add(shaded); colours.Add(shaded);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
        }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour, bool lit = true)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-9f) return;
            normal.Normalize();
            Color shaded = lit ? Lit(colour, normal) : colour;
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            colours.Add(shaded); colours.Add(shaded); colours.Add(shaded); colours.Add(shaded);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
            triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-9f) return;
            normal.Normalize();
            Color shaded = Lit(colour, normal);
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            colours.Add(shaded); colours.Add(shaded); colours.Add(shaded); colours.Add(shaded);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
            triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
        }

        public void AddBox(Vector3 centre, Vector3 size, Quaternion rotation, Color colour)
        {
            Vector3 h = size * 0.5f;
            Vector3 p0 = centre + rotation * new Vector3(-h.x, -h.y, -h.z);
            Vector3 p1 = centre + rotation * new Vector3(h.x, -h.y, -h.z);
            Vector3 p2 = centre + rotation * new Vector3(h.x, h.y, -h.z);
            Vector3 p3 = centre + rotation * new Vector3(-h.x, h.y, -h.z);
            Vector3 p4 = centre + rotation * new Vector3(-h.x, -h.y, h.z);
            Vector3 p5 = centre + rotation * new Vector3(h.x, -h.y, h.z);
            Vector3 p6 = centre + rotation * new Vector3(h.x, h.y, h.z);
            Vector3 p7 = centre + rotation * new Vector3(-h.x, h.y, h.z);
            Face(p0, p4, p5, p1, colour); // bottom
            Face(p3, p2, p6, p7, colour); // top
            Face(p0, p3, p7, p4, colour); // left
            Face(p1, p5, p6, p2, colour); // right
            Face(p0, p1, p2, p3, colour); // back
            Face(p4, p7, p6, p5, colour); // front
        }

        public void AddBox(Vector3 centre, Vector3 size, Color colour) => AddBox(centre, size, Quaternion.identity, colour);

        public void AddBeam(Vector3 start, Vector3 end, float thickness, Color colour, float upBias = 0.0f)
        {
            Vector3 delta = end - start;
            if (delta.sqrMagnitude < 1e-6f) return;
            Vector3 up = Mathf.Abs(Vector3.Dot(delta.normalized, Vector3.up)) > 0.92f ? Vector3.forward : Vector3.up;
            Quaternion rotation = Quaternion.LookRotation(delta.normalized, up);
            AddBox((start + end) * 0.5f + rotation * (Vector3.up * upBias), new Vector3(thickness, thickness, delta.magnitude), rotation, colour);
        }

        public void AddCylinder(Vector3 start, Vector3 end, float radius, int sides, Color colour, bool caps = true)
        {
            Vector3 axis = end - start;
            float height = axis.magnitude;
            if (height < 1e-5f || sides < 3) return;
            Vector3 up = axis / height;
            Vector3 right = Vector3.Cross(up, Mathf.Abs(up.y) > 0.95f ? Vector3.forward : Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(right, up).normalized;
            Vector3 previous = right * radius;
            for (int i = 1; i <= sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Vector3 radial = right * Mathf.Cos(angle) * radius + forward * Mathf.Sin(angle) * radius;
                Vector3 a = start + previous;
                Vector3 b = start + radial;
                Vector3 c = end + radial;
                Vector3 d = end + previous;
                AddQuad(a, b, c, d, colour);
                previous = radial;
            }
            if (!caps) return;
            Vector3 capNormalTop = up;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 r0 = right * Mathf.Cos(a0) * radius + forward * Mathf.Sin(a0) * radius;
                Vector3 r1 = right * Mathf.Cos(a1) * radius + forward * Mathf.Sin(a1) * radius;
                AddTriangle(end, end + r0, end + r1, colour);
                AddTriangle(start, start + r1, start + r0, colour);
            }
        }

        public void AddTaperedCylinder(Vector3 start, Vector3 end, float startRadius, float endRadius, int sides, Color colour, bool caps = false)
        {
            Vector3 axis = end - start;
            float height = axis.magnitude;
            if (height < 1e-5f || sides < 3) return;
            Vector3 up = axis / height;
            Vector3 right = Vector3.Cross(up, Mathf.Abs(up.y) > 0.95f ? Vector3.forward : Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(right, up).normalized;
            Vector3 previousStart = start + right * startRadius;
            Vector3 previousEnd = end + right * endRadius;
            for (int i = 1; i <= sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Vector3 radial = right * Mathf.Cos(angle) + forward * Mathf.Sin(angle);
                Vector3 a = start + radial * startRadius;
                Vector3 b = end + radial * endRadius;
                AddQuad(previousStart, a, b, previousEnd, colour);
                previousStart = a; previousEnd = b;
            }
        }

        public void AddCone(Vector3 baseCentre, Vector3 tip, float radius, int sides, Color colour, bool cap = true)
        {
            Vector3 axis = tip - baseCentre;
            if (axis.sqrMagnitude < 1e-6f || sides < 3) return;
            Vector3 up = axis.normalized;
            Vector3 right = Vector3.Cross(up, Mathf.Abs(up.y) > 0.95f ? Vector3.forward : Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(right, up).normalized;
            Vector3 prev = baseCentre + right * radius;
            for (int i = 1; i <= sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Vector3 radial = right * Mathf.Cos(angle) * radius + forward * Mathf.Sin(angle) * radius;
                Vector3 point = baseCentre + radial;
                AddTriangle(prev, point, tip, colour);
                if (cap) AddTriangle(baseCentre, point, prev, colour);
                prev = point;
            }
        }

        public void AddSphere(Vector3 centre, float radius, int segments, int rings, Color colour)
        {
            for (int ring = 0; ring < rings; ring++)
            {
                float v0 = ring / (float)rings;
                float v1 = (ring + 1) / (float)rings;
                float phi0 = v0 * Mathf.PI;
                float phi1 = v1 * Mathf.PI;
                for (int segment = 0; segment < segments; segment++)
                {
                    float u0 = segment / (float)segments;
                    float u1 = (segment + 1) / (float)segments;
                    Vector3 p0 = centre + new Vector3(Mathf.Sin(phi0) * Mathf.Cos(u0 * Mathf.PI * 2f), Mathf.Cos(phi0), Mathf.Sin(phi0) * Mathf.Sin(u0 * Mathf.PI * 2f)) * radius;
                    Vector3 p1 = centre + new Vector3(Mathf.Sin(phi1) * Mathf.Cos(u0 * Mathf.PI * 2f), Mathf.Cos(phi1), Mathf.Sin(phi1) * Mathf.Sin(u0 * Mathf.PI * 2f)) * radius;
                    Vector3 p2 = centre + new Vector3(Mathf.Sin(phi1) * Mathf.Cos(u1 * Mathf.PI * 2f), Mathf.Cos(phi1), Mathf.Sin(phi1) * Mathf.Sin(u1 * Mathf.PI * 2f)) * radius;
                    Vector3 p3 = centre + new Vector3(Mathf.Sin(phi0) * Mathf.Cos(u1 * Mathf.PI * 2f), Mathf.Cos(phi0), Mathf.Sin(phi0) * Mathf.Sin(u1 * Mathf.PI * 2f)) * radius;
                    AddQuad(p0, p1, p2, p3, colour);
                }
            }
        }

        public void AddDisc(Vector3 centre, Vector3 normal, float radius, int sides, Color colour)
        {
            normal.Normalize();
            Vector3 right = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.95f ? Vector3.forward : Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(right, normal).normalized;
            Vector3 prev = centre + right * radius;
            for (int i = 1; i <= sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Vector3 point = centre + right * Mathf.Cos(angle) * radius + forward * Mathf.Sin(angle) * radius;
                AddTriangle(centre, prev, point, colour);
                prev = point;
            }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Clear()
        {
            vertices.Clear(); colours.Clear(); triangles.Clear();
        }
    }

    public static class ApacheGeometry
    {
        public static Mesh Quad(string name = "Quad")
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f)
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            // A perfectly flat, zero-depth bounds can be frustum-culled when the camera looks straight at it.
            // Give the shared quad a little local depth; the renderer bounds are not the visible mesh.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 0.25f));
            return mesh;
        }

        public static Mesh Circle(float radius, int sides)
        {
            var mesh = new Mesh { name = "Circle" };
            var verts = new Vector3[sides + 1];
            var uvs = new Vector2[sides + 1];
            var tris = new int[sides * 3];
            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0);
                uvs[i + 1] = new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f);
                tris[i * 3] = 0;
                tris[i * 3 + 1] = 1 + i;
                tris[i * 3 + 2] = 1 + (i + 1) % sides;
            }
            var colours = new Color[verts.Length];
            for (int i = 0; i < colours.Length; i++) colours[i] = Color.white;
            mesh.vertices = verts; mesh.uv = uvs; mesh.colors = colours; mesh.triangles = tris;
            mesh.RecalculateBounds();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(radius * 2f, radius * 2f, 0.25f));
            return mesh;
        }
    }

    /// <summary>Runtime textures and material factory shared by all of Apache Strike.</summary>
    public sealed class ApacheMaterials
    {
        public Material Opaque { get; private set; }
        public Material Sky { get; private set; }
        public Material Water { get; private set; }
        public Material Additive { get; private set; }
        public Material Alpha { get; private set; }
        public Material Glass { get; private set; }
        public Material Panel { get; private set; }
        public Material TexturedOpaque { get; private set; }
        public Texture2D SoftCircle { get; private set; }
        public Texture2D SoftRing { get; private set; }
        public Texture2D White { get; private set; }
        public Sprite CircleSprite { get; private set; }

        public ApacheMaterials()
        {
            Shader opaqueShader = Shader.Find("Mayhem/Apache Vertex Lit");
            Shader skyShader = Shader.Find("Mayhem/Apache Sky");
            Shader waterShader = Shader.Find("Mayhem/Apache Water");
            Shader additiveShader = Shader.Find("Mayhem/Apache Additive");
            Shader alphaShader = Shader.Find("Mayhem/Apache Alpha");
            Shader panelShader = Shader.Find("Mayhem/Apache Panel");
            Shader texturedShader = Shader.Find("Mayhem/Apache Textured");
            if (opaqueShader == null) opaqueShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (skyShader == null) skyShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (waterShader == null) waterShader = opaqueShader;
            if (additiveShader == null) additiveShader = Shader.Find("Sprites/Default");
            if (alphaShader == null) alphaShader = Shader.Find("Sprites/Default");
            if (panelShader == null) panelShader = alphaShader;
            if (texturedShader == null) texturedShader = Shader.Find("Universal Render Pipeline/Unlit");

            White = Texture2D.whiteTexture;
            SoftCircle = MakeRadialTexture(64, false);
            SoftRing = MakeRadialTexture(96, true);
            Opaque = new Material(opaqueShader) { name = "Apache opaque" };
            Sky = new Material(skyShader) { name = "Apache sky" };
            Water = new Material(waterShader) { name = "Apache water" };
            Additive = new Material(additiveShader) { name = "Apache additive" };
            Alpha = new Material(alphaShader) { name = "Apache alpha" };
            Glass = new Material(alphaShader) { name = "Apache canopy" };
            Panel = new Material(panelShader) { name = "Apache panel" };
            if (Panel.HasProperty("_Color")) Panel.SetColor("_Color", new Color(0.008f, 0.018f, 0.026f, 0.94f));
            TexturedOpaque = new Material(texturedShader) { name = "Apache textured" };
            if (TexturedOpaque.HasProperty("_MainTex")) TexturedOpaque.SetTexture("_MainTex", White);
            if (TexturedOpaque.HasProperty("_Color")) TexturedOpaque.SetColor("_Color", Color.white);
            ApplyMainTexture(Additive, SoftCircle);
            ApplyMainTexture(Alpha, SoftCircle);
            ApplyMainTexture(Glass, White);
            if (Glass.HasProperty("_Color")) Glass.SetColor("_Color", new Color(0.52f, 0.74f, 0.82f, 1f));
            if (Glass.HasProperty("_FogColor")) Glass.SetColor("_FogColor", new Color(0.4f, 0.6f, 0.7f, 1f));
            CircleSprite = Sprite.Create(MakeUISoftCircle(64), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f);
        }

        public void ApplyMap(ApacheMap def)
        {
            SetFog(Opaque, def.fogColor, def.fogStart, def.fogEnd);
            SetFog(Alpha, def.fogColor, def.fogStart, def.fogEnd);
            SetFog(Glass, def.fogColor, def.fogStart, def.fogEnd);
            if (Sky != null)
            {
                SetColor(Sky, "_TopColor", def.skyZenith);
                SetColor(Sky, "_HorizonColor", def.skyHorizon);
                SetColor(Sky, "_SunColor", def.sunColor);
                Sky.SetVector("_SunDir", def.sunDirection.normalized);
                Sky.SetFloat("_Night", def.night);
                Sky.SetFloat("_StarStrength", def.starStrength);
            }
            if (Water != null)
            {
                SetColor(Water, "_DeepColor", def.waterDeep);
                SetColor(Water, "_ShallowColor", def.waterShallow);
                SetColor(Water, "_SunColor", def.sunColor);
                Water.SetVector("_SunDir", def.sunDirection.normalized);
                SetColor(Water, "_FogColor", def.fogColor);
                Water.SetFloat("_FogStart", def.fogStart);
                Water.SetFloat("_FogEnd", def.fogEnd);
                Water.SetFloat("_WaveHeight", def.waveHeight);
                Water.SetFloat("_WaveScale", def.waveScale);
                Water.SetVector("_IslandA", new Vector4(def.enemyCenter.x, def.enemyCenter.y, def.enemyCenter.z, def.enemyRadius));
                Water.SetVector("_IslandB", new Vector4(def.friendlyCenter.x, def.friendlyCenter.y, def.friendlyCenter.z, def.friendlyRadius));
            }
        }

        static void SetFog(Material material, Color color, float start, float end)
        {
            if (material == null) return;
            SetColor(material, "_FogColor", color);
            if (material.HasProperty("_FogStart")) material.SetFloat("_FogStart", start);
            if (material.HasProperty("_FogEnd")) material.SetFloat("_FogEnd", end);
        }

        static void SetColor(Material material, string property, Color color)
        {
            if (material.HasProperty(property)) material.SetColor(property, color);
        }

        static void ApplyMainTexture(Material material, Texture texture)
        {
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        }

        public Material Textured(Texture2D texture, string name)
        {
            var material = new Material(TexturedOpaque) { name = name };
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            return material;
        }

        public void Dispose()
        {
            if (Opaque != null) UnityEngine.Object.Destroy(Opaque);
            if (Sky != null) UnityEngine.Object.Destroy(Sky);
            if (Water != null) UnityEngine.Object.Destroy(Water);
            if (Additive != null) UnityEngine.Object.Destroy(Additive);
            if (Alpha != null) UnityEngine.Object.Destroy(Alpha);
            if (Glass != null) UnityEngine.Object.Destroy(Glass);
            if (Panel != null) UnityEngine.Object.Destroy(Panel);
            if (TexturedOpaque != null) UnityEngine.Object.Destroy(TexturedOpaque);
            if (SoftCircle != null) UnityEngine.Object.Destroy(SoftCircle);
            if (SoftRing != null) UnityEngine.Object.Destroy(SoftRing);
            if (CircleSprite != null) UnityEngine.Object.Destroy(CircleSprite);
        }

        static Texture2D MakeRadialTexture(int size, bool ring)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = ring ? "Apache soft ring" : "Apache soft circle", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            float h = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - h) / h;
                float dy = (y - h) / h;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha;
                if (ring)
                {
                    alpha = Mathf.Clamp01(1f - Mathf.Abs(d - 0.78f) / 0.2f);
                    alpha = alpha * alpha;
                }
                else
                {
                    alpha = Mathf.Clamp01(1f - d);
                    alpha = alpha * alpha * (3f - 2f * alpha);
                }
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        static Texture2D MakeUISoftCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            float h = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - h) * (x - h) + (y - h) * (y - h)) / h;
                float a = Mathf.Clamp01((1f - d) * 8f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }
    }
}
