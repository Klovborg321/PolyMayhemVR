using UnityEngine;
using UnityEngine.Rendering;

namespace MayhemVR
{
    /// <summary>The player's Apache: a low-poly exterior, a detailed-enough cockpit, a rotating rotor and a
    /// chin turret that follows the helmet sight. The camera lives inside, so mirrors and expensive canopy
    /// effects are deliberately left out.</summary>
    public sealed class ApacheCockpit
    {
        public GameObject Root;
        public Transform CameraShake;
        public Transform GunPivot;
        public Transform GunMuzzle;
        public Transform RocketLeft;
        public Transform RocketRight;
        public Transform Rotor;
        public Transform TailRotor;
        public Transform Cockpit;
        public GameObject ShellBody;
        public GameObject ShellGlass;

        readonly System.Collections.Generic.List<Mesh> meshes = new System.Collections.Generic.List<Mesh>();
        readonly System.Collections.Generic.List<Material> owned = new System.Collections.Generic.List<Material>();
        float rotorAngle;

        public void Build(ApacheMaterials materials, ApacheMap map, float eyeHeight, Transform parent)
        {
            Root = new GameObject("Apache AH-64");
            Root.transform.SetParent(parent, false);
            Cockpit = new GameObject("Cockpit").transform;
            Cockpit.SetParent(Root.transform, false);
            CameraShake = new GameObject("Camera shake").transform;
            CameraShake.SetParent(Cockpit, false);
            CameraShake.localPosition = Vector3.zero;
            CameraShake.localRotation = Quaternion.identity;

            var body = new ApacheMeshBuilder
            {
                SunDirection = map.sunDirection,
                Ambient = 0.58f,
                SunStrength = 0.58f
            };
            var glass = new ApacheMeshBuilder { Ambient = 1f, SunStrength = 1f };
            Color olive = new Color(0.17f, 0.19f, 0.16f);
            Color dark = new Color(0.055f, 0.065f, 0.06f);
            Color panel = new Color(0.10f, 0.115f, 0.105f);
            Color metal = new Color(0.20f, 0.23f, 0.22f);
            Color glow = map.accent;

            // Fuselage and nose. The belly is deliberately below the cockpit floor so the pilot's view
            // down to the instruments is open, while the side skins frame the seat.
            body.AddBox(new Vector3(0f, eyeHeight - 1.29f, 1.05f), new Vector3(1.45f, 0.72f, 3.0f), Quaternion.identity, olive);
            body.AddBox(new Vector3(-0.78f, eyeHeight - 0.88f, 0.78f), new Vector3(0.11f, 0.95f, 2.65f), Quaternion.identity, olive * 0.9f);
            body.AddBox(new Vector3(0.78f, eyeHeight - 0.88f, 0.78f), new Vector3(0.11f, 0.95f, 2.65f), Quaternion.identity, olive * 0.9f);
            body.AddBox(new Vector3(0f, eyeHeight - 0.88f, -0.42f), new Vector3(1.42f, 0.95f, 0.10f), Quaternion.identity, olive * 0.86f);
            body.AddCone(new Vector3(0f, eyeHeight - 1.05f, 2.25f), new Vector3(0f, eyeHeight - 1.02f, 4.35f), 0.72f, 10, olive * 0.94f);
            body.AddBox(new Vector3(0f, eyeHeight - 1.24f, 2.62f), new Vector3(0.72f, 0.5f, 0.6f), Quaternion.identity, dark);
            body.AddCylinder(new Vector3(0f, eyeHeight - 1.32f, 3.12f), new Vector3(0f, eyeHeight - 1.32f, 3.23f), 0.16f, 10, new Color(0.04f, 0.06f, 0.08f));
            // TADS sensor ball and mast sight.
            body.AddSphere(new Vector3(0f, eyeHeight - 0.98f, 3.38f), 0.24f, 10, 6, dark);
            body.AddBox(new Vector3(0f, eyeHeight - 0.72f, 3.15f), new Vector3(0.28f, 0.28f, 0.3f), Quaternion.identity, metal);
            body.AddDisc(new Vector3(0f, eyeHeight - 0.72f, 3.31f), Vector3.forward, 0.12f, 10, glow * 0.7f);
            // Stub wings and rocket pods.
            for (int side = -1; side <= 1; side += 2)
            {
                body.AddBox(new Vector3(side * 1.15f, 1.03f, 0.55f), new Vector3(2.1f, 0.14f, 0.72f), Quaternion.identity, olive * 0.92f);
                body.AddCylinder(new Vector3(side * 1.68f, 0.85f, 0.18f), new Vector3(side * 1.68f, 0.85f, 1.48f), 0.34f, 12, dark);
                body.AddCylinder(new Vector3(side * 1.68f, 0.85f, 1.49f), new Vector3(side * 1.68f, 0.85f, 1.51f), 0.27f, 12, new Color(0.02f, 0.02f, 0.02f));
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f;
                    body.AddSphere(new Vector3(side * 1.68f + Mathf.Cos(a) * 0.19f, 0.85f + Mathf.Sin(a) * 0.19f, 1.515f), 0.055f, 6, 4, metal * 0.6f);
                }
                body.AddBox(new Vector3(side * 1.9f, 1.13f, 0.35f), new Vector3(0.3f, 0.05f, 0.5f), Quaternion.identity, metal);
                // Navigation light: red left, green right.
                body.AddBox(new Vector3(side * 2.12f, 1.12f, 0.9f), new Vector3(0.10f, 0.10f, 0.10f), Quaternion.identity, side < 0 ? new Color(1f, 0.15f, 0.1f) : new Color(0.2f, 1f, 0.32f));
            }
            // Engine nacelles and exhausts.
            for (int side = -1; side <= 1; side += 2)
            {
                body.AddBox(new Vector3(side * 0.88f, eyeHeight + 0.18f, -0.2f), new Vector3(0.52f, 0.42f, 1.2f), Quaternion.identity, metal * 0.82f);
                body.AddCylinder(new Vector3(side * 0.88f, eyeHeight + 0.12f, -0.82f), new Vector3(side * 0.88f, eyeHeight + 0.12f, -0.92f), 0.18f, 8, new Color(0.02f, 0.02f, 0.022f));
            }
            // Tail boom (mostly visible when looking over a shoulder).
            body.AddBox(new Vector3(0f, 1.23f, -2.2f), new Vector3(0.38f, 0.34f, 3.2f), Quaternion.identity, olive * 0.9f);
            body.AddBox(new Vector3(0f, 1.68f, -3.55f), new Vector3(0.10f, 1.2f, 0.8f), Quaternion.Euler(-12f, 0f, 0f), olive);
            body.AddBox(new Vector3(0f, 0.98f, -3.5f), new Vector3(1.4f, 0.08f, 0.48f), Quaternion.identity, olive * 0.86f);
            // Rotor mast: above and behind the canopy so it never enters the pilot's forward view.
            body.AddCylinder(new Vector3(0f, 2.15f, -0.35f), new Vector3(0f, 2.92f, -0.35f), 0.16f, 10, metal);
            body.AddBox(new Vector3(0f, 2.94f, -0.35f), new Vector3(0.6f, 0.16f, 0.6f), Quaternion.identity, dark);

