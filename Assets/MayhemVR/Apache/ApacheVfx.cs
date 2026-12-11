using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MayhemVR
{
    /// <summary>One-mesh particle system and tracer ribbons. Everything is camera-facing quads in two draw calls,
    /// which keeps the sky full of fire and smoke without giving the Quest a pile of ParticleSystems.</summary>
    public sealed class ApacheVfx
    {
        const int MaxGlow = 260;
        const int MaxAlpha = 360;
        const int MaxTracers = 96;

        struct Particle
        {
            public bool active;
            public Vector3 position;
            public Vector3 velocity;
            public float width, height;
            public float life, maxLife;
            public float gravity, drag;
            public float rotation, spin;
            public Color colour;
        }

        struct Tracer
        {
            public bool active;
            public Vector3 from, to;
            public float life, maxLife, width;
            public Color colour;
        }

        readonly Particle[] glow = new Particle[MaxGlow];
        readonly Particle[] alpha = new Particle[MaxAlpha];
        readonly Tracer[] tracers = new Tracer[MaxTracers];
        readonly List<Vector3> verts = new List<Vector3>(MaxAlpha * 4);
        readonly List<Color> colours = new List<Color>(MaxAlpha * 4);
        readonly List<Vector2> uvs = new List<Vector2>(MaxAlpha * 4);
        readonly List<int> triangles = new List<int>(MaxAlpha * 6);
        readonly Mesh glowMesh, alphaMesh, tracerMesh;
        readonly MeshRenderer glowRenderer, alphaRenderer, tracerRenderer;
        readonly Material ringMaterial;
        readonly Transform ringRoot;
        readonly MeshRenderer[] rings = new MeshRenderer[5];
        readonly float[] ringLife = new float[5];
        readonly float[] ringMax = new float[5];
        readonly float[] ringSize = new float[5];
        Camera camera;
        int nextGlow, nextAlpha, nextTracer, nextRing;
        float weatherBudget;

        public ApacheVfx(ApacheMaterials materials, Transform parent)
        {
            var glowGo = new GameObject("Glow particles");
            glowGo.transform.SetParent(parent, false);
            glowMesh = glowGo.AddComponent<MeshFilter>().mesh = new Mesh { name = "Apache glow particles" };
            glowMesh.MarkDynamic();
            glowRenderer = glowGo.AddComponent<MeshRenderer>();
            glowRenderer.sharedMaterial = materials.Additive;
            glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            glowRenderer.receiveShadows = false;
            glowRenderer.lightProbeUsage = LightProbeUsage.Off;

            var alphaGo = new GameObject("Smoke particles");
            alphaGo.transform.SetParent(parent, false);
            alphaMesh = alphaGo.AddComponent<MeshFilter>().mesh = new Mesh { name = "Apache smoke particles" };
            alphaMesh.MarkDynamic();
            alphaRenderer = alphaGo.AddComponent<MeshRenderer>();
            alphaRenderer.sharedMaterial = materials.Alpha;
            alphaRenderer.shadowCastingMode = ShadowCastingMode.Off;
            alphaRenderer.receiveShadows = false;
            alphaRenderer.lightProbeUsage = LightProbeUsage.Off;

            var tracerGo = new GameObject("Tracers");
            tracerGo.transform.SetParent(parent, false);
            tracerMesh = tracerGo.AddComponent<MeshFilter>().mesh = new Mesh { name = "Apache tracers" };
            tracerMesh.MarkDynamic();
            tracerRenderer = tracerGo.AddComponent<MeshRenderer>();
            var tracerMaterial = new Material(materials.Additive) { name = "Apache tracer material" };
            if (tracerMaterial.HasProperty("_MainTex")) tracerMaterial.SetTexture("_MainTex", materials.White);
            tracerRenderer.sharedMaterial = tracerMaterial;
            tracerRenderer.shadowCastingMode = ShadowCastingMode.Off;
            tracerRenderer.receiveShadows = false;
            tracerRenderer.lightProbeUsage = LightProbeUsage.Off;

            ringMaterial = new Material(materials.Additive) { name = "Apache shock ring" };
            if (ringMaterial.HasProperty("_MainTex")) ringMaterial.SetTexture("_MainTex", materials.SoftRing);
            ringRoot = new GameObject("Shock rings").transform;
            ringRoot.SetParent(parent, false);
            for (int i = 0; i < rings.Length; i++)
            {
                var go = new GameObject("Shock ring " + i);
                go.transform.SetParent(ringRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = ApacheGeometry.Circle(1f, 36);
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = ringMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.enabled = false;
                rings[i] = renderer;
            }
        }

        public void SetCamera(Camera cam) => camera = cam;

        public void Tick(float dt)
        {
            if (camera == null) return;
            UpdateParticles(glow, dt);
            UpdateParticles(alpha, dt);
            UpdateTracers(dt);
            BuildParticles(glow, glowMesh);
            BuildParticles(alpha, alphaMesh);
            BuildTracers();
            UpdateRings(dt);
        }

        void UpdateParticles(Particle[] particles, float dt)
        {
            for (int i = 0; i < particles.Length; i++)
            {
                if (!particles[i].active) continue;
                var p = particles[i];
                p.life -= dt;
                if (p.life <= 0f || p.width <= 0.0001f)
                {
                    p.active = false;
                    particles[i] = p;
                    continue;
                }
                p.velocity.y -= p.gravity * dt;
                p.velocity *= Mathf.Clamp01(1f - p.drag * dt);
                p.position += p.velocity * dt;
                p.rotation += p.spin * dt;
                particles[i] = p;
            }
        }

        void BuildParticles(Particle[] particles, Mesh mesh)
        {
            verts.Clear(); colours.Clear(); uvs.Clear(); triangles.Clear();
            Vector3 camPos = camera.transform.position;
            Vector3 camRight = camera.transform.right;
            Vector3 camUp = camera.transform.up;
            for (int i = 0; i < particles.Length; i++)
            {
                var p = particles[i];
                if (!p.active) continue;
                float fade = Mathf.Clamp01(p.life / Mathf.Max(0.0001f, p.maxLife));
                fade = fade * fade * (3f - 2f * fade);
                Color colour = p.colour;
                colour.a *= fade;
                float c = Mathf.Cos(p.rotation), s = Mathf.Sin(p.rotation);
                Vector3 right = (camRight * c + camUp * s) * p.width;
                Vector3 up = (-camRight * s + camUp * c) * p.height;
                Vector3 a = p.position - right - up;
                Vector3 b = p.position - right + up;
                Vector3 cPos = p.position + right + up;
                Vector3 d = p.position + right - up;
                int index = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(cPos); verts.Add(d);
                colours.Add(colour); colours.Add(colour); colours.Add(colour); colours.Add(colour);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(1, 0));
                triangles.Add(index); triangles.Add(index + 1); triangles.Add(index + 2);
                triangles.Add(index); triangles.Add(index + 2); triangles.Add(index + 3);
            }
            Apply(mesh, verts, colours, uvs, triangles);
        }

        void UpdateTracers(float dt)
        {
            for (int i = 0; i < tracers.Length; i++)
            {
                if (!tracers[i].active) continue;
                var t = tracers[i];
                t.life -= dt;
                if (t.life <= 0f) t.active = false;
                tracers[i] = t;
            }
        }

        void BuildTracers()
        {
            verts.Clear(); colours.Clear(); uvs.Clear(); triangles.Clear();
            Vector3 camPos = camera.transform.position;
            for (int i = 0; i < tracers.Length; i++)
            {
                var t = tracers[i];
                if (!t.active) continue;
                Vector3 direction = t.to - t.from;
                if (direction.sqrMagnitude < 0.00001f) continue;
                Vector3 view = camPos - (t.from + t.to) * 0.5f;
                Vector3 side = Vector3.Cross(direction.normalized, view.normalized);
                if (side.sqrMagnitude < 0.001f) side = camera.transform.right;
                side = side.normalized * t.width;
                float fade = Mathf.Clamp01(t.life / t.maxLife);
                Color colour = t.colour;
                colour.a *= fade;
                Vector3 a = t.from - side, b = t.from + side, c = t.to + side, d = t.to - side;
                int index = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                colours.Add(colour); colours.Add(colour); colours.Add(colour); colours.Add(colour);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(1, 0));
                triangles.Add(index); triangles.Add(index + 1); triangles.Add(index + 2);
                triangles.Add(index); triangles.Add(index + 2); triangles.Add(index + 3);
            }
            Apply(tracerMesh, verts, colours, uvs, triangles);
        }

        void Apply(Mesh mesh, List<Vector3> v, List<Color> c, List<Vector2> uv, List<int> t)
        {
            mesh.Clear();
            if (v.Count == 0)
            {
                mesh.bounds = new Bounds(camera.transform.position, Vector3.one * 10f);
                return;
            }
            mesh.SetVertices(v);
            mesh.SetColors(c);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.bounds = new Bounds(camera.transform.position, Vector3.one * 12000f);
        }

        public void TracerLine(Vector3 from, Vector3 to, Color colour, float width = 0.12f, float life = 0.055f)
        {
            var t = new Tracer { active = true, from = from, to = to, colour = colour, width = width, life = life, maxLife = life };
            tracers[nextTracer++ % MaxTracers] = t;
        }

        public void Glow(Vector3 position, Vector3 velocity, float size, Color colour, float life, float gravity = 0f, float drag = 0.7f)
        {
            var p = new Particle
            {
                active = true, position = position, velocity = velocity, width = size, height = size,
                colour = colour, life = life, maxLife = life, gravity = gravity, drag = drag,
                rotation = Random.Range(0f, 6.28f), spin = Random.Range(-2f, 2f)
            };
            glow[nextGlow++ % MaxGlow] = p;
        }

        public void Smoke(Vector3 position, Vector3 velocity, float size, Color colour, float life, float gravity = -0.2f, float drag = 0.8f, float spin = 0.4f)
        {
            var p = new Particle
            {
                active = true, position = position, velocity = velocity, width = size, height = size,
                colour = colour, life = life, maxLife = life, gravity = gravity, drag = drag,
                rotation = Random.Range(0f, 6.28f), spin = Random.Range(-spin, spin)
            };
            alpha[nextAlpha++ % MaxAlpha] = p;
        }

        public void Weather(ApacheMap map, Vector3 center, float dt)
        {
            if (map.weatherKind == 0 || map.weatherRate <= 0f) return;
            weatherBudget += map.weatherRate * dt;
            int count = Mathf.Min(18, Mathf.FloorToInt(weatherBudget));
            weatherBudget -= count;
            for (int i = 0; i < count; i++)
            {
                Vector3 position = center + new Vector3(Random.Range(-45f, 45f), Random.Range(10f, 34f), Random.Range(-45f, 45f));
                if (map.weatherKind == 1) // snow
                {
                    Smoke(position, new Vector3(Random.Range(-1.4f, 1.4f), Random.Range(-2.2f, -1.2f), Random.Range(-1.4f, 1.4f)), Random.Range(0.03f, 0.07f), new Color(0.92f, 0.97f, 1f, 0.55f), Random.Range(3.5f, 6f), 0f, 0.05f, 0.2f);
                }
                else if (map.weatherKind == 2) // rain
                {
                    Smoke(position, new Vector3(Random.Range(-2f, 2f), Random.Range(-30f, -22f), Random.Range(-2f, 2f)), 0.035f, new Color(0.62f, 0.82f, 0.95f, 0.38f), Random.Range(1.2f, 2f), 0f, 0.02f, 0f);
                }
                else // ash
                {
                    Smoke(position, new Vector3(Random.Range(-2.5f, 2.5f), Random.Range(-1.6f, -0.5f), Random.Range(-2.5f, 2.5f)), Random.Range(0.035f, 0.09f), new Color(0.22f, 0.18f, 0.16f, 0.6f), Random.Range(4f, 7f), 0f, 0.1f, 0.5f);
                }
            }
        }

        public void Explosion(Vector3 position, float size, bool ground = true)
        {
            Glow(position, Vector3.up * size * 0.8f, size * 1.35f, new Color(1f, 0.64f, 0.22f, 1f), 0.34f, 0f, 0.8f);
            Glow(position, Vector3.zero, size * 0.9f, new Color(1f, 0.94f, 0.7f, 1f), 0.18f, 0f, 0f);
            for (int i = 0; i < 16; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                direction.y = Mathf.Abs(direction.y) * 1.2f + 0.1f;
                Glow(position + direction * size * 0.25f, direction * Random.Range(size * 1.4f, size * 4f), Random.Range(0.35f, 1.15f) * size * 0.22f, new Color(1f, Random.Range(0.4f, 0.8f), 0.16f, 1f), Random.Range(0.3f, 0.85f), 5f, 1.6f);
            }
            for (int i = 0; i < 11; i++)
            {
                Vector3 direction = Random.insideUnitSphere;
                direction.y = Mathf.Abs(direction.y) * 0.9f + 0.2f;
                Smoke(position + direction * size * 0.18f, direction * Random.Range(size * 0.35f, size * 1.3f), Random.Range(0.8f, 2.2f) * size * 0.32f, new Color(0.19f, 0.16f, 0.15f, 0.7f), Random.Range(1.4f, 3.4f), -0.8f, 0.9f, 0.6f);
            }
            if (ground) Shockwave(position, size * 2.2f);
        }

        public void Impact(Vector3 position, Vector3 normal, float scale = 1f)
        {
            for (int i = 0; i < 5; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                direction.y = Mathf.Abs(direction.y);
                Glow(position, direction * Random.Range(2f, 8f) * scale, Random.Range(0.16f, 0.4f) * scale, new Color(1f, 0.75f, 0.35f, 1f), Random.Range(0.18f, 0.45f), 6f, 1.5f);
            }
            Smoke(position, normal * 1.5f + Vector3.up, Random.Range(0.15f, 0.35f) * scale, new Color(0.35f, 0.32f, 0.28f, 0.5f), Random.Range(0.7f, 1.4f), -0.5f, 1f, 0.5f);
        }

        public void Shockwave(Vector3 position, float size)
        {
            int index = nextRing++ % rings.Length;
            rings[index].transform.position = position + Vector3.up * 0.35f;
            rings[index].transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            rings[index].transform.localScale = Vector3.one * 0.4f;
            rings[index].enabled = true;
            ringLife[index] = 0.55f;
            ringMax[index] = 0.55f;
            ringSize[index] = size;
        }

        void UpdateRings(float dt)
        {
            for (int i = 0; i < rings.Length; i++)
            {
                if (!rings[i].enabled) continue;
                ringLife[i] -= dt;
                if (ringLife[i] <= 0f) { rings[i].enabled = false; continue; }
                float t = 1f - ringLife[i] / ringMax[i];
                float scale = ringSize[i] * (0.4f + t * 1.8f);
                rings[i].transform.localScale = new Vector3(scale, scale, scale);
                var block = new MaterialPropertyBlock();
                block.SetColor("_Color", new Color(1f, 0.72f, 0.38f, 1f - t));
                rings[i].SetPropertyBlock(block);
            }
        }

        public void Destroy()
        {
            if (glowMesh != null) Object.Destroy(glowMesh);
            if (alphaMesh != null) Object.Destroy(alphaMesh);
            if (tracerMesh != null) Object.Destroy(tracerMesh);
            if (ringMaterial != null) Object.Destroy(ringMaterial);
        }
    }
}
