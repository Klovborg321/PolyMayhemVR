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
            body.AddBox(new Vector3(-0.78f, eyeHeight - 0.88f, 0.15f), new Vector3(0.11f, 0.95f, 1.4f), Quaternion.identity, olive * 0.9f);
            body.AddBox(new Vector3(0.78f, eyeHeight - 0.88f, 0.15f), new Vector3(0.11f, 0.95f, 1.4f), Quaternion.identity, olive * 0.9f);
            body.AddBox(new Vector3(0f, eyeHeight - 0.88f, -0.42f), new Vector3(1.42f, 0.95f, 0.10f), Quaternion.identity, olive * 0.86f);
            body.AddCone(new Vector3(0f, eyeHeight - 1.05f, 2.25f), new Vector3(0f, eyeHeight - 1.02f, 4.35f), 0.72f, 10, olive * 0.94f);
            body.AddBox(new Vector3(0f, eyeHeight - 1.24f, 2.62f), new Vector3(0.72f, 0.5f, 0.6f), Quaternion.identity, dark);
            body.AddCylinder(new Vector3(0f, eyeHeight - 1.32f, 3.12f), new Vector3(0f, eyeHeight - 1.32f, 3.23f), 0.16f, 10, new Color(0.04f, 0.06f, 0.08f));
            // TADS sensor ball and mast sight.
            body.AddSphere(new Vector3(0f, eyeHeight - 0.98f, 3.38f), 0.24f, 10, 6, dark);
            body.AddBox(new Vector3(0f, eyeHeight - 1.22f, 3.3f), new Vector3(0.3f, 0.26f, 0.3f), Quaternion.identity, metal);
            body.AddDisc(new Vector3(0f, eyeHeight - 1.22f, 3.46f), Vector3.forward, 0.1f, 10, glow * 0.7f);
            // Stub wings and rocket pods. The wings start outside the cockpit tub and sit well below the
            // eye line; otherwise their inner ends pass through the pilot's forward view.
            // The canopy/window sill sits at eyeHeight - 0.38. Keep the wing top (wingY + 0.07)
            // at least 0.7 m below that, flush with the cockpit floor line, so no wing is visible
            // above the bottom edge of the windows.
            float wingY = eyeHeight - 1.15f;
            float podY = eyeHeight - 1.35f;
            for (int side = -1; side <= 1; side += 2)
            {
                body.AddBox(new Vector3(side * 1.45f, wingY, 0.55f), new Vector3(1.4f, 0.14f, 0.72f), Quaternion.identity, olive * 0.92f);
                body.AddCylinder(new Vector3(side * 1.68f, podY, 0.18f), new Vector3(side * 1.68f, podY, 1.48f), 0.34f, 12, dark);
                body.AddCylinder(new Vector3(side * 1.68f, podY, 1.49f), new Vector3(side * 1.68f, podY, 1.51f), 0.27f, 12, new Color(0.02f, 0.02f, 0.02f));
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f;
                    body.AddSphere(new Vector3(side * 1.68f + Mathf.Cos(a) * 0.19f, podY + Mathf.Sin(a) * 0.19f, 1.515f), 0.055f, 6, 4, metal * 0.6f);
                }
                body.AddBox(new Vector3(side * 1.9f, wingY + 0.08f, 0.35f), new Vector3(0.3f, 0.05f, 0.5f), Quaternion.identity, metal);
                // Navigation light: red left, green right.
                body.AddBox(new Vector3(side * 2.12f, wingY + 0.08f, 0.9f), new Vector3(0.10f, 0.10f, 0.10f), Quaternion.identity, side < 0 ? new Color(1f, 0.15f, 0.1f) : new Color(0.2f, 1f, 0.32f));
            }
            // Engine nacelles sit behind the pilot at shoulder height, so they only show over a shoulder
            // instead of filling the side windows.
            for (int side = -1; side <= 1; side += 2)
            {
                body.AddBox(new Vector3(side * 0.86f, eyeHeight - 0.02f, -1.6f), new Vector3(0.5f, 0.5f, 1.5f), Quaternion.identity, olive * 0.86f);
                body.AddCylinder(new Vector3(side * 0.86f, eyeHeight - 0.02f, -0.84f), new Vector3(side * 0.86f, eyeHeight - 0.02f, -0.86f), 0.2f, 10, new Color(0.02f, 0.02f, 0.022f));
                body.AddCylinder(new Vector3(side * 0.86f, eyeHeight + 0.02f, -2.35f), new Vector3(side * 0.86f, eyeHeight + 0.02f, -2.5f), 0.17f, 8, new Color(0.02f, 0.02f, 0.022f));
            }
            // Hump and mast fairing behind the canopy, so there is airframe behind you instead of a hole.
            body.AddBox(new Vector3(0f, eyeHeight - 0.08f, -1.15f), new Vector3(1.05f, 0.64f, 1.5f), Quaternion.identity, olive * 0.95f);
            body.AddBox(new Vector3(0f, eyeHeight + 0.42f, -0.72f), new Vector3(0.72f, 0.4f, 0.9f), Quaternion.identity, olive * 0.9f);
            // Tail boom (mostly visible when looking over a shoulder).
            body.AddBox(new Vector3(0f, 1.23f, -2.2f), new Vector3(0.38f, 0.34f, 3.2f), Quaternion.identity, olive * 0.9f);
            body.AddBox(new Vector3(0f, 1.68f, -3.55f), new Vector3(0.10f, 1.2f, 0.8f), Quaternion.Euler(-12f, 0f, 0f), olive);
            body.AddBox(new Vector3(0f, 0.98f, -3.5f), new Vector3(1.4f, 0.08f, 0.48f), Quaternion.identity, olive * 0.86f);
            // Rotor mast: above and behind the canopy so it never enters the pilot's forward view.
            body.AddCylinder(new Vector3(0f, 2.15f, -0.35f), new Vector3(0f, 2.92f, -0.35f), 0.16f, 10, metal);
            body.AddBox(new Vector3(0f, 2.94f, -0.35f), new Vector3(0.6f, 0.16f, 0.6f), Quaternion.identity, dark);

            // ---- Cockpit interior ----
            Color cabin = new Color(0.12f, 0.135f, 0.13f);
            Color frame = new Color(0.075f, 0.085f, 0.08f);
            Color bezel = new Color(0.02f, 0.024f, 0.024f);
            Color knob = new Color(0.32f, 0.34f, 0.33f);
            Color amber = new Color(1f, 0.62f, 0.18f);
            Color green = new Color(0.35f, 1f, 0.55f);
            Color red = new Color(1f, 0.22f, 0.16f);
            // Floor tub and side consoles with switch rows.
            body.AddBox(new Vector3(0f, eyeHeight - 1.14f, 0.15f), new Vector3(1.1f, 0.12f, 1.8f), Quaternion.identity, panel);
            for (int side = -1; side <= 1; side += 2)
            {
                body.AddBox(new Vector3(side * 0.52f, eyeHeight - 0.88f, 0.12f), new Vector3(0.2f, 0.4f, 1.3f), Quaternion.identity, cabin);
                body.AddBox(new Vector3(side * 0.52f, eyeHeight - 0.675f, 0.12f), new Vector3(0.21f, 0.03f, 1.25f), Quaternion.identity, bezel);
                for (int row = 0; row < 7; row++)
                    for (int col = 0; col < 3; col++)
                    {
                        int pick = (row * 3 + col + (side > 0 ? 1 : 0)) % 9;
                        Color c = pick == 0 ? amber : pick == 4 ? green : pick == 7 ? red : knob;
                        body.AddBox(new Vector3(side * (0.46f + col * 0.055f), eyeHeight - 0.652f, -0.36f + row * 0.15f), new Vector3(0.03f, 0.018f, 0.04f), Quaternion.identity, c);
                    }
                // Inner wall up to the sill, and the sill rail itself.
                body.AddBox(new Vector3(side * 0.585f, eyeHeight - 0.52f, 0.22f), new Vector3(0.03f, 0.3f, 1.0f), Quaternion.identity, cabin * 0.9f);
                body.AddBox(new Vector3(side * 0.67f, eyeHeight - 0.4f, 0.2f), new Vector3(0.24f, 0.04f, 1.2f), Quaternion.identity, olive * 0.9f);
                // Rear canopy side posts, closing the gap behind the side glass.
                body.AddBox(new Vector3(side * 0.52f, eyeHeight + 0.01f, -0.31f), new Vector3(0.05f, 0.8f, 0.27f), Quaternion.identity, frame);
            }
            // Armour bulkhead and roof behind the seat.
            body.AddBox(new Vector3(0f, eyeHeight - 0.88f, -0.42f), new Vector3(1.42f, 0.95f, 0.10f), Quaternion.identity, olive * 0.86f);
            body.AddBox(new Vector3(0f, eyeHeight + 0.01f, -0.45f), new Vector3(1.1f, 0.8f, 0.05f), Quaternion.identity, cabin);
            body.AddBox(new Vector3(0f, eyeHeight + 0.41f, -0.32f), new Vector3(1.0f, 0.04f, 0.27f), Quaternion.identity, frame);
            for (int i = 0; i < 4; i++)
                body.AddBox(new Vector3(-0.24f + i * 0.16f, eyeHeight + 0.385f, -0.32f), new Vector3(0.05f, 0.015f, 0.06f), Quaternion.identity, i == 1 ? amber : knob);

            // Instrument panel: it sits exactly behind the dashboard MFD canvas (ApacheUI, 0.7 x 0.2 m at
            // eye - 0.55, z 0.72, tilted 45 degrees), so both screens are framed by real bezels and nothing
            // in front of them cuts them off.
            Quaternion panelTilt = Quaternion.Euler(45f, 0f, 0f);
            Vector3 mfd = new Vector3(0f, eyeHeight - 0.55f, 0.72f);
            body.AddBox(mfd + panelTilt * new Vector3(0f, 0f, 0.03f), new Vector3(1.04f, 0.32f, 0.04f), panelTilt, cabin);
            float[] screenX = { -0.172f, 0.178f };
            float[] screenW = { 0.304f, 0.238f };
            for (int s = 0; s < 2; s++)
            {
                body.AddBox(mfd + panelTilt * new Vector3(screenX[s], 0f, 0.008f), new Vector3(screenW[s] + 0.06f, 0.234f, 0.02f), panelTilt, bezel);
                for (int i = 0; i < 5; i++)
                {
                    float bx = screenX[s] + (i - 2) * screenW[s] * 0.2f;
                    body.AddBox(mfd + panelTilt * new Vector3(bx, 0.104f, -0.004f), new Vector3(0.024f, 0.012f, 0.012f), panelTilt, knob);
                    body.AddBox(mfd + panelTilt * new Vector3(bx, -0.104f, -0.004f), new Vector3(0.024f, 0.012f, 0.012f), panelTilt, knob);
                }
                for (int i = 0; i < 4; i++)
                {
                    float by = (i - 1.5f) * 0.04f;
                    body.AddBox(mfd + panelTilt * new Vector3(screenX[s] - screenW[s] * 0.5f - 0.018f, by, -0.004f), new Vector3(0.012f, 0.022f, 0.012f), panelTilt, knob);
                    body.AddBox(mfd + panelTilt * new Vector3(screenX[s] + screenW[s] * 0.5f + 0.018f, by, -0.004f), new Vector3(0.012f, 0.022f, 0.012f), panelTilt, knob);
                }
            }
            // Warning lights in the strip between the screens.
            for (int i = 0; i < 3; i++)
                body.AddBox(mfd + panelTilt * new Vector3(0.0f, 0.07f - i * 0.05f, -0.004f), new Vector3(0.03f, 0.03f, 0.012f), panelTilt, i == 0 ? red : i == 1 ? amber : green);
            // Glare-shield coaming between the top of the panel and the windscreen, and the knee panel below.
            body.AddBox(new Vector3(0f, eyeHeight - 0.415f, 0.83f), new Vector3(1.06f, 0.07f, 0.12f), Quaternion.identity, frame);
            body.AddBeam(new Vector3(-0.5f, eyeHeight - 0.45f, 0.785f), new Vector3(0.5f, eyeHeight - 0.45f, 0.785f), 0.035f, bezel);
            body.AddBox(new Vector3(0f, eyeHeight - 0.88f, 0.67f), new Vector3(0.74f, 0.44f, 0.08f), Quaternion.Euler(-8f, 0f, 0f), cabin * 0.85f);
            for (int i = 0; i < 3; i++)
                body.AddCylinder(new Vector3(-0.2f + i * 0.2f, eyeHeight - 0.76f, 0.62f), new Vector3(-0.2f + i * 0.2f, eyeHeight - 0.76f, 0.60f), 0.045f, 12, bezel);

            // Seat and armour.
            body.AddBox(new Vector3(0f, eyeHeight - 1.02f, -0.12f), new Vector3(0.58f, 0.12f, 0.58f), Quaternion.identity, dark);
            body.AddBox(new Vector3(0f, eyeHeight - 0.62f, -0.3f), new Vector3(0.56f, 0.82f, 0.12f), Quaternion.Euler(8f, 0f, 0f), panel);
            body.AddBox(new Vector3(0f, eyeHeight - 0.1f, -0.36f), new Vector3(0.44f, 0.22f, 0.1f), Quaternion.identity, dark);
            body.AddBox(new Vector3(-0.34f, eyeHeight - 0.95f, 0.58f), new Vector3(0.12f, 0.32f, 0.34f), Quaternion.identity, dark);
            body.AddBox(new Vector3(0.34f, eyeHeight - 0.95f, 0.58f), new Vector3(0.12f, 0.32f, 0.34f), Quaternion.identity, dark);
            // Cyclic and collective.
            body.AddCylinder(new Vector3(0.3f, eyeHeight - 1.08f, 0.3f), new Vector3(0.28f, eyeHeight - 0.62f, 0.38f), 0.03f, 8, metal);
            body.AddBox(new Vector3(0.28f, eyeHeight - 0.58f, 0.39f), new Vector3(0.07f, 0.11f, 0.08f), Quaternion.Euler(-15f, 0f, 0f), dark);
            body.AddBox(new Vector3(0.28f, eyeHeight - 0.535f, 0.41f), new Vector3(0.025f, 0.02f, 0.025f), Quaternion.identity, red);
            body.AddCylinder(new Vector3(-0.44f, eyeHeight - 0.86f, -0.1f), new Vector3(-0.44f, eyeHeight - 0.72f, 0.36f), 0.03f, 8, metal);
            body.AddBox(new Vector3(-0.44f, eyeHeight - 0.70f, 0.39f), new Vector3(0.07f, 0.1f, 0.12f), Quaternion.Euler(12f, 0f, 0f), dark);
            // Pedals.
            body.AddBox(new Vector3(-0.2f, eyeHeight - 1.06f, 0.58f), new Vector3(0.14f, 0.04f, 0.22f), Quaternion.Euler(-30f, 0f, 0f), dark);
            body.AddBox(new Vector3(0.2f, eyeHeight - 1.06f, 0.58f), new Vector3(0.14f, 0.04f, 0.22f), Quaternion.Euler(-30f, 0f, 0f), dark);
            // Canopy glass.
            Color glassTint = new Color(0.22f, 0.52f, 0.64f, 0.07f);
            Vector3 frontBottomL = new Vector3(-0.52f, eyeHeight - 0.38f, 0.78f);
            Vector3 frontBottomR = new Vector3(0.52f, eyeHeight - 0.38f, 0.78f);
            Vector3 frontTopL = new Vector3(-0.43f, eyeHeight + 0.43f, 0.48f);
            Vector3 frontTopR = new Vector3(0.43f, eyeHeight + 0.43f, 0.48f);
            glass.AddQuad(frontBottomL, frontBottomR, frontTopR, frontTopL, glassTint, false);
            glass.AddQuad(new Vector3(-0.54f, eyeHeight - 0.38f, 0.68f), new Vector3(-0.54f, eyeHeight - 0.38f, -0.18f), new Vector3(-0.48f, eyeHeight + 0.39f, -0.16f), frontTopL, glassTint, false);
            glass.AddQuad(frontBottomR, new Vector3(0.54f, eyeHeight - 0.38f, -0.18f), new Vector3(0.48f, eyeHeight + 0.39f, -0.16f), frontTopR, glassTint, false);
            glass.AddQuad(frontTopL, frontTopR, new Vector3(0.48f, eyeHeight + 0.4f, -0.2f), new Vector3(-0.48f, eyeHeight + 0.4f, -0.2f), glassTint, false);

            // Canopy frame: chunky posts along every glass edge, plus the door divider on each side.
            Vector3 sideBottomRearL = new Vector3(-0.54f, eyeHeight - 0.38f, -0.18f), sideBottomRearR = new Vector3(0.54f, eyeHeight - 0.38f, -0.18f);
            Vector3 sideTopRearL = new Vector3(-0.48f, eyeHeight + 0.39f, -0.16f), sideTopRearR = new Vector3(0.48f, eyeHeight + 0.39f, -0.16f);
            body.AddBeam(frontTopL, frontTopR, 0.06f, frame);
            body.AddBeam(frontBottomL, frontTopL, 0.06f, frame);
            body.AddBeam(frontBottomR, frontTopR, 0.06f, frame);
            body.AddBeam(frontTopL, sideTopRearL, 0.055f, frame);
            body.AddBeam(frontTopR, sideTopRearR, 0.055f, frame);
            body.AddBeam(sideTopRearL, sideTopRearR, 0.055f, frame);
            body.AddBeam(frontBottomL, sideBottomRearL, 0.05f, frame);
            body.AddBeam(frontBottomR, sideBottomRearR, 0.05f, frame);
            body.AddBeam(new Vector3(-0.54f, eyeHeight - 0.38f, 0.24f), Vector3.Lerp(frontTopL, sideTopRearL, 0.5f), 0.04f, frame);
            body.AddBeam(new Vector3(0.54f, eyeHeight - 0.38f, 0.24f), Vector3.Lerp(frontTopR, sideTopRearR, 0.5f), 0.04f, frame);
            body.AddBeam(new Vector3(0f, eyeHeight + 0.42f, 0.46f), new Vector3(0f, eyeHeight + 0.41f, -0.18f), 0.04f, frame);
            // A small HUD combiner glass frame above the coaming.
            body.AddBox(new Vector3(0f, eyeHeight - 0.36f, 0.6f), new Vector3(0.12f, 0.03f, 0.08f), Quaternion.identity, bezel);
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
            var mesh = builder.Build("Apache chin turret");
            meshes.Add(mesh);
            GunPivot = new GameObject("Chin gun").transform;
            GunPivot.SetParent(Cockpit, false);
            GunPivot.localPosition = new Vector3(0f, 0.62f, 1.95f);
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