            // Cockpit tub, consoles and seat.
            float dashY = eyeHeight - 0.56f;
            body.AddBox(new Vector3(0f, eyeHeight - 1.14f, 0.15f), new Vector3(1.08f, 0.12f, 1.8f), Quaternion.identity, panel);
            body.AddBox(new Vector3(-0.53f, eyeHeight - 0.88f, 0.1f), new Vector3(0.18f, 0.38f, 1.4f), Quaternion.identity, dark);
            body.AddBox(new Vector3(0.53f, eyeHeight - 0.88f, 0.1f), new Vector3(0.18f, 0.38f, 1.4f), Quaternion.identity, dark);
            body.AddBox(new Vector3(-0.53f, eyeHeight - 0.67f, 0.1f), new Vector3(0.2f, 0.05f, 1.2f), Quaternion.identity, metal * 0.7f);
            body.AddBox(new Vector3(0.53f, eyeHeight - 0.67f, 0.1f), new Vector3(0.2f, 0.05f, 1.2f), Quaternion.identity, metal * 0.7f);
            body.AddBox(new Vector3(0f, dashY, 0.78f), new Vector3(1.12f, 0.20f, 0.34f), Quaternion.Euler(-18f, 0f, 0f), dark);
            body.AddBox(new Vector3(0f, eyeHeight - 0.39f, 0.62f), new Vector3(1.08f, 0.11f, 0.52f), Quaternion.Euler(10f, 0f, 0f), panel);
            body.AddBox(new Vector3(-0.32f, eyeHeight - 0.44f, 0.84f), new Vector3(0.36f, 0.22f, 0.035f), Quaternion.Euler(-18f, 0f, 0f), new Color(0.015f, 0.02f, 0.02f));
            body.AddBox(new Vector3(0.32f, eyeHeight - 0.44f, 0.84f), new Vector3(0.36f, 0.22f, 0.035f), Quaternion.Euler(-18f, 0f, 0f), new Color(0.015f, 0.02f, 0.02f));
            // Overhead console.
            body.AddBox(new Vector3(0f, eyeHeight + 0.28f, 0.12f), new Vector3(0.46f, 0.1f, 0.4f), Quaternion.identity, dark);
            for (int i = 0; i < 4; i++)
                body.AddBox(new Vector3(-0.15f + i * 0.1f, eyeHeight + 0.22f, 0.1f), new Vector3(0.045f, 0.02f, 0.05f), Quaternion.identity, i % 2 == 0 ? new Color(1f, 0.36f, 0.2f) : new Color(0.3f, 1f, 0.7f));
            // Seat and armour.
            body.AddBox(new Vector3(0f, eyeHeight - 1.02f, -0.12f), new Vector3(0.58f, 0.12f, 0.58f), Quaternion.identity, dark);
            body.AddBox(new Vector3(0f, eyeHeight - 0.62f, -0.3f), new Vector3(0.56f, 0.82f, 0.12f), Quaternion.Euler(8f, 0f, 0f), panel);
            body.AddBox(new Vector3(0f, eyeHeight - 0.1f, -0.32f), new Vector3(0.44f, 0.22f, 0.14f), Quaternion.identity, dark);
            body.AddBox(new Vector3(-0.34f, eyeHeight - 0.95f, 0.58f), new Vector3(0.12f, 0.32f, 0.34f), Quaternion.identity, dark);
            body.AddBox(new Vector3(0.34f, eyeHeight - 0.95f, 0.58f), new Vector3(0.12f, 0.32f, 0.34f), Quaternion.identity, dark);
            // Cyclic and collective.
            body.AddCylinder(new Vector3(0.37f, eyeHeight - 0.92f, 0.36f), new Vector3(0.34f, eyeHeight - 0.46f, 0.52f), 0.035f, 8, metal);
            body.AddBox(new Vector3(0.34f, eyeHeight - 0.42f, 0.54f), new Vector3(0.09f, 0.12f, 0.09f), Quaternion.Euler(-20f, 0f, 0f), dark);
            body.AddCylinder(new Vector3(-0.4f, eyeHeight - 0.9f, 0.22f), new Vector3(-0.42f, eyeHeight - 0.5f, 0.68f), 0.035f, 8, metal);
            body.AddBox(new Vector3(-0.42f, eyeHeight - 0.45f, 0.7f), new Vector3(0.08f, 0.14f, 0.12f), Quaternion.Euler(12f, 0f, 0f), dark);
            // Pedals.
            body.AddBox(new Vector3(-0.24f, eyeHeight - 1.1f, 0.62f), new Vector3(0.16f, 0.04f, 0.24f), Quaternion.Euler(-12f, 0f, 0f), dark);
            body.AddBox(new Vector3(0.24f, eyeHeight - 1.1f, 0.62f), new Vector3(0.16f, 0.04f, 0.24f), Quaternion.Euler(-12f, 0f, 0f), dark);
            // Cockpit frame rails.
            body.AddBeam(new Vector3(-0.56f, eyeHeight - 0.34f, 0.62f), new Vector3(-0.45f, eyeHeight + 0.44f, 0.42f), 0.045f, dark);
            body.AddBeam(new Vector3(0.56f, eyeHeight - 0.34f, 0.62f), new Vector3(0.45f, eyeHeight + 0.44f, 0.42f), 0.045f, dark);
            body.AddBeam(new Vector3(-0.46f, eyeHeight + 0.46f, 0.42f), new Vector3(0.46f, eyeHeight + 0.46f, 0.42f), 0.045f, dark);
            body.AddBeam(new Vector3(-0.56f, eyeHeight - 0.34f, 0.62f), new Vector3(-0.56f, eyeHeight + 0.3f, -0.25f), 0.035f, dark);
            body.AddBeam(new Vector3(0.56f, eyeHeight - 0.34f, 0.62f), new Vector3(0.56f, eyeHeight + 0.3f, -0.25f), 0.035f, dark);
            // Small cockpit lights.
            body.AddBox(new Vector3(-0.44f, eyeHeight - 0.55f, 0.64f), new Vector3(0.06f, 0.03f, 0.03f), Quaternion.identity, new Color(1f, 0.25f, 0.2f));
            body.AddBox(new Vector3(0.44f, eyeHeight - 0.55f, 0.64f), new Vector3(0.06f, 0.03f, 0.03f), Quaternion.identity, new Color(0.3f, 1f, 0.62f));

