using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MayhemVR
{
    public sealed class ApacheSearchlight
    {
        public Transform Pivot;
        public float Speed = 12f;
        public float Phase;
        public float Tilt = -10f;
        public void Tick(float time)
        {
            if (Pivot == null) return;
            float yaw = Phase + time * Speed;
            Pivot.localRotation = Quaternion.Euler(Tilt + Mathf.Sin(time * 0.31f + Phase) * 5f, yaw, 0f);
        }
    }

    /// <summary>Builds the menu backdrop and the five island operations. The entire static world is one
    /// vertex-coloured mesh, which keeps the scene at a handful of draw calls and 90 Hz friendly.</summary>
    public sealed class ApacheWorld
    {
        public GameObject Root;
        public ApacheMap Map;
        public Transform TargetParent;
        public readonly List<ApacheTarget> AllTargets = new List<ApacheTarget>();
        public readonly List<ApacheTarget> Silos = new List<ApacheTarget>();
        public readonly List<ApacheTarget> RidgeTowers = new List<ApacheTarget>();
        public readonly List<ApacheTarget> AaTargets = new List<ApacheTarget>();
        public readonly List<ApacheTarget> PerimeterTowers = new List<ApacheTarget>();
        public ApacheTarget Radar;
        public readonly List<ApacheSearchlight> Searchlights = new List<ApacheSearchlight>();
        public Vector3 SpawnPosition;
        public float SpawnYaw;
        public Vector3 FriendlyPad;
        public Vector3 EnemyBaseCentre;
        public bool MenuOnly;
        public Material AlphaMaterial { get; private set; }

        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<Material> ownedMaterials = new List<Material>();
        readonly List<GameObject> wrecks = new List<GameObject>();
        ApacheMaterials materials;
        ApacheMeshBuilder alphaBuilder;
        System.Random random;
        float RandomRange(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());

        public void Build(ApacheMaterials sharedMaterials, ApacheMap map, Transform parent, bool menuOnly)
        {
            materials = sharedMaterials;
            Map = map;
            MenuOnly = menuOnly;
            random = new System.Random(map.seed);
            Root = new GameObject(menuOnly ? "Apache briefing world" : "Apache operation: " + map.title);
            Root.transform.SetParent(parent, false);
            FriendlyPad = map.FriendlyPad;
            EnemyBaseCentre = new Vector3(map.enemyCenter.x, map.baseHeight, map.enemyCenter.z);
            SpawnPosition = new Vector3(map.friendlyCenter.x, 175f, map.friendlyCenter.z - 505f);
            SpawnYaw = 0f;
            materials.ApplyMap(map);

            CreateSky();
            CreateWater();
            TargetParent = new GameObject("Enemy targets").transform;
            TargetParent.SetParent(Root.transform, false);

            var opaque = new ApacheMeshBuilder
            {
                SunDirection = map.sunDirection,
                Ambient = map.ambient,
                SunStrength = map.sunStrength
            };
            alphaBuilder = new ApacheMeshBuilder
            {
                SunDirection = map.sunDirection,
                Ambient = map.ambient,
                SunStrength = map.sunStrength
            };

            if (!menuOnly)
            {
                AddTerrain(opaque, map.enemyCenter, map.enemyRadius, 190, false);
                AddEnemyBase(opaque, alphaBuilder);
            }
            AddTerrain(opaque, map.friendlyCenter, map.friendlyRadius, 84, true);
            AddFriendlyBase(opaque, alphaBuilder);
            AddDistantIslands(opaque);
            AddClouds(opaque);
            AddVegetation(opaque);
            CreateStaticMesh(opaque, "Apache island mesh", materials.Opaque);
            CreateAlphaMesh(alphaBuilder);
            if (!menuOnly) BuildTargets();
        }

        void CreateSky()
        {
            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "Apache sky dome";
            var collider = sky.GetComponent<Collider>();
            if (collider != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(collider); else UnityEngine.Object.DestroyImmediate(collider); } // the editor preview builds worlds outside play mode
            sky.transform.SetParent(Root.transform, false);
            sky.transform.localScale = Vector3.one * 11000f;
            var renderer = sky.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.Sky;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
        }

        void CreateWater()
        {
            var mesh = GridMesh(11000f, 170); // covers the whole flight area (4.6 km from the target island) and the friendly base
            meshes.Add(mesh);
            var go = new GameObject("Apache ocean");
            go.transform.SetParent(Root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.Water;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
        }

        void CreateStaticMesh(ApacheMeshBuilder builder, string name, Material material)
        {
            var mesh = builder.Build(name);
            meshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(Root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
        }

        void CreateAlphaMesh(ApacheMeshBuilder builder)
        {
            if (builder.VertexCount == 0) return;
            var mesh = builder.Build("Apache transparent details");
            meshes.Add(mesh);
            var go = new GameObject("Camo nets and haze");
            go.transform.SetParent(Root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            AlphaMaterial = new Material(materials.Alpha) { name = "Apache camo material" };
            if (AlphaMaterial.HasProperty("_MainTex")) AlphaMaterial.SetTexture("_MainTex", materials.White);
            if (AlphaMaterial.HasProperty("_Color")) AlphaMaterial.SetColor("_Color", Color.white);
            if (AlphaMaterial.HasProperty("_FogColor")) AlphaMaterial.SetColor("_FogColor", Map.fogColor);
            if (AlphaMaterial.HasProperty("_FogStart")) AlphaMaterial.SetFloat("_FogStart", Map.fogStart);
            if (AlphaMaterial.HasProperty("_FogEnd")) AlphaMaterial.SetFloat("_FogEnd", Map.fogEnd);
            ownedMaterials.Add(AlphaMaterial);
            renderer.sharedMaterial = AlphaMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
        }

        Mesh GridMesh(float size, int cells)
        {
            var mesh = new Mesh { name = "Apache ocean grid", indexFormat = IndexFormat.UInt32 };
            var verts = new Vector3[(cells + 1) * (cells + 1)];
            var tris = new int[cells * cells * 6];
            float half = size * 0.5f;
            float step = size / cells;
            int vi = 0, ti = 0;
            for (int z = 0; z <= cells; z++)
            for (int x = 0; x <= cells; x++)
                verts[vi++] = new Vector3(-half + x * step, 0f, -half + z * step);
            for (int z = 0; z < cells; z++)
            for (int x = 0; x < cells; x++)
            {
                int a = z * (cells + 1) + x;
                int b = a + 1;
                int c = a + cells + 1;
                int d = c + 1;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
            }
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------------------------------------------------------- terrain
        void AddTerrain(ApacheMeshBuilder builder, Vector3 center, float radius, int cells, bool friendly)
        {
            float extent = radius * 1.28f;
            float step = extent * 2f / cells;
            var heights = new float[(cells + 1) * (cells + 1)];
            for (int z = 0; z <= cells; z++)
            for (int x = 0; x <= cells; x++)
            {
                float wx = center.x - extent + x * step;
                float wz = center.z - extent + z * step;
                heights[z * (cells + 1) + x] = friendly ? Map.FriendlyHeight(wx, wz) : Map.EnemyHeight(wx, wz);
            }
            for (int z = 0; z < cells; z++)
            for (int x = 0; x < cells; x++)
            {
                float x0 = center.x - extent + x * step;
                float z0 = center.z - extent + z * step;
                float x1 = x0 + step;
                float z1 = z0 + step;
                float h00 = heights[z * (cells + 1) + x];
                float h10 = heights[z * (cells + 1) + x + 1];
                float h01 = heights[(z + 1) * (cells + 1) + x];
                float h11 = heights[(z + 1) * (cells + 1) + x + 1];
                if (h00 < -3f && h10 < -3f && h01 < -3f && h11 < -3f) continue;
                Vector3 p00 = new Vector3(x0, h00, z0);
                Vector3 p10 = new Vector3(x1, h10, z0);
                Vector3 p01 = new Vector3(x0, h01, z1);
                Vector3 p11 = new Vector3(x1, h11, z1);
                AddTerrainTriangle(builder, p00, p01, p10, friendly);
                AddTerrainTriangle(builder, p10, p01, p11, friendly);
                // Occasional low wall/shore rock at the waterline adds a crisp silhouette.
                float average = (h00 + h10 + h01 + h11) * 0.25f;
                if (average > 0.2f && average < 3.4f && random.NextDouble() < 0.025)
                {
                    float rx = (x0 + x1) * 0.5f;
                    float rz = (z0 + z1) * 0.5f;
                    float ry = (h00 + h10 + h01 + h11) * 0.25f;
                    builder.AddBox(new Vector3(rx, ry + 0.5f, rz), new Vector3(step * 0.7f, RandomRange(0.7f, 2.4f), step * 0.7f), Quaternion.Euler(0f, RandomRange(0f, 360f), 0f), Map.rock);
                }
            }
        }

        void AddTerrainTriangle(ApacheMeshBuilder builder, Vector3 a, Vector3 b, Vector3 c, bool friendly)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            float slope = 1f - Mathf.Clamp01(normal.y);
            float height = (a.y + b.y + c.y) / 3f;
            Color colour = TerrainColour(height, slope, (a.x + b.x + c.x) / 3f, (a.z + b.z + c.z) / 3f, friendly);
            builder.AddTriangle(a, b, c, colour);
        }

        Color TerrainColour(float height, float slope, float x, float z, bool friendly)
        {
            Color colour;
            if (height < 1.2f)
                colour = Color.Lerp(Map.sand * 0.72f, Map.sand, Mathf.Clamp01((height + 4f) / 5.2f));
            else if (height < Map.baseHeight * 0.75f)
                colour = Color.Lerp(Map.sand, Map.grass, Mathf.InverseLerp(1.2f, Map.baseHeight * 0.75f, height));
            else
                colour = Map.grass;
            if (slope > 0.34f) colour = Color.Lerp(colour, Map.rock, Mathf.InverseLerp(0.34f, 0.78f, slope));
            if (height > Map.baseHeight + Map.mountainHeight * 0.52f)
                colour = Color.Lerp(colour, Map.rock, Mathf.InverseLerp(Map.baseHeight + Map.mountainHeight * 0.52f, Map.baseHeight + Map.mountainHeight, height));
            if (Map.arctic && height > Map.baseHeight * 1.45f && slope < 0.72f)
                colour = Color.Lerp(colour, new Color(0.92f, 0.97f, 1f), Mathf.InverseLerp(Map.baseHeight * 1.45f, Map.baseHeight + Map.mountainHeight, height));
            if (Map.lava)
            {
                if (height < Map.baseHeight * 0.7f) colour = Color.Lerp(colour, new Color(0.11f, 0.09f, 0.1f), 0.65f);
                if (height > Map.baseHeight * 1.6f) colour = Color.Lerp(colour, new Color(0.16f, 0.13f, 0.15f), 0.4f);
                if (slope > 0.62f && Mathf.PerlinNoise(x * 0.07f, z * 0.07f) > 0.64f)
                    colour = Color.Lerp(colour, new Color(1f, 0.27f, 0.06f), 0.8f);
            }
            if (Map.desert)
                colour = Color.Lerp(colour, Map.rock, Mathf.Clamp01((height - Map.baseHeight * 0.8f) / (Map.mountainHeight * 0.8f)) * 0.55f);
            if (friendly) colour = Color.Lerp(colour, new Color(0.46f, 0.56f, 0.35f), 0.18f);
            float variance = 0.9f + Mathf.PerlinNoise(x * 0.09f + 5.1f, z * 0.09f + 2.7f) * 0.2f;
            return new Color(colour.r * variance, colour.g * variance, colour.b * variance, 1f);
        }

        // ---------------------------------------------------------------- enemy base
        void AddEnemyBase(ApacheMeshBuilder builder, ApacheMeshBuilder alpha)
        {
            Quaternion baseRotation = Quaternion.Euler(0f, Map.baseYaw, 0f);
            Vector3 P(float x, float z) => Map.BaseLocal(x, z);
            Quaternion R(float yaw) => Quaternion.Euler(0f, Map.baseYaw + yaw, 0f);

            // Main runway and apron.
            AddRunway(builder, P(0f, 0f), R(0f), 26f, 230f, true);
            builder.AddBox(P(-62f, 0f) + Vector3.up * 0.12f, new Vector3(76f, 0.35f, 54f), R(0f), Map.concrete * 0.92f);
            builder.AddBox(P(-45f, 0f) + Vector3.up * 0.15f, new Vector3(30f, 0.4f, 14f), R(0f), Map.concrete * 0.86f);
            // Painted taxi line.
            for (int i = -3; i <= 3; i++)
                builder.AddBox(P(-32f + i * 8f, 0f) + Vector3.up * 0.36f, new Vector3(4f, 0.03f, 0.7f), R(0f), Map.accent * 0.65f);

            // Hangars with their doors toward the apron.
            AddHangar(builder, P(-118f, -78f), R(90f), 34f, 43f, 8.5f, Map.concrete, Map.metal);
            AddHangar(builder, P(-118f, 0f), R(90f), 34f, 43f, 8.5f, Map.concrete, Map.metal);
            AddHangar(builder, P(-118f, 78f), R(90f), 34f, 43f, 8.5f, Map.concrete, Map.metal);

            // Control tower and command bunker.
            AddControlTower(builder, P(72f, 98f), R(-15f), 33f, Map.concrete, Map.metal, Map.darkMetal, Map.accent);
            AddBuilding(builder, P(22f, 142f), R(0f), new Vector3(40f, 9f, 20f), Map.concrete * 0.78f, Map.darkMetal, 6, 3, true);
            AddBuilding(builder, P(-22f, 142f), R(0f), new Vector3(26f, 7f, 16f), Map.concrete * 0.7f, Map.darkMetal, 4, 2, false);

            // Barracks and stores.
            AddBuilding(builder, P(128f, 74f), R(0f), new Vector3(31f, 7f, 15f), Map.concrete, Map.metal, 7, 2, true);
            AddBuilding(builder, P(155f, 32f), R(8f), new Vector3(24f, 6f, 13f), Map.concrete * 0.92f, Map.metal, 5, 2, true);
            AddBuilding(builder, P(122f, -24f), R(-6f), new Vector3(29f, 8f, 16f), Map.concrete * 0.86f, Map.darkMetal, 6, 2, true);

            // Fuel tank farm: the big static tanks feed the hidden silos.
            AddFuelTank(builder, P(152f, -102f), 8.5f, 13f, Map.metal, Map.hazard);
            AddFuelTank(builder, P(176f, -70f), 7f, 11f, Map.metal * 0.9f, Map.hazard);
            AddFuelTank(builder, P(112f, -140f), 9.5f, 15f, Map.metal * 0.84f, Map.hazard);
            AddPipe(builder, P(150f, -95f), P(108f, -135f), 0.5f, Map.darkMetal);
            AddPipe(builder, P(145f, -100f), P(145f, -40f), 0.45f, Map.darkMetal);

            // Perimeter utility clutter.
            AddTruck(builder, P(-35f, 64f), R(82f), Map.metal, Map.darkMetal);
            AddTruck(builder, P(-36f, 82f), R(88f), Map.metal * 0.8f, Map.darkMetal);
            AddTank(builder, P(-42f, 30f), R(20f), Map.metal, Map.darkMetal, Map.accent);
            AddTruck(builder, P(86f, -70f), R(-40f), Map.metal * 0.86f, Map.darkMetal);
            for (int i = 0; i < 8; i++)
                AddContainer(builder, P(60f + (i % 3) * 7f, -100f - (i / 3) * 8f), R(i * 11f), new Vector3(6f, 3.4f, 3f), i % 3 == 0 ? Map.hazard * 0.7f : Map.metal * 0.58f);
            for (int i = 0; i < 9; i++)
                AddBarrels(builder, P(-58f + (i % 3) * 2.4f, -30f - (i / 3) * 2.2f), R(0f), Map.metal, Map.hazard);

            // Fencing and perimeter posts.
            AddPerimeterFence(builder, P, R, 228f);
            AddFlag(builder, P(48f, 98f), R(0f), 14f, Map.accent, Map.hazard);
            AddFlag(builder, P(58f, 98f), R(0f), 14f, Map.hazard, Map.accent);
            AddAntenna(builder, P(-8f, 168f), 24f, Map.metal, Map.accent);

            // Static searchlights at two corners.
            AddSearchlightStand(builder, P(160f, 160f), Map.metal, Map.accent);
            AddSearchlightStand(builder, P(-160f, 150f), Map.metal, Map.accent);

            // Fuel silos, each in a revetment. Two are under camo netting.
            Vector2[] siloSlots =
            {
                new Vector2(108f, -42f), new Vector2(108f, 38f), new Vector2(-66f, 154f),
                new Vector2(34f, 162f), new Vector2(-158f, -38f), new Vector2(0f, -158f)
            };
            for (int i = 0; i < Map.siloCount && i < siloSlots.Length; i++)
            {
                Vector3 pos = SiloPosition(i, siloSlots);
                AddRevetment(builder, alpha, pos, i < 2 ? R(0f) : OutpostRotation(i - 2), i < 3 || Map.siloCount > 4 && i == 4);
            }
            // Outlying depots: a revetted silo (above) with a fuel tank, containers and barrels around it.
            for (int i = 0; i < Map.OutpostCount; i++)
            {
                Vector3 o = Map.Outposts[i]; Quaternion r = OutpostRotation(i);
                AddFuelTank(builder, Ground(o + r * new Vector3(24f, 0f, -14f)), 6.5f, 10f, Map.metal * 0.9f, Map.hazard);
                AddContainer(builder, Ground(o + r * new Vector3(-22f, 0f, 10f)), r, new Vector3(6f, 3.4f, 3f), Map.metal * 0.6f);
                AddContainer(builder, Ground(o + r * new Vector3(-22f, 0f, 2f)), r, new Vector3(6f, 3.4f, 3f), Map.hazard * 0.7f);
                AddBarrels(builder, Ground(o + r * new Vector3(14f, 0f, 18f)), r, Map.metal, Map.hazard);
                builder.AddBox(Ground(o) + Vector3.up * 0.1f, new Vector3(58f, 0.3f, 58f), r, Map.concrete * 0.82f);
            }

            // Base label.
            AddSign(builder, P(52f, 150f), R(0f), "REFINERY 7", Map.accent, 7f);

            // Build the destructible pieces after the static base.
        }

        void BuildTargets()
        {
            // Ridge guard towers, dug into the pass.
            Vector3 passDir = new Vector3(Mathf.Sin(Map.passAngle * Mathf.Deg2Rad), 0f, Mathf.Cos(Map.passAngle * Mathf.Deg2Rad));
            float[] offsets = { -27f, -11f, 11f, 27f, 0f };
            for (int i = 0; i < Map.ridgeTowerCount; i++)
            {
                float angle = Map.passAngle + offsets[Mathf.Min(i, offsets.Length - 1)];
                float distance = Map.enemyRadius * 0.74f + (i % 2) * 18f;
                Vector3 position = Map.enemyCenter + new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), 0f, Mathf.Cos(angle * Mathf.Deg2Rad)) * distance;
                position.y = Map.EnemyHeight(position.x, position.z);
                Quaternion rotation = Quaternion.LookRotation(passDir, Vector3.up);
                var target = BuildTower(position, rotation, true, i, 112f);
                RidgeTowers.Add(target);
            }

            // Perimeter towers inside the base.
            for (int i = 0; i < Map.perimeterTowerCount; i++)
            {
                float angle = 42f + i * (360f / Mathf.Max(1, Map.perimeterTowerCount)) + (i % 2) * 8f;
                Vector3 position = Map.enemyCenter + new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), 0f, Mathf.Cos(angle * Mathf.Deg2Rad)) * 188f;
                // A gun tower guards each outlying depot first; the rest ring the main base.
                if (i < Map.OutpostCount) position = Map.Outposts[i] + OutpostRotation(i) * new Vector3(0f, 0f, 30f);
                position.y = Map.EnemyHeight(position.x, position.z);
                Vector3 outward = (position - Map.enemyCenter); outward.y = 0f; outward.Normalize();
                Quaternion rotation = Quaternion.LookRotation(outward, Vector3.up);
                var target = BuildTower(position, rotation, false, i, 88f);
                PerimeterTowers.Add(target);
            }

            // Anti-aircraft batteries.
            Vector2[] aaSlots =
            {
                new Vector2(158f, 148f), new Vector2(-165f, 132f), new Vector2(164f, -162f),
                new Vector2(-158f, -148f), new Vector2(0f, 184f)
            };
            for (int i = 0; i < Map.aaCount && i < aaSlots.Length; i++)
            {
                Vector3 position = Map.BaseLocal(aaSlots[i].x, aaSlots[i].y);
                Vector3 outward = position - Map.enemyCenter; outward.y = 0f;
                if (outward.sqrMagnitude < 0.01f) outward = Vector3.forward;
                outward.Normalize();
                Quaternion rotation = Quaternion.LookRotation(outward, Vector3.up);
                var target = BuildAntiAir(position, rotation, i);
                AaTargets.Add(target);
            }

            // Rotating searchlight beams.
            AddSearchlight(PositionOnBase(158f, 148f, 9f), 0.35f);
            AddSearchlight(PositionOnBase(-152f, 138f, 9f), 2.4f);

            // Radar target, the bonus objective.
            bool radarAtPass = Map.ridgeTowerCount % 2 == 0;
            Vector3 radarPos = Map.BaseLocal(radarAtPass ? -42f : 42f, 172f);
            Radar = BuildRadar(radarPos, Quaternion.Euler(0f, Map.baseYaw + 25f, 0f));

            // Fuel silos.
            Vector2[] siloSlots =
            {
                new Vector2(108f, -42f), new Vector2(108f, 38f), new Vector2(-66f, 154f),
                new Vector2(34f, 162f), new Vector2(-158f, -38f), new Vector2(0f, -158f)
            };
            for (int i = 0; i < Map.siloCount && i < siloSlots.Length; i++)
            {
                Vector3 position = SiloPosition(i, siloSlots);
                Quaternion rotation = Quaternion.Euler(0f, Map.baseYaw + i * 23f, 0f);
                var target = BuildSilo(position, rotation, i);
                Silos.Add(target);
            }
        }

        /// <summary>The first two silos are in the main base; the others are at the outlying depots.</summary>
        Vector3 SiloPosition(int i, Vector2[] baseSlots) => i < 2 ? Map.BaseLocal(baseSlots[i].x, baseSlots[i].y) : Ground(Map.Outposts[i - 2]);
        Quaternion OutpostRotation(int i)
        {
            Vector3 outward = Map.Outposts[i] - Map.enemyCenter; outward.y = 0f;
            return Quaternion.LookRotation(outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward, Vector3.up);
        }
        Vector3 Ground(Vector3 p) { p.y = Map.EnemyHeight(p.x, p.z); return p; }

        Vector3 PositionOnBase(float x, float z, float y)
        {
            Vector3 p = Map.BaseLocal(x, z);
            return p + Vector3.up * y;
        }

        // ---------------------------------------------------------------- target models
        ApacheTarget BuildTower(Vector3 position, Quaternion rotation, bool ridge, int index, float health)
        {
            var builder = new ApacheMeshBuilder { SunDirection = Map.sunDirection, Ambient = Map.ambient, SunStrength = Map.sunStrength };
            const float height = 20.5f;
            Color dark = Map.darkMetal;
            Color metal = Map.metal;
            Color concrete = Map.concrete;
            builder.AddBox(Vector3.up * 0.25f, new Vector3(8.5f, 0.5f, 8.5f), Quaternion.identity, concrete * 0.72f);
            Vector3[] corners =
            {
                new Vector3(-2.7f, 0.5f, -2.7f), new Vector3(2.7f, 0.5f, -2.7f),
                new Vector3(2.7f, 0.5f, 2.7f), new Vector3(-2.7f, 0.5f, 2.7f)
            };
            Vector3[] tops =
            {
                new Vector3(-1.8f, height - 4f, -1.8f), new Vector3(1.8f, height - 4f, -1.8f),
                new Vector3(1.8f, height - 4f, 1.8f), new Vector3(-1.8f, height - 4f, 1.8f)
            };
            for (int i = 0; i < 4; i++)
            {
                builder.AddBeam(corners[i], tops[i], 0.38f, dark);
                Vector3 next = corners[(i + 1) % 4];
                Vector3 nextTop = tops[(i + 1) % 4];
                for (int level = 1; level <= 3; level++)
                {
                    float t = level / 4f;
                    Vector3 a = Vector3.Lerp(corners[i], tops[i], t);
                    Vector3 b = Vector3.Lerp(next, nextTop, t);
                    builder.AddBeam(a, b, 0.15f, metal * 0.86f);
                }
                builder.AddBeam(corners[i] + Vector3.up * 2.2f, nextTop - Vector3.up * 2f, 0.1f, metal * 0.64f);
            }
            builder.AddBox(new Vector3(0f, height - 3.5f, 0f), new Vector3(7.4f, 0.55f, 7.4f), Quaternion.identity, metal);
            builder.AddBox(new Vector3(0f, height - 1.1f, 0f), new Vector3(4.6f, 3.1f, 4.6f), Quaternion.identity, metal * 0.92f);
            builder.AddBox(new Vector3(0f, height - 1.5f, 2.31f), new Vector3(3.1f, 1.1f, 0.06f), Quaternion.identity, Map.accent * 0.8f);
            builder.AddBox(new Vector3(0f, height + 1.25f, 0f), new Vector3(5.8f, 0.4f, 5.8f), Quaternion.identity, dark);
            builder.AddBox(new Vector3(0f, height + 1.78f, 0f), new Vector3(0.28f, 0.9f, 0.28f), Quaternion.identity, Map.hazard);
            builder.AddBox(new Vector3(0f, height + 2.36f, 0f), new Vector3(0.5f, 0.22f, 0.5f), Quaternion.identity, Map.hazard);
            builder.AddBox(new Vector3(0f, height + 0.7f, 0f), Vector3.one * 0.18f, Quaternion.identity, Map.hazard);
            // Sandbags on the platform edge.
            for (int side = 0; side < 4; side++)
            for (int i = -2; i <= 2; i++)
            {
                Vector3 p = new Vector3(i * 1.35f, height - 2.8f, 3.15f);
                if (side == 1) p = new Vector3(i * 1.35f, height - 2.8f, -3.15f);
                else if (side == 2) p = new Vector3(3.15f, height - 2.8f, i * 1.35f);
                else if (side == 3) p = new Vector3(-3.15f, height - 2.8f, i * 1.35f);
                builder.AddBox(p, new Vector3(1.2f, 0.42f, 0.68f), Quaternion.Euler(0f, (side * 90f) + (i % 2) * 5f, 0f), Color.Lerp(Map.sand, Map.rock, 0.32f));
            }
            // Twin AA gun and searchlight.
            builder.AddBox(new Vector3(0f, height - 2.9f, 2.1f), new Vector3(1.3f, 0.65f, 2.3f), Quaternion.identity, dark);
            builder.AddCylinder(new Vector3(-0.42f, height - 2.7f, 2.3f), new Vector3(-0.42f, height - 2.7f, 4.8f), 0.16f, 8, metal);
            builder.AddCylinder(new Vector3(0.42f, height - 2.7f, 2.3f), new Vector3(0.42f, height - 2.7f, 4.8f), 0.16f, 8, metal);
            builder.AddCylinder(new Vector3(2.0f, height - 2.35f, 4.1f), new Vector3(2.0f, height - 2.35f, 4.6f), 0.55f, 10, dark);
            builder.AddBox(new Vector3(2.0f, height - 2.35f, 4.66f), new Vector3(0.9f, 0.9f, 0.08f), Quaternion.identity, Map.glow);
            builder.AddBox(new Vector3(0f, 2.4f, 3.0f), new Vector3(2.6f, 2.1f, 0.2f), Quaternion.identity, dark);

            var mesh = builder.Build(ridge ? "Ridge tower " + index : "Perimeter tower " + index);
            meshes.Add(mesh);
            var go = new GameObject(ridge ? "Ridge tower " + (index + 1) : "Guard tower " + (index + 1));
            go.transform.SetParent(TargetParent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.Opaque;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            var collider = go.AddComponent<BoxCollider>();
            collider.center = Vector3.up * (height * 0.52f);
            collider.size = new Vector3(8.5f, height + 4f, 8.5f);
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(go.transform, false);
            muzzle.localPosition = new Vector3(0f, height - 2.7f, 5f);
            muzzle.localRotation = Quaternion.identity;
            var target = new ApacheTarget
            {
                Kind = ridge ? ApacheTargetKind.RidgeTower : ApacheTargetKind.PerimeterTower,
                Label = (ridge ? "RIDGE " : "GUN ") + (index + 1),
                Index = index, Root = go, Collider = collider, Muzzle = muzzle,
                Health = health, MaxHealth = health, Radius = 6f, Height = height + 2f, Ridge = ridge
            };
            AllTargets.Add(target);
            return target;
        }

        ApacheTarget BuildAntiAir(Vector3 position, Quaternion rotation, int index)
        {
            var builder = new ApacheMeshBuilder { SunDirection = Map.sunDirection, Ambient = Map.ambient, SunStrength = Map.sunStrength };
            Color concrete = Map.concrete * 0.84f;
            Color dark = Map.darkMetal;
            Color metal = Map.metal;
            builder.AddDisc(Vector3.up * 0.06f, Vector3.up, 5.2f, 16, concrete);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                builder.AddBox(new Vector3(Mathf.Cos(a) * 4.1f, 0.38f, Mathf.Sin(a) * 4.1f), new Vector3(1.1f, 0.6f, 0.75f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), Color.Lerp(Map.sand, Map.rock, 0.38f));
            }
            builder.AddCylinder(Vector3.up * 0.1f, Vector3.up * 1.35f, 2.5f, 14, metal);
            builder.AddBox(new Vector3(0f, 1.7f, 0f), new Vector3(3.5f, 1.1f, 3.5f), Quaternion.identity, dark);
            builder.AddBox(new Vector3(0f, 2.25f, 0.2f), new Vector3(2.2f, 0.7f, 2.8f), Quaternion.identity, metal * 0.9f);
            builder.AddCylinder(new Vector3(-0.42f, 2.35f, 0.8f), new Vector3(-0.42f, 3.6f, 4.9f), 0.16f, 8, dark);
            builder.AddCylinder(new Vector3(0.42f, 2.35f, 0.8f), new Vector3(0.42f, 3.6f, 4.9f), 0.16f, 8, dark);
            builder.AddCylinder(new Vector3(1.35f, 3.0f, -0.5f), new Vector3(1.35f, 3.0f, -0.5f), 0.6f, 6, dark);
            builder.AddDisc(new Vector3(1.35f, 3.65f, -0.5f), new Vector3(0f, 0.8f, -0.6f), 0.9f, 10, Map.accent * 0.8f);
            builder.AddBox(new Vector3(0f, 2.8f, 2.2f), new Vector3(1.4f, 0.6f, 0.9f), Quaternion.identity, Map.hazard * 0.8f);
            var mesh = builder.Build("AA battery " + index);
            meshes.Add(mesh);
            var go = new GameObject("AA battery " + (index + 1));
            go.transform.SetParent(TargetParent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.Opaque;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            var collider = go.AddComponent<BoxCollider>();
            collider.center = Vector3.up * 2.1f;
            collider.size = new Vector3(9f, 4.4f, 9f);
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(go.transform, false);
            muzzle.localPosition = new Vector3(0f, 3.7f, 5.4f);
            var target = new ApacheTarget
            {
                Kind = ApacheTargetKind.AntiAir, Label = "AA " + (index + 1), Index = index,
                Root = go, Collider = collider, Muzzle = muzzle,
                Health = 82f, MaxHealth = 82f, Radius = 5.5f, Height = 5f
            };
            AllTargets.Add(target);
            return target;
        }

        ApacheTarget BuildSilo(Vector3 position, Quaternion rotation, int index)
        {
            var builder = new ApacheMeshBuilder { SunDirection = Map.sunDirection, Ambient = Map.ambient, SunStrength = Map.sunStrength };
            Color body = Color.Lerp(Map.metal, Map.concrete, 0.35f);
            Color dark = Map.darkMetal;
            builder.AddDisc(Vector3.up * 0.05f, Vector3.up, 6.5f, 20, Map.concrete * 0.7f);
            builder.AddCylinder(Vector3.up * 0.45f, Vector3.up * 15.3f, 4.3f, 18, body);
            builder.AddCylinder(Vector3.up * 3.8f, Vector3.up * 4.9f, 4.38f, 18, Map.hazard);
            builder.AddCylinder(Vector3.up * 11.6f, Vector3.up * 12.7f, 4.38f, 18, Map.hazard);
            builder.AddCylinder(Vector3.up * 10.0f, Vector3.up * 10.6f, 5.25f, 18, dark, false);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                Vector3 p = new Vector3(Mathf.Cos(a) * 5.25f, 10.0f, Mathf.Sin(a) * 5.25f);
                builder.AddBeam(p, p + Vector3.up * 1.1f, 0.1f, dark);
            }
            builder.AddSphere(Vector3.up * 15.25f, 4.3f, 18, 8, body * 0.94f);
            builder.AddCylinder(new Vector3(0f, 0.45f, 0f), new Vector3(0f, 15.6f, 0f), 0.3f, 8, dark, false);
            for (int i = 0; i < 3; i++)
            {
                float a = (0.4f + i * 0.95f) * Mathf.PI;
                Vector3 p = new Vector3(Mathf.Cos(a) * 4.6f, 4.2f + i * 3.2f, Mathf.Sin(a) * 4.6f);
                builder.AddBeam(p, p + new Vector3(0f, 2.6f, 0f), 0.14f, dark);
            }
            builder.AddBox(new Vector3(4.5f, 1.3f, 0f), new Vector3(0.2f, 2.6f, 1.4f), Quaternion.identity, dark);
            builder.AddBox(new Vector3(4.5f, 14.2f, 0f), new Vector3(0.2f, 2.2f, 1.1f), Quaternion.identity, dark);
            builder.AddCylinder(new Vector3(3.0f, 15.6f, 2.0f), new Vector3(3.0f, 17.4f, 2.0f), 0.3f, 8, Map.hazard);
            builder.AddBox(new Vector3(0f, 18.0f, 0f), new Vector3(0.5f, 0.5f, 0.5f), Quaternion.identity, Map.hazard);
            builder.AddBox(new Vector3(-3.7f, 2.1f, 3.9f), new Vector3(2.6f, 1.2f, 0.15f), Quaternion.identity, Map.hazard * 0.85f);
            builder.AddBox(new Vector3(-3.7f, 2.8f, 3.9f), new Vector3(2.6f, 0.3f, 0.15f), Quaternion.identity, Color.black);
            var mesh = builder.Build("Fuel silo " + index);
            meshes.Add(mesh);
            var go = new GameObject("Fuel silo " + (index + 1));
            go.transform.SetParent(TargetParent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.Opaque;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            var collider = go.AddComponent<BoxCollider>();
            collider.center = Vector3.up * 9.2f;
            collider.size = new Vector3(10.5f, 19f, 10.5f);
            var target = new ApacheTarget
            {
                Kind = ApacheTargetKind.Silo, Label = "FUEL " + (index + 1), Index = index,
                Root = go, Collider = collider, Muzzle = null,
                Health = 210f, MaxHealth = 210f, Radius = 6.5f, Height = 19f
            };
            AllTargets.Add(target);
            return target;
        }

        ApacheTarget BuildRadar(Vector3 position, Quaternion rotation)
        {
            var builder = new ApacheMeshBuilder { SunDirection = Map.sunDirection, Ambient = Map.ambient, SunStrength = Map.sunStrength };
            Color dark = Map.darkMetal;
            Color metal = Map.metal;
            builder.AddBox(Vector3.up * 0.25f, new Vector3(10f, 0.5f, 10f), Quaternion.identity, Map.concrete * 0.8f);
            builder.AddBeam(new Vector3(-3f, 0.2f, -3f), new Vector3(-1f, 15f, -1f), 0.35f, metal);
            builder.AddBeam(new Vector3(3f, 0.2f, -3f), new Vector3(1f, 15f, -1f), 0.35f, metal);
            builder.AddBeam(new Vector3(-3f, 0.2f, 3f), new Vector3(-1f, 15f, 1f), 0.35f, metal);
            builder.AddBeam(new Vector3(3f, 0.2f, 3f), new Vector3(1f, 15f, 1f), 0.35f, metal);
            builder.AddBox(new Vector3(0f, 15.3f, 0f), new Vector3(4f, 0.6f, 4f), Quaternion.identity, dark);
            builder.AddCylinder(new Vector3(0f, 15.6f, 0f), new Vector3(0f, 19.6f, 0f), 0.35f, 8, metal);
            builder.AddDisc(new Vector3(0f, 20.8f, 0f), new Vector3(0f, 0.5f, 0.86f), 4.6f, 18, Color.Lerp(metal, Color.white, 0.2f));
            builder.AddCylinder(new Vector3(0f, 20.1f, 1.8f), new Vector3(0f, 20.9f, 3.2f), 0.18f, 6, dark);
            builder.AddBox(new Vector3(0f, 21.0f, 0.2f), new Vector3(0.5f, 0.5f, 0.5f), Quaternion.identity, Map.hazard);
            builder.AddBox(new Vector3(0f, 1.0f, 5.4f), new Vector3(5f, 2f, 2f), Quaternion.identity, dark);
            builder.AddBox(new Vector3(0f, 1.6f, 6.42f), new Vector3(3.8f, 0.2f, 0.06f), Quaternion.identity, Map.accent);
            var mesh = builder.Build("Radar");
            meshes.Add(mesh);
            var go = new GameObject("Enemy radar");
            go.transform.SetParent(TargetParent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.Opaque;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            var collider = go.AddComponent<BoxCollider>();
            collider.center = Vector3.up * 11f;
            collider.size = new Vector3(11f, 22f, 11f);
            var target = new ApacheTarget
            {
                Kind = ApacheTargetKind.Radar, Label = "RADAR", Index = 0,
                Root = go, Collider = collider, Muzzle = null,
                Health = 135f, MaxHealth = 135f, Radius = 6f, Height = 22f
            };
            AllTargets.Add(target);
            return target;
        }

        // ---------------------------------------------------------------- static base pieces
        void AddRunway(ApacheMeshBuilder builder, Vector3 centre, Quaternion rotation, float width, float length, bool threshold)
        {
            builder.AddBox(centre + Vector3.up * 0.2f, new Vector3(width, 0.4f, length), rotation, Map.concrete * 0.8f);
            builder.AddBox(centre + Vector3.up * 0.43f, new Vector3(3f, 0.04f, length * 0.92f), rotation, Map.concrete * 0.62f);
            for (int i = -5; i <= 5; i++)
                builder.AddBox(centre + rotation * new Vector3(0f, 0f, i * length / 12f) + Vector3.up * 0.46f, new Vector3(1.1f, 0.03f, length / 22f), rotation, Map.accent * 0.85f);
            float half = length * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            for (int i = -9; i <= 9; i++)
            {
                Vector3 p = centre + rotation * new Vector3(side * width * 0.57f, 0f, i * length / 20f);
                builder.AddBox(p + Vector3.up * 0.55f, new Vector3(0.3f, 0.25f, 0.3f), rotation, side < 0 ? Map.accent : Map.glow);
            }
            if (!threshold) return;
            for (int side = -1; side <= 1; side += 2)
            for (int i = -4; i <= 4; i++)
            {
                Vector3 p = centre + rotation * new Vector3(i * width / 11f, 0f, side * (half - 8f));
                builder.AddBox(p + Vector3.up * 0.47f, new Vector3(width / 15f, 0.04f, 2.2f), rotation, Color.white * 0.9f);
            }
        }

        void AddHangar(ApacheMeshBuilder builder, Vector3 centre, Quaternion rotation, float width, float depth, float wallHeight, Color wall, Color roof)
        {
            Vector3 Local(float x, float y, float z) => centre + rotation * new Vector3(x, y, z);
            builder.AddBox(Local(0f, 0.2f, 0f), new Vector3(width, 0.4f, depth), rotation, Map.concrete * 0.75f);
            builder.AddBox(Local(-width * 0.5f, wallHeight * 0.5f, 0f), new Vector3(0.8f, wallHeight, depth), rotation, wall);
            builder.AddBox(Local(width * 0.5f, wallHeight * 0.5f, 0f), new Vector3(0.8f, wallHeight, depth), rotation, wall);
            builder.AddBox(Local(0f, wallHeight * 0.5f, -depth * 0.5f), new Vector3(width, wallHeight, 0.8f), rotation, wall * 0.9f);
            // Interior darkness and a lit door frame.
            builder.AddBox(Local(0f, wallHeight * 0.5f, depth * 0.42f), new Vector3(width * 0.7f, wallHeight * 0.8f, 0.1f), rotation, Color.black * 0.8f);
            builder.AddBox(Local(0f, wallHeight + 0.6f, depth * 0.5f + 0.42f), new Vector3(width * 0.9f, 0.35f, 0.25f), rotation, Map.hazard * 0.85f);
            builder.AddBox(Local(0f, wallHeight + 0.2f, depth * 0.5f + 0.42f), new Vector3(width * 0.82f, 0.25f, 0.25f), rotation, Map.accent * 0.75f);
            // Arched roof, extruded along local Z.
            const int segments = 10;
            float radius = width * 0.52f;
            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI * i / segments;
                float a1 = Mathf.PI * (i + 1) / segments;
                Vector3 p0 = Local(Mathf.Cos(a0) * radius, wallHeight + Mathf.Sin(a0) * radius, -depth * 0.5f);
                Vector3 p1 = Local(Mathf.Cos(a1) * radius, wallHeight + Mathf.Sin(a1) * radius, -depth * 0.5f);
                Vector3 p2 = Local(Mathf.Cos(a1) * radius, wallHeight + Mathf.Sin(a1) * radius, depth * 0.5f);
                Vector3 p3 = Local(Mathf.Cos(a0) * radius, wallHeight + Mathf.Sin(a0) * radius, depth * 0.5f);
                builder.AddQuad(p0, p1, p2, p3, roof);
            }
            for (int i = 0; i < 4; i++)
                builder.AddBox(Local(-width * 0.35f + i * width * 0.23f, wallHeight + 0.3f, depth * 0.51f), new Vector3(0.3f, 0.5f, 0.3f), rotation, Map.glow);
        }

        void AddBuilding(ApacheMeshBuilder builder, Vector3 position, Quaternion rotation, Vector3 size, Color wall, Color roof, int windowsX, int rows, bool door)
        {
            Vector3 centre = position + Vector3.up * (size.y * 0.5f + 0.2f);
            builder.AddBox(centre, size, rotation, wall);
            builder.AddBox(position + Vector3.up * (size.y + 0.35f), new Vector3(size.x * 1.05f, 0.45f, size.z * 1.05f), rotation, roof);
            for (int row = 0; row < rows; row++)
            for (int i = 0; i < windowsX; i++)
            {
                float x = Mathf.Lerp(-size.x * 0.38f, size.x * 0.38f, windowsX == 1 ? 0.5f : i / (float)(windowsX - 1));
                float y = 1.1f + row * (size.y / Mathf.Max(1.4f, rows + 1.2f));
                builder.AddBox(position + rotation * new Vector3(x, y, size.z * 0.5f + 0.03f), new Vector3(1.1f, 0.55f, 0.08f), rotation, Map.glow * 0.72f);
                builder.AddBox(position + rotation * new Vector3(x, y, -size.z * 0.5f - 0.03f), new Vector3(1.1f, 0.55f, 0.08f), rotation, Map.glow * 0.5f);
            }
            if (door)
                builder.AddBox(position + rotation * new Vector3(size.x * 0.18f, 1.0f, size.z * 0.5f + 0.06f), new Vector3(1.8f, 2.0f, 0.1f), rotation, Map.darkMetal);
        }

        void AddControlTower(ApacheMeshBuilder builder, Vector3 position, Quaternion rotation, float height, Color wall, Color metal, Color dark, Color accent)
        {
            builder.AddBox(position + Vector3.up * (height * 0.5f), new Vector3(9f, height, 9f), rotation, wall * 0.92f);
            builder.AddBox(position + Vector3.up * (height + 0.8f), new Vector3(13f, 1.6f, 13f), rotation, metal);
            for (int side = 0; side < 4; side++)
            {
                float angle = side * 90f;
                Vector3 offset = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 6.55f);
                builder.AddBox(position + rotation * (offset + Vector3.up * (height + 1.9f)), new Vector3(10.2f, 2.1f, 0.08f), rotation * Quaternion.Euler(0f, angle, 0f), accent * 0.55f);
            }
            builder.AddBox(position + Vector3.up * (height + 3.5f), new Vector3(11f, 0.8f, 11f), rotation, dark);
            builder.AddBox(position + Vector3.up * (height + 6.0f), new Vector3(0.35f, 5f, 0.35f), rotation, metal);
            builder.AddBox(position + Vector3.up * (height + 8.7f), new Vector3(1f, 0.15f, 1f), rotation, accent);
            builder.AddCylinder(position + rotation * new Vector3(4.8f, height + 2.2f, 4.8f), position + rotation * new Vector3(4.8f, height + 3.6f, 4.8f), 0.65f, 8, dark);
        }

        void AddFuelTank(ApacheMeshBuilder builder, Vector3 position, float radius, float height, Color body, Color hazard)
        {
            builder.AddCylinder(position + Vector3.up * 0.2f, position + Vector3.up * height, radius, 18, body);
            builder.AddSphere(position + Vector3.up * height, radius, 18, 6, body * 0.9f);
            builder.AddCylinder(position + Vector3.up * (height * 0.72f), position + Vector3.up * (height * 0.72f + 0.8f), radius + 0.04f, 18, hazard);
            builder.AddCylinder(position + Vector3.up * (height * 0.18f), position + Vector3.up * (height * 0.18f + 0.8f), radius + 0.04f, 18, hazard);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f;
                Vector3 p = position + new Vector3(Mathf.Cos(a) * (radius + 0.3f), 0.2f, Mathf.Sin(a) * (radius + 0.3f));
                builder.AddCylinder(p, p + Vector3.up * 0.8f, 0.12f, 6, body * 0.7f);
            }
            builder.AddBox(position + Vector3.up * (height + 1.2f), new Vector3(0.6f, 0.4f, 0.6f), Quaternion.identity, hazard);
        }

        void AddPipe(ApacheMeshBuilder builder, Vector3 a, Vector3 b, float thickness, Color colour)
        {
            builder.AddBeam(a, b, thickness, colour);
            Vector3 mid = (a + b) * 0.5f;
            builder.AddCylinder(a, a + Vector3.up * 1.2f, thickness * 1.4f, 6, colour);
            builder.AddCylinder(mid, mid + Vector3.up * 1.1f, thickness * 1.4f, 6, colour);
        }

        void AddTruck(ApacheMeshBuilder builder, Vector3 position, Quaternion rotation, Color body, Color dark)
        {
            builder.AddBox(position + Vector3.up * 1.15f, new Vector3(2.5f, 1.2f, 6.2f), rotation, body);
            builder.AddBox(position + rotation * new Vector3(0f, 1.55f, 2.6f), new Vector3(2.4f, 1.8f, 1.6f), rotation, body * 0.82f);
            builder.AddBox(position + rotation * new Vector3(0f, 2.5f, 2.95f), new Vector3(2.0f, 0.45f, 0.1f), rotation, Map.glow * 0.7f);
            for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
                builder.AddCylinder(position + rotation * new Vector3(1.25f * i, 0.45f, 2.2f * j), position + rotation * new Vector3(1.25f * i, 0.45f, 2.2f * j) + rotation * Vector3.right * 0.2f, 0.45f, 8, dark);
        }

        void AddTank(ApacheMeshBuilder builder, Vector3 position, Quaternion rotation, Color body, Color dark, Color accent)
        {
            builder.AddBox(position + Vector3.up * 0.9f, new Vector3(3.2f, 1.2f, 5.4f), rotation, body);
            builder.AddBox(position + Vector3.up * 1.65f, new Vector3(2.2f, 0.7f, 3.0f), rotation, body * 0.82f);
            builder.AddCylinder(position + rotation * new Vector3(0f, 1.8f, 1.4f), position + rotation * new Vector3(0f, 1.8f, 4.6f), 0.16f, 8, dark);
            builder.AddBox(position + rotation * new Vector3(0f, 1.4f, -2.4f), new Vector3(2.5f, 0.5f, 0.12f), rotation, accent);
            for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
                builder.AddCylinder(position + rotation * new Vector3(1.6f * i, 0.4f, 1.8f * j), position + rotation * new Vector3(1.6f * i, 0.4f, 1.8f * j) + rotation * Vector3.right * 0.2f, 0.4f, 8, dark);
        }

        void AddContainer(ApacheMeshBuilder builder, Vector3 position, Quaternion rotation, Vector3 size, Color colour)
        {
            builder.AddBox(position + Vector3.up * (size.y * 0.5f + 0.1f), size, rotation, colour);
            for (int i = -1; i <= 1; i += 2)
                builder.AddBox(position + rotation * new Vector3(size.x * 0.5f + 0.02f * i, size.y * 0.5f + 0.1f, 0f), new Vector3(0.05f, size.y * 0.8f, size.z * 0.84f), rotation, colour * 0.72f);
        }

        void AddBarrels(ApacheMeshBuilder builder, Vector3 position, Quaternion rotation, Color body, Color hazard)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = position + rotation * new Vector3(i * 1.1f, 0f, 0f);
                builder.AddCylinder(p, p + Vector3.up * 1.4f, 0.46f, 10, body);
                builder.AddCylinder(p + Vector3.up * 0.55f, p + Vector3.up * 0.7f, 0.47f, 10, hazard);
            }
        }

        void AddSandbags(ApacheMeshBuilder builder, Vector3 position, Quaternion rotation, float length)
        {
            int count = Mathf.Max(2, Mathf.RoundToInt(length / 1.05f));
            for (int row = 0; row < 2; row++)
            for (int i = 0; i < count; i++)
            {
                Vector3 p = position + rotation * new Vector3((i - (count - 1) * 0.5f) * 1.05f, 0.23f + row * 0.38f, 0f);
                builder.AddBox(p, new Vector3(1.0f, 0.36f, 0.65f), rotation * Quaternion.Euler(0f, (i + row) % 2 == 0 ? -3f : 3f, 0f), Color.Lerp(Map.sand, Map.rock, 0.3f));
            }
        }

        void AddRevetment(ApacheMeshBuilder builder, ApacheMeshBuilder alpha, Vector3 position, Quaternion rotation, bool camo)
        {
            Color wall = Color.Lerp(Map.concrete, Map.sand, 0.25f);
            // Three blast walls around the silo, open toward the runway.
            builder.AddBox(position + rotation * new Vector3(0f, 3f, -8.2f), new Vector3(17f, 6f, 1.4f), rotation, wall);
            builder.AddBox(position + rotation * new Vector3(-8.2f, 3f, 0f), new Vector3(1.4f, 6f, 17f), rotation, wall);
            builder.AddBox(position + rotation * new Vector3(8.2f, 3f, 0f), new Vector3(1.4f, 6f, 17f), rotation, wall);
            builder.AddBox(position + rotation * new Vector3(0f, 6.2f, -8.2f), new Vector3(17f, 0.3f, 1.5f), rotation, Map.hazard * 0.8f);
            builder.AddBox(position + rotation * new Vector3(-8.2f, 6.2f, 0f), new Vector3(1.5f, 0.3f, 17f), rotation, Map.hazard * 0.8f);
            builder.AddBox(position + rotation * new Vector3(8.2f, 6.2f, 0f), new Vector3(1.5f, 0.3f, 17f), rotation, Map.hazard * 0.8f);
            AddSandbags(builder, position + rotation * new Vector3(0f, 0f, -10.1f), rotation, 16f);
            AddSandbags(builder, position + rotation * new Vector3(-10.1f, 0f, 4f), rotation * Quaternion.Euler(0f, 90f, 0f), 8f);
            if (!camo) return;
            // Camouflage net on four poles, semi-transparent so the silo can still be spotted from above.
            Color net = new Color(Map.foliage.r * 0.64f, Map.foliage.g * 0.7f, Map.foliage.b * 0.52f, 0.42f);
            Vector3 a = position + rotation * new Vector3(-10f, 10.2f, -10f);
            Vector3 b = position + rotation * new Vector3(10f, 10.2f, -10f);
            Vector3 c = position + rotation * new Vector3(10f, 10.2f, 10f);
            Vector3 d = position + rotation * new Vector3(-10f, 10.2f, 10f);
            alpha.AddQuad(a, b, c, d, net, false);
            for (int i = 0; i < 4; i++)
            {
                Vector3 pole = position + rotation * new Vector3(i < 2 ? -10f : 10f, 0f, i % 2 == 0 ? -10f : 10f);
                builder.AddBeam(pole, pole + Vector3.up * 10.5f, 0.20f, Map.metal * 0.7f);
            }
        }

        void AddPerimeterFence(ApacheMeshBuilder builder, Func<float, float, Vector3> P, Func<float, Quaternion> R, float radius)
        {
            const int sections = 36;
            for (int i = 0; i < sections; i++)
            {
                float a0 = i * Mathf.PI * 2f / sections;
                float a1 = (i + 1) * Mathf.PI * 2f / sections;
                Vector3 p0 = new Vector3(Mathf.Sin(a0) * radius, 0f, Mathf.Cos(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Sin(a1) * radius, 0f, Mathf.Cos(a1) * radius);
                Vector3 w0 = Map.BaseLocal(p0.x, p0.z);
                Vector3 w1 = Map.BaseLocal(p1.x, p1.z);
                builder.AddBeam(w0 + Vector3.up * 0.2f, w1 + Vector3.up * 0.2f, 0.12f, Map.metal * 0.58f);
                builder.AddBeam(w0 + Vector3.up * 1.7f, w1 + Vector3.up * 1.7f, 0.08f, Map.metal * 0.54f);
                if (i % 2 == 0)
                    builder.AddBeam(w0 + Vector3.up * 0.1f, w0 + Vector3.up * 2.1f, 0.15f, Map.darkMetal);
                builder.AddBeam(w0 + Vector3.up * 0.9f, w1 + Vector3.up * 0.9f, 0.04f, Map.hazard * 0.4f);
            }
        }

        void AddFlag(ApacheMeshBuilder builder, Vector3 position, Quaternion rotation, float height, Color pole, Color flag)
        {
            builder.AddCylinder(position, position + Vector3.up * height, 0.12f, 6, pole);
            Vector3 top = position + Vector3.up * (height - 0.4f);
            Vector3 tip = top + rotation * new Vector3(0f, -1.8f, 3.4f);
            builder.AddTriangle(top, tip, top + rotation * new Vector3(0f, -2.2f, 0f), flag);
            builder.AddTriangle(top, top + rotation * new Vector3(0f, -2.2f, 0f), tip, flag);
        }

        void AddAntenna(ApacheMeshBuilder builder, Vector3 position, float height, Color metal, Color glow)
        {
            builder.AddBeam(position, position + Vector3.up * height, 0.2f, metal);
            for (int i = 1; i <= 4; i++)
            {
                Vector3 p = position + Vector3.up * (height * i / 5f);
                builder.AddBeam(p, p + new Vector3(1.8f, 1.1f, 0f), 0.07f, metal * 0.8f);
                builder.AddBeam(p, p + new Vector3(-1.8f, 1.1f, 0f), 0.07f, metal * 0.8f);
            }
            builder.AddBox(position + Vector3.up * (height + 0.18f), new Vector3(0.4f, 0.4f, 0.4f), Quaternion.identity, glow);
        }

        void AddSearchlightStand(ApacheMeshBuilder builder, Vector3 position, Color metal, Color accent)
        {
            builder.AddCylinder(position, position + Vector3.up * 7.5f, 0.25f, 8, metal);
            builder.AddBox(position + Vector3.up * 7.8f, new Vector3(2.0f, 1.2f, 1.6f), Quaternion.identity, metal * 0.8f);
            builder.AddBox(position + Vector3.up * 7.8f + Vector3.forward * 0.85f, new Vector3(1.6f, 0.9f, 0.12f), Quaternion.identity, accent);
        }

        void AddHelipad(ApacheMeshBuilder builder, Vector3 position, Quaternion rotation)
        {
            builder.AddDisc(position + Vector3.up * 0.18f, Vector3.up, 14f, 28, Map.concrete * 0.8f);
            builder.AddBox(position + rotation * new Vector3(-3.8f, 0.37f, 0f), new Vector3(1.2f, 0.05f, 8f), rotation, Color.white);
            builder.AddBox(position + rotation * new Vector3(3.8f, 0.37f, 0f), new Vector3(1.2f, 0.05f, 8f), rotation, Color.white);
            builder.AddBox(position + Vector3.up * 0.37f, new Vector3(8.8f, 0.05f, 1.4f), rotation, Color.white);
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2f / 10f;
                Vector3 p = position + new Vector3(Mathf.Cos(a) * 14.5f, 0.34f, Mathf.Sin(a) * 14.5f);
                builder.AddBox(p, new Vector3(0.55f, 0.12f, 0.55f), rotation, Map.glow);
            }
        }

        void AddParkedApache(ApacheMeshBuilder builder, Vector3 position, Quaternion rotation)
        {
            builder.AddBox(position + Vector3.up * 1.3f, new Vector3(2.4f, 1.7f, 7.2f), rotation, Map.darkMetal);
            builder.AddBox(position + rotation * new Vector3(0f, 1.7f, 3.4f), new Vector3(1.8f, 1.1f, 2.4f), rotation, Map.metal * 0.72f);
            builder.AddBox(position + rotation * new Vector3(0f, 1.55f, 4.8f), new Vector3(1.2f, 0.7f, 0.8f), rotation, Map.hazard);
            builder.AddBox(position + rotation * new Vector3(0f, 3.2f, 0f), new Vector3(0.25f, 3.0f, 0.25f), rotation, Map.metal);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                builder.AddBox(position + rotation * new Vector3(Mathf.Cos(a) * 5.4f, 3.25f, Mathf.Sin(a) * 5.4f), new Vector3(0.25f, 0.1f, 10f), rotation * Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), Map.darkMetal);
            }
            builder.AddBox(position + rotation * new Vector3(-2.0f, 1.1f, 0f), new Vector3(0.25f, 0.4f, 3.5f), rotation, Map.metal);
            builder.AddBox(position + rotation * new Vector3(2.0f, 1.1f, 0f), new Vector3(0.25f, 0.4f, 3.5f), rotation, Map.metal);
        }

        void AddSign(ApacheMeshBuilder builder, Vector3 position, Quaternion rotation, string text, Color colour, float height)
        {
            Vector3 p = position + Vector3.up * height;
            builder.AddBox(p, new Vector3(8f, 2f, 0.35f), rotation, Map.darkMetal);
            builder.AddCylinder(position, position + Vector3.up * height, 0.25f, 6, Map.metal);
            CreateWorldText(text, p + rotation * new Vector3(0f, 0f, -0.22f), rotation, 0.16f, colour);
        }

        void CreateWorldText(string text, Vector3 position, Quaternion rotation, float size, Color colour)
        {
            var go = new GameObject("Label " + text);
            go.transform.SetParent(Root.transform, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = ApacheUI.Font;
            mesh.fontSize = 64;
            mesh.characterSize = size;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = colour;
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = ApacheUI.TextMaterial != null ? ApacheUI.TextMaterial : ApacheUI.Font.material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        void AddSearchlight(Vector3 position, float phase)
        {
            var pivot = new GameObject("Searchlight").transform;
            pivot.SetParent(Root.transform, false);
            pivot.position = position;
            pivot.localRotation = Quaternion.Euler(-10f, phase, 0f);
            var beam = new GameObject("Beam");
            beam.transform.SetParent(pivot, false);
            var builder = new ApacheMeshBuilder { Ambient = 1f, SunStrength = 1f };
            builder.AddTaperedCylinder(Vector3.zero, Vector3.forward * 220f, 0.8f, 24f, 18, new Color(Map.accent.r, Map.accent.g, Map.accent.b, 0.055f));
            var mesh = builder.Build("Searchlight beam");
            meshes.Add(mesh);
            beam.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = beam.AddComponent<MeshRenderer>();
            var material = new Material(materials.Additive) { name = "Searchlight beam material" };
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", materials.White);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            ownedMaterials.Add(material);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Searchlights.Add(new ApacheSearchlight { Pivot = pivot, Phase = phase, Speed = 11f });
        }

        // ---------------------------------------------------------------- friendly base
        void AddFriendlyBase(ApacheMeshBuilder builder, ApacheMeshBuilder alpha)
        {
            Vector3 P(float x, float z)
            {
                Vector3 p = Map.friendlyCenter + new Vector3(x, 0f, z);
                p.y = Map.FriendlyHeight(p.x, p.z);
                return p;
            }
            Quaternion R(float yaw) => Quaternion.Euler(0f, yaw, 0f);

            AddHelipad(builder, FriendlyPad, R(0f));
            AddRunway(builder, P(0f, 118f), R(90f), 19f, 190f, false);
            builder.AddBox(P(-58f, 20f) + Vector3.up * 0.12f, new Vector3(42f, 0.35f, 36f), R(0f), Map.concrete * 0.9f);
            AddHangar(builder, P(-82f, -14f), R(90f), 30f, 38f, 7.5f, Map.concrete, Map.metal);
            AddHangar(builder, P(-82f, 54f), R(90f), 30f, 38f, 7.5f, Map.concrete, Map.metal);
            AddControlTower(builder, P(86f, 62f), R(12f), 23f, Map.concrete, Map.metal, Map.darkMetal, Map.accent);
            AddBuilding(builder, P(92f, -62f), R(0f), new Vector3(24f, 6f, 13f), Map.concrete, Map.metal, 5, 1, true);
            AddBuilding(builder, P(56f, -78f), R(8f), new Vector3(18f, 5f, 11f), Map.concrete * 0.9f, Map.darkMetal, 3, 1, false);
            AddFuelTank(builder, P(118f, -20f), 6f, 9f, Map.metal, Map.hazard);
            AddFuelTank(builder, P(132f, 6f), 5f, 8f, Map.metal * 0.9f, Map.hazard);
            AddTruck(builder, P(-36f, -44f), R(76f), Map.metal, Map.darkMetal);
            AddTruck(builder, P(-34f, -30f), R(86f), Map.metal * 0.85f, Map.darkMetal);
            AddParkedApache(builder, P(-18f, -44f), R(180f));
            AddParkedApache(builder, P(20f, -44f), R(180f));
            for (int i = 0; i < 6; i++)
                AddBarrels(builder, P(110f + (i % 3) * 2.4f, -54f - (i / 3) * 2.2f), R(0f), Map.metal, Map.hazard);
            AddFlag(builder, P(-34f, 80f), R(0f), 13f, Map.metal, Map.accent);
            AddFlag(builder, P(36f, 80f), R(0f), 13f, Map.metal, Map.hazard);
            AddSign(builder, P(-6f, -96f), R(0f), "FOB TALON", Map.accent, 6f);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f;
                Vector3 p = FriendlyPad + new Vector3(Mathf.Cos(a) * 19f, 0.35f, Mathf.Sin(a) * 19f);
                builder.AddBox(p, new Vector3(0.35f, 0.18f, 0.35f), Quaternion.identity, Map.glow * 0.8f);
            }
        }

        // ---------------------------------------------------------------- scenery
        void AddDistantIslands(ApacheMeshBuilder builder)
        {
            Vector3[] centers =
            {
                new Vector3(-2800f, 0f, -900f), new Vector3(3200f, 0f, -1600f),
                new Vector3(2500f, 0f, 2600f), new Vector3(-3400f, 0f, 2200f)
            };
            for (int i = 0; i < centers.Length; i++)
            {
                float radius = 380f + i * 80f;
                float height = 140f + (i % 3) * 65f;
                Color colour = Color.Lerp(Map.rock, Map.foliage, 0.22f + i * 0.08f);
                builder.AddCone(centers[i] + Vector3.down * 12f, centers[i] + Vector3.up * height, radius, 9, colour);
                builder.AddCone(centers[i] + new Vector3(radius * 0.42f, -12f, radius * 0.2f), centers[i] + new Vector3(radius * 0.42f, height * 0.62f, radius * 0.2f), radius * 0.55f, 7, colour * 0.9f);
                builder.AddCone(centers[i] + new Vector3(-radius * 0.38f, -12f, -radius * 0.3f), centers[i] + new Vector3(-radius * 0.38f, height * 0.52f, -radius * 0.3f), radius * 0.48f, 7, colour * 0.8f);
            }
        }

        void AddClouds(ApacheMeshBuilder builder)
        {
            Color cloud = Color.Lerp(Map.skyHorizon, Color.white, 0.48f);
            Color cloudShade = Color.Lerp(cloud, Map.skyZenith, 0.25f);
            for (int cluster = 0; cluster < 9; cluster++)
            {
                float angle = RandomRange(0f, Mathf.PI * 2f);
                float distance = RandomRange(700f, 1800f);
                Vector3 centre = new Vector3(Mathf.Sin(angle) * distance, RandomRange(330f, 560f), Mathf.Cos(angle) * distance);
                int blobs = 3 + random.Next(0, 3);
                for (int i = 0; i < blobs; i++)
                {
                    Vector3 offset = new Vector3(RandomRange(-55f, 55f), RandomRange(-12f, 12f), RandomRange(-42f, 42f));
                    builder.AddSphere(centre + offset, RandomRange(24f, 52f), 7, 4, i % 2 == 0 ? cloud : cloudShade);
                }
            }
        }

        void AddVegetation(ApacheMeshBuilder builder)
        {
            _activeBuilder = builder;
            AddVegetationOn(Map.enemyCenter, Map.enemyRadius, 300, false);
            AddVegetationOn(Map.friendlyCenter, Map.friendlyRadius, 70, true);
            _activeBuilder = null;
        }

        void AddVegetationOn(Vector3 center, float radius, int count, bool friendly)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = RandomRange(0f, Mathf.PI * 2f);
                float distance = Mathf.Sqrt(RandomRange(0.05f, 1f)) * radius * 0.96f;
                Vector3 p = center + new Vector3(Mathf.Sin(angle) * distance, 0f, Mathf.Cos(angle) * distance);
                float height = friendly ? Map.FriendlyHeight(p.x, p.z) : Map.EnemyHeight(p.x, p.z);
                if (height < 2.2f) continue;
                if (!friendly && distance < Map.baseRadius * 1.12f) continue;
                if (!friendly && Map.NearOutpost(p, 72f)) continue;
                if (friendly && Vector3.Distance(p, FriendlyPad) < 28f) continue;
                p.y = height;
                if (Map.arctic && random.NextDouble() < 0.55)
                    AddRock(p, RandomRange(0.7f, 2.3f));
                else if (Map.desert)
                {
                    if (random.NextDouble() < 0.35) AddShrub(p, RandomRange(0.6f, 1.6f));
                    else AddRock(p, RandomRange(0.5f, 2.1f));
                }
                else if (Map.jungle || random.NextDouble() < 0.68)
                    AddTree(p, Map.jungle ? RandomRange(5f, 11f) : RandomRange(4f, 8.5f), Map.jungle);
                else
                    AddRock(p, RandomRange(0.6f, 2.2f));
            }
        }

        void AddTree(Vector3 position, float height, bool broad)
        {
            Color trunk = Color.Lerp(Map.darkMetal, Map.rock, 0.45f);
            Color leaf = Map.foliage * (0.82f + (float)random.NextDouble() * 0.35f);
            float radius = height * 0.07f;
            builderTrunk(position, height * 0.58f, radius, trunk);
            if (broad)
            {
                builderFoliage(position + Vector3.up * (height * 0.72f), height * 0.26f, 7, 4, leaf);
                builderFoliage(position + Vector3.up * (height * 0.56f) + new Vector3(height * 0.12f, 0f, 0f), height * 0.18f, 6, 4, leaf * 0.9f);
                builderFoliage(position + Vector3.up * (height * 0.6f) + new Vector3(-height * 0.1f, 0f, height * 0.08f), height * 0.16f, 6, 4, leaf * 0.85f);
            }
            else
            {
                AddCone(position + Vector3.up * (height * 0.4f), position + Vector3.up * height, height * 0.28f, 7, leaf, false);
                AddCone(position + Vector3.up * (height * 0.58f), position + Vector3.up * (height * 1.05f), height * 0.2f, 7, leaf * 0.88f, false);
            }
        }

        void AddCone(Vector3 baseCentre, Vector3 tip, float radius, int sides, Color colour, bool cap)
        {
            _activeBuilder.AddCone(baseCentre, tip, radius, sides, colour, cap);
        }

        ApacheMeshBuilder _activeBuilder;
        void builderTrunk(Vector3 position, float height, float radius, Color colour) => _activeBuilder.AddCylinder(position, position + Vector3.up * height, radius, 6, colour);
        void builderFoliage(Vector3 position, float radius, int segments, int rings, Color colour) => _activeBuilder.AddSphere(position, radius, segments, rings, colour);

        void AddRock(Vector3 position, float size)
        {
            Color colour = Color.Lerp(Map.rock, Map.darkMetal, 0.18f);
            _activeBuilder.AddSphere(position + Vector3.up * size * 0.35f, size, 6, 3, colour);
        }

        void AddShrub(Vector3 position, float size)
        {
            Color colour = Color.Lerp(Map.foliage, Map.rock, 0.4f);
            _activeBuilder.AddCone(position, position + Vector3.up * size, size * 0.45f, 5, colour, false);
        }

        public GameObject SpawnWreck(ApacheTarget target)
        {
            if (target == null || Root == null) return null;
            var builder = new ApacheMeshBuilder { SunDirection = Map.sunDirection, Ambient = 0.7f, SunStrength = 0.4f };
            Color charred = new Color(0.08f, 0.07f, 0.065f, 1f);
            Color ash = new Color(0.2f, 0.18f, 0.16f, 1f);
            if (target.Kind == ApacheTargetKind.Silo)
            {
                builder.AddCylinder(target.Position + Vector3.up * 0.1f, target.Position + Vector3.up * 0.5f, 7f, 14, charred);
                builder.AddDisc(target.Position + Vector3.up * 0.52f, Vector3.up, 6.5f, 16, ash);
                for (int i = 0; i < 9; i++)
                {
                    Vector3 p = target.Position + new Vector3(RandomRange(-8f, 8f), RandomRange(0.2f, 1.6f), RandomRange(-8f, 8f));
                    builder.AddBox(p, new Vector3(RandomRange(0.4f, 2.4f), RandomRange(0.2f, 0.8f), RandomRange(0.4f, 2.4f)), Quaternion.Euler(0f, RandomRange(0f, 360f), RandomRange(-20f, 20f)), charred);
                }
            }
            else
            {
                builder.AddDisc(target.Position + Vector3.up * 0.15f, Vector3.up, target.Radius * 0.7f, 12, ash);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = target.Position + new Vector3(RandomRange(-3f, 3f), RandomRange(0.2f, 2f), RandomRange(-3f, 3f));
                    builder.AddBox(p, new Vector3(RandomRange(0.2f, 1.1f), RandomRange(0.2f, 0.9f), RandomRange(0.2f, 1.1f)), Quaternion.Euler(RandomRange(-35f, 35f), RandomRange(0f, 360f), RandomRange(-35f, 35f)), charred);
                }
            }
            var mesh = builder.Build("Wreck " + target.Label);
            meshes.Add(mesh);
            var go = new GameObject("Wreck " + target.Label);
            go.transform.SetParent(Root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.Opaque;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            wrecks.Add(go);
            return go;
        }

        public void Tick(float time)
        {
            for (int i = 0; i < Searchlights.Count; i++) Searchlights[i].Tick(time);
        }

        public void Dispose()
        {
            if (Root != null) UnityEngine.Object.Destroy(Root);
            for (int i = 0; i < meshes.Count; i++) if (meshes[i] != null) UnityEngine.Object.Destroy(meshes[i]);
            for (int i = 0; i < ownedMaterials.Count; i++) if (ownedMaterials[i] != null) UnityEngine.Object.Destroy(ownedMaterials[i]);
            meshes.Clear(); ownedMaterials.Clear(); wrecks.Clear(); Searchlights.Clear();
        }
    }
}