            // Canopy glass.
            Color glassTint = new Color(0.22f, 0.52f, 0.64f, 0.14f);
            Vector3 frontBottomL = new Vector3(-0.52f, eyeHeight - 0.38f, 0.78f);
            Vector3 frontBottomR = new Vector3(0.52f, eyeHeight - 0.38f, 0.78f);
            Vector3 frontTopL = new Vector3(-0.43f, eyeHeight + 0.43f, 0.48f);
            Vector3 frontTopR = new Vector3(0.43f, eyeHeight + 0.43f, 0.48f);
            glass.AddQuad(frontBottomL, frontBottomR, frontTopR, frontTopL, glassTint, false);
            glass.AddQuad(new Vector3(-0.54f, eyeHeight - 0.38f, 0.68f), new Vector3(-0.54f, eyeHeight - 0.38f, -0.18f), new Vector3(-0.48f, eyeHeight + 0.38f, -0.12f), frontTopL, glassTint, false);
            glass.AddQuad(frontBottomR, new Vector3(0.54f, eyeHeight - 0.38f, -0.18f), new Vector3(0.48f, eyeHeight + 0.38f, -0.12f), frontTopR, glassTint, false);
            glass.AddQuad(frontTopL, frontTopR, new Vector3(0.48f, eyeHeight + 0.4f, -0.2f), new Vector3(-0.48f, eyeHeight + 0.4f, -0.2f), glassTint, false);

            var bodyMesh = body.Build("Apache cockpit and fuselage");
            meshes.Add(bodyMesh);
            var bodyGo = new GameObject("Apache body mesh");
            ShellBody = bodyGo;
            bodyGo.transform.SetParent(Cockpit, false);
            bodyGo.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
            var bodyRenderer = bodyGo.AddComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = materials.Opaque;
            bodyRenderer.shadowCastingMode = ShadowCastingMode.Off;
            bodyRenderer.receiveShadows = false;
            bodyRenderer.lightProbeUsage = LightProbeUsage.Off;

            var glassMesh = glass.Build("Apache canopy");
            meshes.Add(glassMesh);
            var glassGo = new GameObject("Apache canopy glass");
            ShellGlass = glassGo;
            glassGo.transform.SetParent(Cockpit, false);
            glassGo.AddComponent<MeshFilter>().sharedMesh = glassMesh;
            var glassRenderer = glassGo.AddComponent<MeshRenderer>();
            glassRenderer.sharedMaterial = materials.Glass;
            glassRenderer.shadowCastingMode = ShadowCastingMode.Off;
            glassRenderer.receiveShadows = false;
            glassRenderer.lightProbeUsage = LightProbeUsage.Off;

            BuildChinTurret(materials, map);
            BuildRotors(materials, map);
        }

        void BuildChinTurret(ApacheMaterials materials, ApacheMap map)
        {
            var builder = new ApacheMeshBuilder { SunDirection = map.sunDirection, Ambient = 0.55f, SunStrength = 0.5f };
            Color dark = new Color(0.06f, 0.07f, 0.065f);
            Color metal = new Color(0.19f, 0.22f, 0.21f);
            builder.AddSphere(Vector3.zero, 0.24f, 10, 5, dark);
            builder.AddBox(new Vector3(0f, 0.02f, 0.1f), new Vector3(0.24f, 0.18f, 0.34f), Quaternion.identity, metal * 0.9f);
            builder.AddCylinder(new Vector3(0f, 0.02f, 0.18f), new Vector3(0f, 0.02f, 1.4f), 0.07f, 8, dark);
            builder.AddCylinder(new Vector3(0f, 0.02f, 1.38f), new Vector3(0f, 0.02f, 1.50f), 0.1f, 8, new Color(0.08f, 0.08f, 0.07f));
            builder.AddBox(new Vector3(0.3f, 0.18f, 0.02f), new Vector3(0.18f, 0.18f, 0.4f), Quaternion.identity, new Color(0.02f, 0.03f, 0.04f));
            var mesh = builder.Build("Apache chin turret");
            meshes.Add(mesh);
            GunPivot = new GameObject("Chin gun").transform;
            GunPivot.SetParent(Cockpit, false);
            GunPivot.localPosition = new Vector3(0f, 0.62f, 2.95f);
            GunPivot.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = GunPivot.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.Opaque;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            GunMuzzle = new GameObject("Gun muzzle").transform;
            GunMuzzle.SetParent(GunPivot, false);
            GunMuzzle.localPosition = new Vector3(0f, 0.02f, 1.6f);
            RocketLeft = new GameObject("Rocket pod left").transform;
            RocketLeft.SetParent(Cockpit, false);
            RocketLeft.localPosition = new Vector3(-1.68f, 0.85f, 1.56f);
            RocketRight = new GameObject("Rocket pod right").transform;
            RocketRight.SetParent(Cockpit, false);
            RocketRight.localPosition = new Vector3(1.68f, 0.85f, 1.56f);
        }

        void BuildRotors(ApacheMaterials materials, ApacheMap map)
        {
            var builder = new ApacheMeshBuilder { SunDirection = map.sunDirection, Ambient = 0.6f, SunStrength = 0.5f };
            Color dark = new Color(0.06f, 0.07f, 0.065f);
            for (int i = 0; i < 4; i++)
            {
                Quaternion rotation = Quaternion.Euler(0f, i * 90f, 0f);
                Vector3 centre = rotation * new Vector3(2.65f, 0f, 0f);
                builder.AddBox(centre, new Vector3(5.3f, 0.035f, 0.17f), rotation, dark);
                builder.AddBox(rotation * new Vector3(0.1f, 0.02f, 0f), new Vector3(0.35f, 0.1f, 0.2f), rotation, new Color(0.2f, 0.22f, 0.2f));
            }
            builder.AddCylinder(new Vector3(0f, -0.12f, 0f), new Vector3(0f, 0.08f, 0f), 0.19f, 10, dark);
            var mesh = builder.Build("Apache main rotor");
            meshes.Add(mesh);
            Rotor = new GameObject("Main rotor").transform;
            Rotor.SetParent(Cockpit, false);
            Rotor.localPosition = new Vector3(0f, 3.04f, -0.35f);
            Rotor.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = Rotor.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.Opaque;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // Blur disc.
            var disc = new GameObject("Rotor blur");
            disc.transform.SetParent(Cockpit, false);
            disc.transform.localPosition = new Vector3(0f, 3.03f, -0.35f);
            disc.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            disc.transform.localScale = new Vector3(10.6f, 10.6f, 1f);
            disc.AddComponent<MeshFilter>().sharedMesh = ApacheGeometry.Circle(1f, 36);
            var discRenderer = disc.AddComponent<MeshRenderer>();
            var discMaterial = new Material(materials.Alpha) { name = "Apache rotor blur" };
            discMaterial.SetTexture("_MainTex", materials.White);
            discMaterial.SetColor("_Color", new Color(0.1f, 0.11f, 0.1f, 0.12f));
            owned.Add(discMaterial);
            discRenderer.sharedMaterial = discMaterial;
            discRenderer.shadowCastingMode = ShadowCastingMode.Off;
            discRenderer.receiveShadows = false;

            // Tail rotor.
            var tail = new ApacheMeshBuilder { Ambient = 0.6f, SunStrength = 0.45f, SunDirection = map.sunDirection };
            for (int i = 0; i < 2; i++)
                tail.AddBox(Quaternion.Euler(0f, 0f, i * 90f) * new Vector3(0f, 0.75f, 0f), new Vector3(0.03f, 1.5f, 0.10f), Quaternion.Euler(0f, 0f, i * 90f), dark);
            var tailMesh = tail.Build("Apache tail rotor");
            meshes.Add(tailMesh);
            TailRotor = new GameObject("Tail rotor").transform;
            TailRotor.SetParent(Cockpit, false);
            TailRotor.localPosition = new Vector3(0.23f, 1.52f, -3.95f);
            TailRotor.localRotation = Quaternion.Euler(0f, 0f, 90f);
            TailRotor.gameObject.AddComponent<MeshFilter>().sharedMesh = tailMesh;
            var tailRenderer = TailRotor.gameObject.AddComponent<MeshRenderer>();
            tailRenderer.sharedMaterial = materials.Opaque;
            tailRenderer.shadowCastingMode = ShadowCastingMode.Off;
            tailRenderer.receiveShadows = false;
        }

        /// <summary>Hides the opaque airframe while the briefing/pause boards are up so they never sit behind
        /// a canopy frame; restores the full cockpit when the player launches or resumes.</summary>
        public void SetShellVisible(bool visible)
        {
            if (ShellBody != null) ShellBody.SetActive(visible);
            if (ShellGlass != null) ShellGlass.SetActive(visible);
        }

        public void Tick(float dt, float throttle)
        {
            if (Rotor != null)
            {
                rotorAngle += (18f + throttle * 36f) * 360f * dt;
                rotorAngle %= 360f;
                Rotor.localRotation = Quaternion.Euler(0f, rotorAngle, 0f);
            }
            if (TailRotor != null) TailRotor.Rotate(0f, 0f, (20f + throttle * 35f) * 720f * dt, Space.Self);
        }

        public void SetCameraPose(Transform camera)
        {
            if (camera == null || CameraShake == null) return;
            camera.SetParent(CameraShake, false);
        }

        public void Dispose()
        {
            for (int i = 0; i < meshes.Count; i++) if (meshes[i] != null) Object.Destroy(meshes[i]);
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Object.Destroy(owned[i]);
            meshes.Clear(); owned.Clear();
            if (Root != null) Object.Destroy(Root);
        }
    }
}
