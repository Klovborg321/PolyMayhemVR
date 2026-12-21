using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MayhemVR
{
    /// <summary>Solo VR Apache Strike. Five procedural island operations, cockpit view, helmet-sighted cannon,
    /// guided Hydra rockets, radar-guided flak, and an RTB leg. Launched from the arcade lobby and returns there.</summary>
    public sealed partial class MayhemApacheStrike : MonoBehaviour
    {
        public enum State { Menu, Loading, Playing, Paused, Complete, Failed }
        public static MayhemApacheStrike Instance { get; private set; }

        public ApacheMaterials Materials { get; private set; }
        public ApacheWorld World { get; private set; }
        public ApacheCockpit Cockpit { get; private set; }
        public ApacheUI UI { get; private set; }
        public ApacheAudio Audio { get; private set; }
        public ApacheVfx Vfx { get; private set; }
        public Camera View { get; private set; }
        public ApacheMap Map { get; private set; }
        public State CurrentState { get; private set; } = State.Menu;
        public int SelectedMap { get; private set; }
        public bool IsVR { get; private set; }

        readonly List<XRInputSubsystem> inputSubsystems = new List<XRInputSubsystem>();
        readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
        bool floorOrigin, initialized, menuIntroPlayed, approachPlayed, ridgeCleared, radarDown, rtb, damageVoicePlayed, crashImpacted;
        float eyeHeight = 1.62f;
        float initialHeadY;
        // Where the headset was when the view was last centred: the eye sits in the middle of the seat there,
        // and only leaning away from it moves the eye. Without it, standing off the play-area centre put you
        // against the side of the cockpit.
        Vector3 headAnchor;
        bool headAnchorSet;
        float lastHeadYaw = float.NaN;
        UnityEngine.XR.InputDevice headset, rightDevice, leftDevice;
        Vector2 rightStick, leftStick;
        float trigger;
        bool aHeld, bHeld, menuHeld, triggerHeld, stickHeld, stickHeldLast;
        // Right-controller tilt: roll turns the nose, pitch climbs/descends. The neutral pose is captured at launch
        // and can be re-centred with the right thumbstick click.
        float controllerTilt, controllerRoll, tiltBaseline, rollBaseline;
        Vector3 pointerOrigin, pointerDirection;
        bool pointerPoseValid;
        Quaternion rightGripRotation = Quaternion.identity;
        bool rightTracked;
        Vector3 lastHeadPosition;
        Quaternion lastHeadRotation = Quaternion.identity;
        // Yaw applied to the tracking space so the pilot faces the mission board. Recentres when the
        // menu opens and is nudged by the menu snap turn; controller poses use it too so the ray
        // stays aligned with what the player sees.
        float viewYawOffset;
        bool menuTurnRearmed = true;
        bool menuViewRecentred;

        // Desktop look and input.
        float lookYaw, lookPitch;
        bool desktopFireHeld, desktopRocketHeld;
        const float MaxSpeed = 75f;
        const float MaxClimb = 22f;
        const float MaxYawRate = 100f;
        const float MaxStrafe = 22f;

        // Flight state.
        float yaw, yawRate, speed, strafeSpeed, throttle, verticalSpeed, pitchVisual, rollVisual, gunRecoil;
        float aimYaw, aimPitch; // always zero now: the sight is fixed to the nose
        bool rocketMode; // B switches between the 30mm cannon and the homing Hydra rockets
        bool tiltCentred;
        Vector3 currentVelocity;
        float shake, crashTimer;
        bool lowAltitude;
        float surfaceHeight;

        // Mission state.
        float health = 180f, maxHealth = 180f, lastDamageTime = -10f, missionTime, lastIncomingShot = -10f;
        int gunAmmo = 1800, rockets = 16;
        float nextGun, nextRocket, nextWarningBeep, nextHudVoice, nextDamageBeep;
        bool aimValid = true;
        Vector3 aimPoint;
        Vector3 gunSightPoint; // where cannon rounds fired now would land; the crosshair is drawn over it
        // Movie-style seeker: a target under the nose is acquired, two sights converge, then LOCKED.
        ApacheTarget lockTarget;
        float lockProgress;
        int ridgeKills, siloKills;
        Coroutine launchRoutine, fadeRoutine;
        readonly List<BurnPoint> burning = new List<BurnPoint>();

        struct BurnPoint
        {
            public Vector3 Position;
            public float Life;
            public float NextSmoke;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Application.targetFrameRate = 90;
            QualitySettings.vSyncCount = 0;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        void Start()
        {
            StartCoroutine(InitializeRoutine());
        }

        IEnumerator InitializeRoutine()
        {
            ConfigureTrackingOrigin();
            yield return null;
            ConfigureTrackingOrigin();
            ReadRawTracking();
            eyeHeight = IsVR ? Mathf.Clamp(lastHeadPosition.y + (floorOrigin ? 0f : 1.65f), 1.12f, 1.96f) : 1.62f;
            initialHeadY = lastHeadPosition.y;
            Materials = new ApacheMaterials();
            Materials.ApplyMap(ApacheMap.All[0]);
            CreateCamera();
            Audio = new ApacheAudio();
            Audio.Initialize(transform);
            Vfx = new ApacheVfx(Materials, transform);
            Vfx.SetCamera(View);
            Cockpit = new ApacheCockpit();
            Cockpit.Build(Materials, ApacheMap.All[0], eyeHeight, transform);
            Cockpit.SetCameraPose(View.transform);
            View.transform.localPosition = new Vector3(0f, eyeHeight, 0.02f);
            View.transform.localRotation = Quaternion.identity;
            UI = new ApacheUI();
            UI.Initialize(Materials, View, Cockpit.Cockpit, eyeHeight);
            Cockpit.SetShellVisible(false);
            UI.SetMapCallbacks(OnSelectMap, LaunchSelectedMap, ReturnToLobby);
            UI.ClickSound = Audio.Click;
            UI.HoverSound = () => Audio.Beep(0.06f, 1.4f);
            BuildMenuWorld();
            SetCursor(false);
            ApplyFramePacing();
            initialized = true;
            UI.SetSelectedMap(SelectedMap);
            StartCoroutine(MenuIntroRoutine());
            Application.onBeforeRender += BeforeRender;
#if UNITY_EDITOR
            foreach (string arg in Environment.GetCommandLineArgs())
                if (arg == "-apacheSelfTest") { StartCoroutine(EditorSelfTest()); break; }
#endif
        }

#if UNITY_EDITOR
        IEnumerator EditorSelfTest()
        {
            yield return new WaitForSecondsRealtime(2f);
            Debug.Log("APACHE-SELFTEST: menu state=" + CurrentState + " cockpitChildren=" + (Cockpit != null ? Cockpit.Cockpit.childCount : 0));
            bool tileOk = Resources.Load<Texture2D>("ArcadeTiles/apache") != null;
            bool mapsOk = true, voiceOk = true;
            for (int i = 0; i < ApacheMap.All.Length; i++)
            {
                if (Resources.Load<Texture2D>("ApacheMaps/" + ApacheMap.All[i].id) == null) mapsOk = false;
                if (Resources.Load<AudioClip>(ApacheMap.All[i].briefingResource) == null) voiceOk = false;
            }
            Debug.Log("APACHE-SELFTEST: integration arcade=" + MayhemArcade.Games[0].id + " title=" + MayhemArcade.Title("apache") + " tile=" + tileOk + " maps=" + mapsOk + " voices=" + voiceOk);
            Capture("apache_menu", View, null);
            LaunchMap(0);
            yield return new WaitForSecondsRealtime(7f);
            Debug.Log("APACHE-SELFTEST: state=" + CurrentState + " world=" + (World != null) + " targets=" + (World != null ? World.AllTargets.Count : 0) + " silos=" + (World != null ? World.Silos.Count : 0));
            int sceneTriangles = 0, sceneRenderers = 0;
            var sceneMeshes = UnityEngine.Object.FindObjectsByType<MeshFilter>();
            for (int i = 0; i < sceneMeshes.Length; i++)
            {
                var m = sceneMeshes[i].sharedMesh;
                if (m == null) continue;
                sceneTriangles += m.triangles.Length / 3;
                sceneRenderers++;
            }
            Debug.Log("APACHE-SELFTEST: scene meshes=" + sceneRenderers + " triangles=" + sceneTriangles);
            Capture("apache_flight", View, null);
            Capture("apache_approach", View, new Vector3(0f, 260f, -920f), Quaternion.Euler(8f, 0f, 0f));
            Capture("apache_base", View, new Vector3(300f, 220f, 300f), Quaternion.LookRotation(new Vector3(0f, 70f, 0f) - new Vector3(300f, 220f, 300f), Vector3.up));
            if (World != null && World.Silos.Count > 0)
            {
                var silo = World.Silos[0];
                Vector3 cameraPosition = silo.Position + new Vector3(42f, 26f, 42f);
                Capture("apache_silo", View, cameraPosition, Quaternion.LookRotation(silo.Centre - cameraPosition, Vector3.up));
            }
            if (World != null)
            {
                if (World.Silos.Count > 0)
                {
                    var silo = World.Silos[0];
                    Vector3 point = silo.Centre;
                    var method = GetType().GetMethod("DamageTarget", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    if (method != null) method.Invoke(this, new object[] { silo, 999f, point, true });
                    Debug.Log("APACHE-SELFTEST: silo alive after hit=" + silo.Alive);
                }
                var gun = GetType().GetMethod("FireGun", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (gun != null) gun.Invoke(this, null);
                var rocket = GetType().GetMethod("FireRocket", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (rocket != null) rocket.Invoke(this, null);
            }
            yield return new WaitForSecondsRealtime(1.5f);
            PauseMission();
            yield return new WaitForSecondsRealtime(0.3f);
            Capture("apache_pause", View, null);
            ResumeMission();
            Debug.Log("APACHE-SELFTEST: map0 state=" + CurrentState + " health=" + health + " gun=" + gunAmmo + " rockets=" + rockets);
            if (World != null)
            {
                for (int i = 0; i < World.Silos.Count; i++)
                {
                    var silo = World.Silos[i];
                    if (silo == null || !silo.Alive) continue;
                    var method = GetType().GetMethod("DamageTarget", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    if (method != null) method.Invoke(this, new object[] { silo, 999f, silo.Centre, true });
                }
                yield return new WaitForSecondsRealtime(0.8f);
                if (Cockpit != null) Cockpit.Root.transform.position = World.FriendlyPad + Vector3.up * 80f;
                yield return new WaitForSecondsRealtime(1.2f);
                Debug.Log("APACHE-SELFTEST: complete state=" + CurrentState + " rtb=" + rtb);
                yield return new WaitForSecondsRealtime(1.8f);
                Capture("apache_results", View, null);
            }
            for (int map = 1; map < ApacheMap.All.Length; map++)
            {
                LaunchMap(map);
                yield return new WaitForSecondsRealtime(4f);
                Debug.Log("APACHE-SELFTEST: map" + map + " state=" + CurrentState + " world=" + (World != null) + " targets=" + (World != null ? World.AllTargets.Count : 0) + " silos=" + (World != null ? World.Silos.Count : 0) + " towers=" + (World != null ? World.RidgeTowers.Count : 0));
                if (map == 1 && World != null && World.RidgeTowers.Count > 0)
                {
                    Cockpit.Root.transform.position = new Vector3(0f, 190f, -650f);
                    yield return new WaitForSecondsRealtime(1.2f);
                    Capture("apache_aa", View, null);
                    yield return new WaitForSecondsRealtime(2.2f);
                    Debug.Log("APACHE-SELFTEST: AA state=" + CurrentState + " health=" + health.ToString("F1") + " incoming=" + (Time.time - lastIncomingShot < 2f));
                }
            }
            if (CurrentState == State.Playing) { FailMission("SELFTEST", true); yield return new WaitForSecondsRealtime(3.4f); Debug.Log("APACHE-SELFTEST: failure state=" + CurrentState); Capture("apache_failed", View, null); }
            yield return new WaitForSecondsRealtime(0.5f);
            UnityEditor.EditorApplication.Exit(0);
        }

        void Capture(string name, Camera source, Vector3? position, Quaternion rotation = default)
        {
            const int width = 1280, height = 720;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            Camera cam = source;
            GameObject temp = null;
            if (position.HasValue)
            {
                temp = new GameObject("Self-test capture camera");
                var copy = temp.AddComponent<Camera>();
                copy.CopyFrom(source);
                copy.enabled = true;
                copy.transform.SetPositionAndRotation(position.Value, rotation);
                copy.transform.localScale = Vector3.one;
                cam = copy;
            }
            var previous = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = previous;
            try { System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath, "..", "Logs", name + ".png"), tex.EncodeToPNG()); }
            catch (System.Exception e) { Debug.LogWarning("APACHE-SELFTEST: capture failed " + e.Message); }
            Destroy(tex);
            rt.Release();
            Destroy(rt);
            if (temp != null) Destroy(temp);
            Debug.Log("APACHE-SELFTEST: captured " + name);
        }
#endif

        void OnDestroy()
        {
            Application.onBeforeRender -= BeforeRender;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            if (launchRoutine != null) StopCoroutine(launchRoutine);
            Vfx?.Destroy();
            UI?.Dispose();
            Cockpit?.Dispose();
            World?.Dispose();
            Audio?.Dispose();
            if (rocketMesh != null) Destroy(rocketMesh);
            Materials?.Dispose();
            if (Instance == this) Instance = null;
        }

        void ConfigureTrackingOrigin()
        {
            inputSubsystems.Clear();
            SubsystemManager.GetSubsystems(inputSubsystems);
            floorOrigin = false;
            for (int i = 0; i < inputSubsystems.Count; i++)
            {
                var subsystem = inputSubsystems[i];
                if ((subsystem.GetSupportedTrackingOriginModes() & TrackingOriginModeFlags.Floor) != 0)
                    subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                if (subsystem.GetTrackingOriginMode() == TrackingOriginModeFlags.Floor) floorOrigin = true;
            }
            IsVR = XRSettings.isDeviceActive;
        }

        void ApplyFramePacing()
        {
            MayhemQuestRefreshRate.Request(90);
            Application.targetFrameRate = 90;
            QualitySettings.vSyncCount = 0;
            SubsystemManager.GetSubsystems(displays);
            for (int i = 0; i < displays.Count; i++)
            {
                if (!displays[i].running) continue;
                displays[i].foveatedRenderingLevel = 0.5f;
                break;
            }
        }

        void CreateCamera()
        {
            var go = new GameObject("Apache cockpit camera");
            go.transform.SetParent(transform, false);
            go.tag = "MainCamera";
            View = go.AddComponent<Camera>();
            View.nearClipPlane = 0.025f;
            View.farClipPlane = 12000f;
            View.fieldOfView = 78f;
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = ApacheMap.All[0].skyHorizon;
            View.allowHDR = false;
            View.allowMSAA = false;
            go.AddComponent<AudioListener>();
        }

        IEnumerator MenuIntroRoutine()
        {
            yield return new WaitForSeconds(0.7f);
            if (CurrentState != State.Menu || Audio.VoicePlaying) yield break;
            menuIntroPlayed = true;
            Voice("ApacheAudio/menu_intro", "Overlord: Apache Strike. Choose your area of operations. Good hunting.", 6f);
        }

        IEnumerator ControlsHintRoutine()
        {
            yield return new WaitForSecondsRealtime(6.5f);
            if (CurrentState != State.Playing) yield break;
            UI.ShowSubtitle("A / TRIGGER = 30MM CANNON     GRIP / B = ROCKETS\nLEFT STICK = ALTITUDE     RIGHT STICK = SPEED + STRAFE     TWIST RIGHT CONTROLLER = TURN     TILT IT = SPEED", 6f);
        }

        // ---------------------------------------------------------------- input
        void ReadRawTracking()
        {
            headset = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (headset.isValid)
            {
                if (headset.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 hp)) lastHeadPosition = hp;
                if (headset.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion hr)) { lastHeadRotation = hr; NoteHeadRotation(); }
            }
            rightDevice = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            leftDevice = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            rightTracked = rightDevice.isValid;
            IsVR = XRSettings.isDeviceActive || (headset.isValid && headset.TryGetFeatureValue(CommonUsages.userPresence, out bool present) && present);
            rightStick = Vector2.zero;
            leftStick = Vector2.zero;
            trigger = 0f;
            if (rightDevice.isValid)
            {
                rightDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out rightStick);
                rightDevice.TryGetFeatureValue(CommonUsages.trigger, out trigger);
                if (rightDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion grip)) rightGripRotation = grip;
                else rightGripRotation = Quaternion.identity;
            }
            if (leftDevice.isValid)
                leftDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out leftStick);
            pointerPoseValid = false;
            pointerOrigin = View != null ? View.transform.position : transform.position;
            pointerDirection = View != null ? View.transform.forward : Vector3.forward;
#if ENABLE_INPUT_SYSTEM
            var right = UnityEngine.InputSystem.XR.XRController.rightHand;
            if (right != null && right.isTracked.isPressed)
            {
                var stick = right.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector2Control>("thumbstick");
                if (stick != null && (rightStick.sqrMagnitude < 0.0001f)) rightStick = stick.ReadValue();
                var trig = right.TryGetChildControl<UnityEngine.InputSystem.Controls.AxisControl>("trigger");
                if (trig != null) trigger = Mathf.Max(trigger, trig.ReadValue());
                var pointerPos = right.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector3Control>("pointerPosition");
                var pointerRot = right.TryGetChildControl<UnityEngine.InputSystem.Controls.QuaternionControl>("pointerRotation");
                if (pointerPos != null && pointerRot != null)
                {
                    Quaternion q = pointerRot.ReadValue();
                    if (q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 0.5f)
                    {
                        pointerOrigin = pointerPos.ReadValue();
                        pointerDirection = q * Vector3.forward;
                        pointerPoseValid = true;
                    }
                }
                var gripPos = right.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector3Control>("devicePosition");
                var gripRot = right.TryGetChildControl<UnityEngine.InputSystem.Controls.QuaternionControl>("deviceRotation");
                if (gripRot != null) rightGripRotation = gripRot.ReadValue();
                if (!pointerPoseValid && gripPos != null && gripRot != null && rightTracked)
                {
                    pointerOrigin = gripPos.ReadValue();
                    pointerDirection = rightGripRotation * Vector3.forward;
                }
            }
            var left = UnityEngine.InputSystem.XR.XRController.leftHand;
            if (left != null && left.isTracked.isPressed)
            {
                var stick = left.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector2Control>("thumbstick");
                if (stick != null && leftStick.sqrMagnitude < 0.0001f) leftStick = stick.ReadValue();
            }
#endif
            if (!pointerPoseValid && rightDevice.isValid)
            {
                if (rightDevice.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 rp)) pointerOrigin = rp;
                if (rightDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rq)) pointerDirection = rq * Vector3.forward;
            }
            // Physical controller tilt. Roll (left/right) steers; pitch (forward/back) climbs and descends.
            Vector3 gripForward = rightGripRotation * Vector3.forward;
            Vector3 gripRight = rightGripRotation * Vector3.right;
            controllerTilt = Mathf.Asin(Mathf.Clamp(gripForward.y, -1f, 1f)) * Mathf.Rad2Deg;
            controllerRoll = -Mathf.Asin(Mathf.Clamp(gripRight.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        void ReadButtons()
        {
            bool a = false, b = false, menu = false, stick = false;
            if (rightDevice.isValid)
            {
                a |= rightDevice.TryGetFeatureValue(CommonUsages.primaryButton, out bool pa) && pa;
                b |= rightDevice.TryGetFeatureValue(CommonUsages.secondaryButton, out bool pb) && pb;
                stick |= rightDevice.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out bool ps) && ps;
                menu |= rightDevice.TryGetFeatureValue(CommonUsages.menuButton, out bool prm) && prm;
            }
            if (leftDevice.isValid)
            {
                menu |= leftDevice.TryGetFeatureValue(CommonUsages.menuButton, out bool pm) && pm;
                a |= leftDevice.TryGetFeatureValue(CommonUsages.primaryButton, out bool pal) && pal;
                b |= leftDevice.TryGetFeatureValue(CommonUsages.secondaryButton, out bool pbl) && pbl;
            }
#if ENABLE_INPUT_SYSTEM
            var right = UnityEngine.InputSystem.XR.XRController.rightHand;
            var left = UnityEngine.InputSystem.XR.XRController.leftHand;
            if (right != null)
            {
                var ba = right.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("primaryButton");
                var bb = right.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("secondaryButton");
                var bs = right.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("primary2DAxisClick");
                a |= ba != null && ba.isPressed; b |= bb != null && bb.isPressed; stick |= bs != null && bs.isPressed;
            }
            if (left != null)
            {
                var bm = left.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("menu");
                var ba = left.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("primaryButton");
                var bb = left.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("secondaryButton");
                menu |= bm != null && bm.isPressed; a |= ba != null && ba.isPressed; b |= bb != null && bb.isPressed;
            }
            if (Keyboard.current != null)
            {
                menu |= Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.mKey.wasPressedThisFrame;
                if (!IsVR)
                {
                    float kx = (Keyboard.current.dKey.isPressed ? 1f : 0f) - (Keyboard.current.aKey.isPressed ? 1f : 0f);
                    float ky = (Keyboard.current.wKey.isPressed ? 1f : 0f) - (Keyboard.current.sKey.isPressed ? 1f : 0f);
                    float climb = (Keyboard.current.spaceKey.isPressed ? 1f : 0f) - (Keyboard.current.leftCtrlKey.isPressed ? 1f : 0f);
                    float slide = (Keyboard.current.eKey.isPressed ? 1f : 0f) - (Keyboard.current.qKey.isPressed ? 1f : 0f);
                    // Same layout as the sticks: W/S forward/back and A/D turn (right stick), Space/Ctrl climb and Q/E strafe (left stick).
                    if (Mathf.Abs(kx) > 0.01f || Mathf.Abs(ky) > 0.01f) rightStick = new Vector2(kx, ky);
                    if (Mathf.Abs(slide) > 0.01f || Mathf.Abs(climb) > 0.01f) leftStick = new Vector2(slide, -climb); // the left stick Y is inverted (pull back to climb)
                    a |= Mouse.current != null && Mouse.current.leftButton.isPressed;
                    b |= Mouse.current != null && Mouse.current.rightButton.isPressed;
                }
            }
#endif
            aHeld = a; bHeld = b; menuHeld = menu; stickHeld = stick;
        }

        void Update()
        {
            if (!initialized) return;
            ReadRawTracking();
            ReadButtons();
            if (CurrentState == State.Menu) UpdateMenuTurn();
            UpdatePointerInput();
            ApplyHeadPose();
            float dt = Time.unscaledDeltaTime;
            TrackPerformance(dt);

            if (menuHeld && !menuPressedLast)
            {
                if (CurrentState == State.Playing) { PauseMission(); }
                else if (CurrentState == State.Paused) { ResumeMission(); }
            }
            menuPressedLast = menuHeld;

            switch (CurrentState)
            {
                case State.Menu:
                    UI.UpdatePointer(pointerOrigin, pointerDirection, MenuClick(), true);
                    break;
                case State.Loading:
                    UI.HidePointer();
                    break;
                case State.Playing:
                    UI.HidePointer();
                    if (!IsVR) UpdateMouseLook(dt);
                    UpdateFlight(dt);
                    if (CurrentState != State.Playing) break;
                    UpdateAim(dt);
                    UpdateWeapons(dt);
                    UpdateEnemies(dt);
                    if (CurrentState != State.Playing) break;
                    UpdateProjectiles(dt);
                    if (CurrentState != State.Playing) break;
                    UpdateMissionProgress(dt);
                    if (CurrentState != State.Playing) break;
                    UpdateEffects(dt);
                    break;
                case State.Paused:
                    UI.UpdatePointer(pointerOrigin, pointerDirection, MenuClick(), true);
                    break;
                case State.Complete:
                    UI.UpdatePointer(pointerOrigin, pointerDirection, MenuClick(), true);
                    UpdateAfterMission(dt);
                    break;
                case State.Failed:
                    UI.UpdatePointer(pointerOrigin, pointerDirection, MenuClick(), true);
                    UpdateCrash(dt);
                    break;
            }

            UpdateCameraShake(dt);
            if (Cockpit != null) Cockpit.Tick(dt, throttle);
            World?.Tick(Time.unscaledTime);
            Vfx.Tick(CurrentState == State.Paused ? 0f : dt);
            UI.Tick(dt, Time.unscaledTime);
            Audio.Tick(Mathf.Clamp01(Mathf.Abs(speed) / MaxSpeed), throttle, CurrentState == State.Paused, CurrentState == State.Menu || CurrentState == State.Loading, dt);
            UpdateBurnPoints(dt);
        }

        bool menuPressedLast;
        float perfWindow, perfFrames, perfAccum;
        bool perfFellBack;

        void TrackPerformance(float dt)
        {
            if (CurrentState != State.Playing || perfFellBack) return;
            perfWindow += dt;
            perfAccum += dt;
            perfFrames++;
            if (perfWindow < 5f) return;
            float average = perfAccum / Mathf.Max(1f, perfFrames);
            if (average > 1.3f / 90f && MayhemQuestRefreshRate.Has(72))
            {
                perfFellBack = true;
                MayhemQuestRefreshRate.Request(72);
                Debug.Log("Apache Strike: frame time " + (average * 1000f).ToString("F1") + " ms; falling back to 72 Hz.");
            }
            perfWindow = perfAccum = perfFrames = 0f;
        }

        /// <summary>Snap turn on the right stick while the mission board is shown. The board has no
        /// other use for the stick, so players who cannot physically turn can still rotate.</summary>
        void UpdateMenuTurn()
        {
            if (!IsVR || UI == null) return;
            if (!menuViewRecentred)
            {
                RecenterViewToBoard();
                if (!menuViewRecentred) return;
            }
            float turn = Deadzone(rightStick.x, 0.65f);
            if (Mathf.Abs(turn) < 0.01f)
            {
                menuTurnRearmed = true;
                return;
            }
            if (!menuTurnRearmed) return;
            menuTurnRearmed = false;
            viewYawOffset = WrapYaw(viewYawOffset + (turn > 0f ? 30f : -30f));
            Audio?.Beep(0.05f, turn > 0f ? 1.2f : 0.95f);
        }

        /// <summary>The headset's system recentre rotates the tracking space in one frame. Treat that as
        /// a request to face forward again instead of letting the stored offset flip the pilot round.</summary>
        void NoteHeadRotation()
        {
            Vector3 forward = lastHeadRotation * Vector3.forward;
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            if (!float.IsNaN(lastHeadYaw) && Mathf.Abs(Mathf.DeltaAngle(lastHeadYaw, yaw)) > 45f)
            {
                initialHeadY = lastHeadPosition.y;
                RecenterViewToBoard();
            }
            lastHeadYaw = yaw;
        }

        /// <summary>Turn the tracking space so the pilot is looking at the mission board when it opens.</summary>
        void RecenterViewToBoard()
        {
            if (!IsVR || !headset.isValid) return;
            Vector3 forward = lastHeadRotation * Vector3.forward;
            float headYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            viewYawOffset = WrapYaw(-headYaw);
            headAnchor = lastHeadPosition; headAnchorSet = true;
            menuTurnRearmed = true;
            menuViewRecentred = true;
        }

        static float WrapYaw(float value)
        {
            value %= 360f;
            if (value > 180f) value -= 360f;
            else if (value < -180f) value += 360f;
            return value;
        }

        bool MenuClick()
        {
            bool clicked = trigger > 0.55f && !triggerHeld;
            clicked |= aHeld && !aPressedLast;
            triggerHeld = trigger > 0.55f;
            aPressedLast = aHeld;
#if ENABLE_INPUT_SYSTEM
            if (!IsVR && Mouse.current != null) clicked |= Mouse.current.leftButton.wasPressedThisFrame;
#endif
            return clicked;
        }

        bool aPressedLast;

        void UpdatePointerInput()
        {
            if (UI == null) return;
            if (!IsVR)
            {
                Vector3 origin = View.transform.position;
                Vector3 direction = View.transform.forward;
#if ENABLE_INPUT_SYSTEM
                if (Mouse.current != null && (CurrentState == State.Menu || CurrentState == State.Paused || CurrentState == State.Complete || CurrentState == State.Failed))
                {
                    Ray ray = View.ScreenPointToRay(Mouse.current.position.ReadValue());
                    origin = ray.origin; direction = ray.direction;
                }
#endif
                pointerOrigin = origin; pointerDirection = direction;
            }
            else
            {
                // Controllers report tracking-space pose; the cockpit rig is the world anchor.
                // Apply the same view recentre/snap-turn as the camera so the ray matches what is seen.
                Quaternion viewRotation = Quaternion.Euler(0f, viewYawOffset, 0f);
                Vector3 localOrigin = viewRotation * pointerOrigin;
                Vector3 localDirection = viewRotation * pointerDirection;
                pointerOrigin = Cockpit.Cockpit.TransformPoint(localOrigin);
                pointerDirection = Cockpit.Cockpit.TransformDirection(localDirection);
            }
        }

        void UpdateMouseLook(float dt)
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current == null || Cursor.lockState != CursorLockMode.Locked) return;
            Vector2 delta = Mouse.current.delta.ReadValue();
            lookYaw += delta.x * 0.12f;
            lookPitch = Mathf.Clamp(lookPitch - delta.y * 0.12f, -78f, 78f);
#endif
        }

        void ApplyHeadPose()
        {
            if (View == null || Cockpit == null) return;
            if (IsVR && headset.isValid)
            {
                Quaternion viewRotation = Quaternion.Euler(0f, viewYawOffset, 0f);
                Vector3 lean = viewRotation * (headAnchorSet ? lastHeadPosition - headAnchor : Vector3.zero);
                Vector3 position = new Vector3(Mathf.Clamp(lean.x, -0.3f, 0.3f), 0f, 0.015f + Mathf.Clamp(lean.z, -0.28f, 0.28f));
                // Keep the virtual eye at the cockpit's design height. Without this, sitting down after
                // launch drops the camera into the seat and the side skins block the whole view.
                position.y = Mathf.Clamp(eyeHeight + Mathf.Clamp(lastHeadPosition.y - initialHeadY, -0.15f, 0.15f), 0.85f, 2.15f);
                View.transform.localPosition = position;
                View.transform.localRotation = viewRotation * lastHeadRotation;
            }
            else
            {
                View.transform.localPosition = new Vector3(0f, eyeHeight, 0.015f);
                View.transform.localRotation = Quaternion.Euler(lookPitch, lookYaw, 0f);
            }
        }

        void BeforeRender()
        {
            if (!initialized) return;
            ReadHeadOnly();
            ApplyHeadPose();
            UI?.PlaceSights();
        }

        void ReadHeadOnly()
        {
            headset = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!headset.isValid) return;
            if (headset.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 hp)) lastHeadPosition = hp;
            if (headset.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion hr)) { lastHeadRotation = hr; NoteHeadRotation(); }
        }

        // ---------------------------------------------------------------- camera shake
        void AddShake(float amount) => shake = Mathf.Clamp(shake + amount, 0f, 0.1f);

        void UpdateCameraShake(float dt)
        {
            if (Cockpit == null || Cockpit.CameraShake == null) return;
            float rotor = CurrentState == State.Playing ? 0.0016f + throttle * 0.0018f : 0.0007f;
            shake = Mathf.MoveTowards(shake, 0f, dt * 0.35f);
            float x = (Mathf.PerlinNoise(Time.unscaledTime * 17f, 1.2f) - 0.5f) * (rotor + shake);
            float y = (Mathf.PerlinNoise(2.4f, Time.unscaledTime * 19f) - 0.5f) * (rotor + shake);
            Cockpit.CameraShake.localPosition = new Vector3(x, y, 0f);
            Cockpit.CameraShake.localRotation = Quaternion.Euler(y * 45f, x * 30f, x * 60f);
            if (gunRecoil > 0f)
            {
                gunRecoil = Mathf.MoveTowards(gunRecoil, 0f, dt * 2.2f);
                Cockpit.CameraShake.localPosition += new Vector3(0f, 0f, -gunRecoil * 0.06f);
            }
        }

        // ---------------------------------------------------------------- flight
        void UpdateFlight(float dt)
        {
            // Sticks only, no controller tilt. Left stick: up/down climbs and descends, left/right strafes.
            // Right stick: up/down flies forward and back, left/right turns. Turning is gentle near the
            // centre of the stick so small corrections are easy.
            float speedInput = Deadzone(rightStick.y, 0.12f);
            float turnRaw = Deadzone(rightStick.x, 0.12f);
            float turnInput = turnRaw * Mathf.Lerp(0.6f, 1f, Mathf.Abs(turnRaw));
            float strafeInput = Deadzone(leftStick.x, 0.12f);
            // Flight-stick style: pull the left stick back (down) to climb, push it forward (up) to descend.
            float climbInput = -Deadzone(leftStick.y, 0.12f);

            float targetSpeed = speedInput * MaxSpeed * (speedInput < 0f ? 0.55f : 1f);
            float speedAccel = Mathf.Abs(targetSpeed) > Mathf.Abs(speed) ? 24f : 18f;
            speed = Mathf.MoveTowards(speed, targetSpeed, speedAccel * dt);

            float strafeTarget = strafeInput * MaxStrafe;
            float strafeAccel = Mathf.Abs(strafeTarget) > Mathf.Abs(strafeSpeed) ? 26f : 20f;
            strafeSpeed = Mathf.MoveTowards(strafeSpeed, strafeTarget, strafeAccel * dt);

            float targetYawRate = turnInput * MaxYawRate;
            float yawAccel = Mathf.Abs(targetYawRate) > Mathf.Abs(yawRate) ? 280f : 220f;
            yawRate = Mathf.MoveTowards(yawRate, targetYawRate, yawAccel * dt);
            yaw += yawRate * dt;

            float targetClimb = climbInput * MaxClimb;
            float climbAccel = Mathf.Abs(climbInput) > 0.01f ? 26f : 20f;
            verticalSpeed = Mathf.MoveTowards(verticalSpeed, targetClimb, climbAccel * dt);

            float power = Mathf.Clamp01(Mathf.Abs(speed) / MaxSpeed + Mathf.Abs(climbInput) * 0.2f + Mathf.Abs(strafeSpeed) / MaxStrafe * 0.15f);
            throttle = Mathf.MoveTowards(throttle, power, dt * 0.7f);

            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            Vector3 move = forward * speed * dt + side * strafeSpeed * dt + Vector3.up * verticalSpeed * dt;
            Vector3 before = Cockpit.Root.transform.position;
            Cockpit.Root.transform.position += move;
            currentVelocity = (Cockpit.Root.transform.position - before) / Mathf.Max(0.0001f, dt);

            // Visual bank and pitch make the cockpit feel alive without moving the flight vector.
            float targetPitch = -climbInput * 6f - speed / MaxSpeed * 2.5f;
            float targetRoll = -Mathf.Clamp(yawRate / MaxYawRate, -1f, 1f) * 22f - Mathf.Clamp(strafeSpeed / MaxStrafe, -1f, 1f) * 8f;
            pitchVisual = Mathf.Lerp(pitchVisual, targetPitch, dt * 5f);
            rollVisual = Mathf.Lerp(rollVisual, targetRoll, dt * 6f);
            Cockpit.Root.transform.rotation = Quaternion.Euler(pitchVisual, yaw, rollVisual);

            surfaceHeight = Mathf.Max(0f, Map.Height(Cockpit.Root.transform.position.x, Cockpit.Root.transform.position.z));
            float altitude = Cockpit.Root.transform.position.y - surfaceHeight;
            lowAltitude = altitude < 6f;
            if (altitude < 2.4f) { FailMission("TERRAIN IMPACT", true); return; }
            Vector3 p = Cockpit.Root.transform.position;
            if (p.y > 680f) p.y = 680f;
            Vector2 flat = new Vector2(p.x - Map.enemyCenter.x, p.z - Map.enemyCenter.z);
            if (flat.magnitude > 4600f)
            {
                flat = flat.normalized * 4600f;
                p.x = Map.enemyCenter.x + flat.x; p.z = Map.enemyCenter.z + flat.y;
                if (Time.unscaledTime > nextHudVoice) { UI.ShowWarning("LEAVING AO", new Color(1f, 0.72f, 0.2f), 1.2f); nextHudVoice = Time.unscaledTime + 2f; }
            }
            Cockpit.Root.transform.position = p;
            AvoidTargets();
            missionTime += dt;
            if (health < maxHealth && Time.time - lastDamageTime > 6.5f)
                health = Mathf.MoveTowards(health, maxHealth, dt * 2.4f);
        }

        static float Deadzone(float value, float dead) => Mathf.Abs(value) < dead ? 0f : Mathf.Sign(value) * Mathf.Clamp01((Mathf.Abs(value) - dead) / (1f - dead));

        static float TiltAxis(float current, float baseline, float dead, float range)
        {
            float delta = Mathf.DeltaAngle(baseline, current);
            float magnitude = Mathf.Abs(delta);
            if (magnitude <= dead) return 0f;
            return Mathf.Sign(delta) * Mathf.Clamp01((magnitude - dead) / Mathf.Max(1f, range));
        }

        /// <summary>The aircraft is moved by hand, not by physics: keep the cockpit out of silos and towers so
        /// you cannot strafe sideways and end up inside one.</summary>
        void AvoidTargets()
        {
            if (World == null) return;
            var pos = Cockpit.Root.transform.position;
            foreach (var target in World.AllTargets)
            {
                if (target == null || !target.Alive || target.Collider == null) continue;
                var b = target.Collider.bounds;
                if (pos.y > b.max.y + 3f || pos.y < b.min.y - 1f) continue;
                var centre = b.center; centre.y = pos.y;
                var away = pos - centre; away.y = 0f;
                float reach = Mathf.Max(b.extents.x, b.extents.z) + 4f;
                if (away.sqrMagnitude >= reach * reach) continue;
                var dir = away.sqrMagnitude < .0001f ? Vector3.forward : away.normalized;
                var clear = centre + dir * reach; clear.y = pos.y;
                Cockpit.Root.transform.position = clear;
                speed *= .55f; strafeSpeed = 0f;
                break;
            }
        }

        void UpdateAim(float dt)
        {
            // Weapons are boresighted on the aircraft's nose, so the crosshair stays fixed in the
            // cockpit instead of chasing wherever the pilot looks.
            // Fixed sight: the gun always fires straight along the nose; you aim by flying.
            aimValid = true; aimYaw = aimPitch = 0f;
            if (Cockpit.GunPivot != null) Cockpit.GunPivot.localRotation = Quaternion.identity;
            Vector3 gunForward = Cockpit.GunPivot != null ? Cockpit.GunPivot.forward : Cockpit.Root.transform.forward;
            FindAimHit(Cockpit.GunMuzzle.position, gunForward, 2200f, out gunSightPoint, out _, out _);

            // Rocket seeker: only with rockets selected. Any enemy close to the middle of the sight is picked up
            // automatically and locks within a third of a second; rockets fired then home on it.
            var candidate = rocketMode ? FindLockCandidate() : null;
            if (candidate != lockTarget) { lockTarget = candidate; lockProgress = 0f; }
            if (lockTarget != null && !lockTarget.Alive) { lockTarget = null; lockProgress = 0f; }
            if (lockTarget != null)
            {
                bool onTarget = candidate == lockTarget;
                lockProgress = Mathf.Clamp01(lockProgress + (onTarget ? dt / 0.45f : -dt * 2.5f));
                if (!onTarget && lockProgress <= 0f) lockTarget = null;
            }
            else lockProgress = Mathf.MoveTowards(lockProgress, 0f, dt * 2f);
        }

        /// <summary>The enemy closest to the crosshair, as the pilot sees it: measured from the eye along the sight
        /// line, with the target's own size counted, so only something you can see in or touching the sight locks.
        /// A target already being locked keeps a little more room so the box does not flick between neighbours.</summary>
        ApacheTarget FindLockCandidate()
        {
            if (World == null) return null;
            Vector3 origin = View.transform.position;
            Vector3 direction = (gunSightPoint - origin).normalized;
            ApacheTarget best = null;
            float bestAngle = float.MaxValue;
            for (int i = 0; i < World.AllTargets.Count; i++)
            {
                var target = World.AllTargets[i];
                if (target == null || !target.Alive) continue;
                Vector3 to = target.Centre - origin;
                float distance = to.magnitude;
                if (distance > 1700f || distance < 8f) continue;
                float size = Mathf.Atan(TargetRadius(target) / distance) * Mathf.Rad2Deg;
                float angle = Vector3.Angle(direction, to) - size;
                if (angle > (target == lockTarget ? 4.5f : 3f) || angle >= bestAngle) continue;
                if (!HasLineOfSight(origin, target.Centre)) continue;
                bestAngle = angle;
                best = target;
            }
            return best;
        }

        static float TargetRadius(ApacheTarget target)
        {
            if (target.Collider != null) { var e = target.Collider.bounds.extents; return Mathf.Max(2f, Mathf.Max(e.x, Mathf.Max(e.y, e.z))); }
            return Mathf.Max(2f, target.Height * 0.5f);
        }

        static string LockLabel(ApacheTarget target)
        {
            if (target == null) return "";
            if (target.IsSilo) return "FUEL SILO";
            if (target.IsRadar) return "RADAR";
            switch (target.Kind)
            {
                case ApacheTargetKind.RidgeTower: return "RIDGE TOWER";
                case ApacheTargetKind.AntiAir: return "AA BATTERY";
                case ApacheTargetKind.PerimeterTower: return "GUN TOWER";
                default: return "TARGET";
            }
        }

        void ResetFlight()
        {
            yaw = World != null ? World.SpawnYaw : 0f;
            yawRate = 0f; speed = 0f; strafeSpeed = 0f; throttle = 0f; verticalSpeed = 0f; pitchVisual = rollVisual = 0f; tiltCentred = false; rocketMode = false;
            currentVelocity = Vector3.zero;
            lookYaw = lookPitch = 0f;
            missionTime = 0f;
            tiltBaseline = controllerTilt;
            rollBaseline = controllerRoll;
        }

        void ResetMission()
        {
            health = maxHealth;
            gunAmmo = 1800;
            rockets = 16;
            nextGun = nextRocket = 0f;
            lastDamageTime = -10f;
            lastIncomingShot = -10f;
            rtb = false; radarDown = false; ridgeCleared = false; approachPlayed = false; damageVoicePlayed = false;
            ridgeKills = siloKills = 0;
            crashImpacted = false;
            crashTimer = 0f;
            aimValid = true;
            lockTarget = null;
            lockProgress = 0f;
            ClearCombat();
            burning.Clear();
            UI.ShowRtbMarker(false);
            UI.SetFade(1f);
            Time.timeScale = 1f;
            ApplyHeadPose();
        }

        // ---------------------------------------------------------------- mission / menu flow
        void BuildMenuWorld()
        {
            CleanupWorld();
            Map = ApacheMap.All[0];
            Materials.ApplyMap(Map);
            View.backgroundColor = Map.skyHorizon;
            World = new ApacheWorld();
            World.Build(Materials, Map, transform, true);
            Cockpit.Root.transform.SetPositionAndRotation(World.FriendlyPad, Quaternion.identity);
            Cockpit.Root.transform.rotation = Quaternion.identity;
            Cockpit.SetShellVisible(false);
            menuViewRecentred = false;
            RecenterViewToBoard();
            SetCursor(false);
            UI.ShowMenu();
            UI.SetFade(0f);
            Audio.PlayMenuAmbience();
            CurrentState = State.Menu;
            UI.SetSelectedMap(SelectedMap);
        }

        void CleanupWorld()
        {
            UI?.ClearWorld();
            if (World != null) { World.Dispose(); World = null; }
            ClearCombat();
            burning.Clear();
        }

        void OnSelectMap(int index)
        {
            if (CurrentState != State.Menu && CurrentState != State.Complete && CurrentState != State.Failed) return;
            SelectedMap = Mathf.Clamp(index, 0, ApacheMap.All.Length - 1);
            UI.SetSelectedMap(SelectedMap);
            var map = ApacheMap.All[SelectedMap];
            Audio.StopVoice();
            Audio.PlayVoice(map.briefingResource);
            UI.ShowSubtitle(map.callsign + ": " + map.title + " briefing. " + map.intel, 4.5f);
        }

        void LaunchSelectedMap()
        {
            if (CurrentState != State.Menu) return;
            LaunchMap(SelectedMap);
        }

        void LaunchMap(int index)
        {
            if (launchRoutine != null) StopCoroutine(launchRoutine);
            launchRoutine = StartCoroutine(LaunchRoutine(Mathf.Clamp(index, 0, ApacheMap.All.Length - 1)));
        }

        IEnumerator LaunchRoutine(int index)
        {
            Time.timeScale = 1f;
            CurrentState = State.Loading;
            SelectedMap = index;
            UI.HidePointer();
            UI.SetFade(1f);
            Audio.StopVoice();
            Audio.StopAmbience();
            yield return null;
            CleanupWorld();
            Map = ApacheMap.All[index];
            Materials.ApplyMap(Map);
            View.backgroundColor = Map.fogColor;
            World = new ApacheWorld();
            World.Build(Materials, Map, transform, false);
            UI.SetWorld(World);
            Cockpit.Root.transform.SetPositionAndRotation(World.SpawnPosition, Quaternion.Euler(0f, World.SpawnYaw, 0f));
            Cockpit.SetShellVisible(true);
            ResetMission();
            ResetFlight();
            UI.ShowHud();
            SetCursor(true);
            yield return null;
            // Sit the pilot in the middle of the seat, facing the nose, whichever way they turned at the board.
            initialHeadY = lastHeadPosition.y;
            RecenterViewToBoard();
            CurrentState = State.Playing;
            Audio.PlayMissionAmbience();
            Voice("ApacheAudio/intro", "Overlord: Firestorm One, you have a green light. Go, go, go!", 6f);
            StartCoroutine(ControlsHintRoutine());
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeTo(0f, 1.15f));
            launchRoutine = null;
        }

        IEnumerator FadeTo(float target, float seconds)
        {
            float start = 1f - target;
            // The fade starts from the current alpha if a transition is already running.
            float current = 0f;
            if (UI != null)
            {
                // No getter: infer from a short first frame. Setting the target immediately is acceptable for black.
                current = Mathf.Clamp01(start);
            }
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                UI.SetFade(Mathf.Lerp(1f, target, Mathf.Clamp01(t / seconds)));
                yield return null;
            }
            UI.SetFade(target);
            fadeRoutine = null;
        }

        void PauseMission()
        {
            if (CurrentState != State.Playing) return;
            CurrentState = State.Paused;
            Time.timeScale = 0f;
            Cockpit.SetShellVisible(false);
            UI.HidePointer();
            SetCursor(false);
            if (!IsVR) { lookYaw = lookPitch = 0f; }
            UI.ShowPause(ResumeMission, () => LaunchMap(SelectedMap), ReturnToMenu, ReturnToLobby);
            Audio.StopVoice();
        }

        void ResumeMission()
        {
            if (CurrentState != State.Paused) return;
            CurrentState = State.Playing;
            Time.timeScale = 1f;
            Cockpit.SetShellVisible(true);
            UI.ShowHud();
            UI.HidePointer();
            SetCursor(true);
        }

        void ReturnToMenu()
        {
            if (CurrentState == State.Loading) return;
            if (launchRoutine != null) { StopCoroutine(launchRoutine); launchRoutine = null; }
            if (fadeRoutine != null) { StopCoroutine(fadeRoutine); fadeRoutine = null; }
            Time.timeScale = 1f;
            Audio.StopVoice();
            ResultsShownHide();
            CurrentState = State.Loading;
            UI.SetFade(1f);
            StartCoroutine(ReturnToMenuRoutine());
        }

        IEnumerator ReturnToMenuRoutine()
        {
            yield return null;
            BuildMenuWorld();
            UI.ShowMenu();
            UI.SetFade(0f);
            if (!menuIntroPlayed) StartCoroutine(MenuIntroRoutine());
            CurrentState = State.Menu;
        }

        void ResultsShownHide()
        {
            UI.HidePauseAndResults();
        }

        void ReturnToLobby()
        {
            if (CurrentState == State.Loading) return;
            StartCoroutine(ReturnToLobbyRoutine());
        }

        IEnumerator ReturnToLobbyRoutine()
        {
            CurrentState = State.Loading;
            UI.HidePointer();
            UI.SetFade(1f);
            Time.timeScale = 1f;
            Audio.StopVoice();
            Audio.StopAmbience();
            yield return new WaitForSecondsRealtime(0.55f);
            ApacheStrikeLauncher.ReturnToLobby();
        }

        void SetCursor(bool locked)
        {
            if (IsVR) { Cursor.lockState = CursorLockMode.None; Cursor.visible = false; return; }
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        // ---------------------------------------------------------------- mission resolution
        void CompleteMission()
        {
            if (CurrentState != State.Playing) return;
            CurrentState = State.Complete;
            UI.HidePointer();
            SetCursor(false);
            float best = PlayerPrefs.GetFloat(Map.BestKey, 0f);
            if (best <= 0f || missionTime < best) PlayerPrefs.SetFloat(Map.BestKey, missionTime);
            PlayerPrefs.SetInt(Map.DoneKey, 1);
            PlayerPrefs.Save();
            Audio.StopVoice();
            Voice("ApacheAudio/complete", "Overlord: Firestorm One, mission accomplished. Welcome home.", 5f);
            StartCoroutine(ShowResultsRoutine(true, "MISSION COMPLETE", 1.6f));
        }

        void FailMission(string reason, bool hardCrash = false)
        {
            if (CurrentState != State.Playing) return;
            CurrentState = State.Failed;
            UI.HidePointer();
            SetCursor(false);
            Audio.StopVoice();
            Voice("ApacheAudio/failed", "Firestorm One is going down. Mayday, mayday.", 4f);
            CrashBurst();
            StartCoroutine(ShowResultsRoutine(false, "AIRCRAFT DOWN", 2.6f));
        }

        void CrashBurst()
        {
            if (Cockpit == null) return;
            Vector3 position = Cockpit.Root.transform.position + Vector3.up * 1.2f;
            Vfx.Explosion(position, 9f);
            Audio.Explosion(position, 20f, false);
            AddShake(0.09f);
        }

        IEnumerator ShowResultsRoutine(bool success, string title, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (CurrentState != (success ? State.Complete : State.Failed)) yield break;
            if (!success) CrashBurst();
            if (!IsVR) { lookYaw = lookPitch = 0f; }
            if (Cockpit != null) Cockpit.SetShellVisible(false);
            UI.ShowResults(success, title, ResultsBody(success), success ? (SelectedMap + 1 < ApacheMap.All.Length ? "NEXT MISSION" : "FLY AGAIN") : "RETRY",
                success && SelectedMap + 1 < ApacheMap.All.Length ? (Action)(() => LaunchMap(SelectedMap + 1)) : (Action)(() => LaunchMap(SelectedMap)),
                () => LaunchMap(SelectedMap), ReturnToMenu, ReturnToLobby);
            SetCursor(false);
        }

        string ResultsBody(bool success)
        {
            int ridgeDone = 0, siloDone = 0;
            if (World != null)
            {
                for (int i = 0; i < World.RidgeTowers.Count; i++) if (!World.RidgeTowers[i].Alive) ridgeDone++;
                for (int i = 0; i < World.Silos.Count; i++) if (!World.Silos[i].Alive) siloDone++;
            }
            string result = (success ? "ALL TARGETS DESTROYED" : "AIRFRAME LOST") +
                "\n\nMISSION TIME   " + FormatTime(missionTime) +
                "\nHULL REMAINING " + Mathf.RoundToInt(health / Mathf.Max(1f, maxHealth) * 100f) + "%" +
                "\nRIDGE TOWERS   " + ridgeDone + " / " + (World != null ? World.RidgeTowers.Count : 0) +
                "\nFUEL SILOS     " + siloDone + " / " + (World != null ? World.Silos.Count : 0) +
                "\nRADAR          " + (radarDown ? "DESTROYED" : "ONLINE");
            if (success) result += "\n\nBEST " + FormatTime(PlayerPrefs.GetFloat(Map.BestKey, missionTime)) + "   /   OPERATION COMPLETE";
            return result;
        }

        static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        void UpdateAfterMission(float dt)
        {
            // Keep the rotor turning and the cockpit alive while the results board is up.
            if (speed > 0f) speed = Mathf.MoveTowards(speed, 0f, dt * 12f);
            if (World != null) World.Tick(Time.unscaledTime);
        }

        void UpdateCrash(float dt)
        {
            crashTimer += dt;
            if (Cockpit == null) return;
            if (!crashImpacted)
            {
                Cockpit.Root.transform.position += Vector3.down * (4f + crashTimer * 18f) * dt;
                Cockpit.Root.transform.Rotate(new Vector3(18f, 28f, 35f) * dt, Space.World);
                if (Vfx != null && UnityEngine.Random.value < dt * 24f)
                    Vfx.Smoke(Cockpit.Root.transform.position + Vector3.up * 1.2f, Vector3.up * 2f + UnityEngine.Random.insideUnitSphere, 0.9f, new Color(0.12f, 0.11f, 0.1f, 0.7f), 2f, -0.5f, 0.6f);
                float surface = Mathf.Max(0f, Map.Height(Cockpit.Root.transform.position.x, Cockpit.Root.transform.position.z));
                if (Cockpit.Root.transform.position.y <= surface + 1.2f)
                {
                    crashImpacted = true;
                    CrashBurst();
                }
            }
        }

        void UpdateBurnPoints(float dt)
        {
            for (int i = burning.Count - 1; i >= 0; i--)
            {
                var burn = burning[i];
                burn.Life -= dt;
                burn.NextSmoke -= dt;
                if (burn.Life <= 0f) { burning.RemoveAt(i); continue; }
                if (burn.NextSmoke <= 0f)
                {
                    burn.NextSmoke = 0.12f;
                    Vfx.Smoke(burn.Position + UnityEngine.Random.insideUnitSphere * 2.5f + Vector3.up * 2f, Vector3.up * UnityEngine.Random.Range(1.4f, 4f), UnityEngine.Random.Range(1.2f, 2.8f), new Color(0.16f, 0.14f, 0.12f, 0.65f), UnityEngine.Random.Range(2.5f, 5f), -0.25f, 0.5f);
                    if (UnityEngine.Random.value < 0.4f) Vfx.Glow(burn.Position + Vector3.up * UnityEngine.Random.Range(0.5f, 3f), Vector3.up * 1.5f, UnityEngine.Random.Range(0.4f, 1.4f), new Color(1f, 0.45f, 0.12f, 1f), UnityEngine.Random.Range(0.3f, 0.8f), 0f, 1f);
                }
                burning[i] = burn;
            }
        }

        void UpdateMissionProgress(float dt)
        {
            if (World == null) return;
            if (!approachPlayed)
            {
                float d = Vector3.Distance(Cockpit.Root.transform.position, World.EnemyBaseCentre);
                if (d < 1450f)
                {
                    approachPlayed = true;
                    Voice("ApacheAudio/approach", "Overlord: Firestorm One, approaching the island. Expect flak from the ridge towers.", 5f);
                }
            }
            int ridgeAlive = 0, siloAlive = 0;
            for (int i = 0; i < World.RidgeTowers.Count; i++) if (World.RidgeTowers[i].Alive) ridgeAlive++;
            for (int i = 0; i < World.Silos.Count; i++) if (World.Silos[i].Alive) siloAlive++;
            if (!ridgeCleared && ridgeAlive == 0)
            {
                ridgeCleared = true;
                UI.RevealSilos();
                Voice("ApacheAudio/ridge_clear", "Overlord: ridge defenses suppressed. The pass is clear. Go get those silos.", 5.5f);
            }
            if (!rtb && siloAlive == 0)
            {
                rtb = true;
                UI.ShowRtbMarker(true);
                Voice("ApacheAudio/all_silos", "Overlord: all fuel silos destroyed. Outstanding work, Firestorm One. Return to base.", 5.5f);
            }
            if (rtb)
            {
                float d = Vector3.Distance(Cockpit.Root.transform.position, World.FriendlyPad);
                if (d < 235f) CompleteMission();
            }
            // Damage warning voice, once.
            if (!damageVoicePlayed && health < maxHealth * 0.42f && Time.time - lastDamageTime < 1f)
            {
                damageVoicePlayed = true;
                Voice("ApacheAudio/damage", "Firestorm One, taking hits! Break contact and recover!", 4.5f);
            }
            // Warning beep while under fire.
            if (Time.time - lastIncomingShot < 1.6f && Time.unscaledTime > nextWarningBeep)
            {
                nextWarningBeep = Time.unscaledTime + 1.7f;
                Audio.Alarm();
            }
            UpdateHud();
        }

        void UpdateHud()
        {
            if (World == null) return;
            int ridgeLeft = 0, siloLeft = 0;
            for (int i = 0; i < World.RidgeTowers.Count; i++) if (World.RidgeTowers[i].Alive) ridgeLeft++;
            for (int i = 0; i < World.Silos.Count; i++) if (World.Silos[i].Alive) siloLeft++;
            Vector3 waypoint = Vector3.zero;
            string waypointLabel = "";
            bool waypointActive = false;
            float waypointDistance = 0f;
            if (rtb)
            {
                waypoint = World.FriendlyPad;
                waypointLabel = "RTB";
                waypointActive = true;
            }
            else if (ridgeLeft > 0)
            {
                var target = Nearest(World.RidgeTowers);
                if (target != null) { waypoint = target.Position; waypointLabel = "RIDGE"; waypointActive = true; }
            }
            else if (siloLeft > 0)
            {
                var target = Nearest(World.Silos);
                if (target != null) { waypoint = target.Position; waypointLabel = "FUEL"; waypointActive = true; }
            }
            if (waypointActive) waypointDistance = Vector3.Distance(Cockpit.Root.transform.position, waypoint);
            float heading = (yaw % 360f + 360f) % 360f;
            float altitude = Cockpit.Root.transform.position.y - surfaceHeight;
            bool radarMasked = Mathf.InverseLerp(46f, 8f, altitude) > .55f;
            bool lockAlive = lockTarget != null && lockTarget.Alive;
            UI.UpdateHud(new ApacheHudState
            {
                active = true,
                speed = speed,
                altitude = altitude,
                heading = heading,
                health01 = health / maxHealth,
                throttle = throttle,
                gunAmmo = gunAmmo,
                rockets = rockets,
                rocketMode = rocketMode,
                ridgeLeft = ridgeLeft,
                ridgeTotal = World.RidgeTowers.Count,
                siloLeft = siloLeft,
                siloTotal = World.Silos.Count,
                rtb = rtb,
                radarDown = radarDown,
                aimValid = aimValid,
                aimYaw = aimYaw,
                aimPitch = aimPitch,
                lowAltitude = lowAltitude,
                radarMasked = radarMasked,
                takingFire = Time.time - lastIncomingShot < 1.6f,
                lockActive = lockAlive,
                lockProgress = lockAlive ? lockProgress : 0f,
                locked = lockAlive && lockProgress >= 1f,
                lockDistance = lockAlive ? Vector3.Distance(Cockpit.Root.transform.position, lockTarget.Centre) : 0f,
                lockLabel = lockAlive ? LockLabel(lockTarget) : "",
                sightPoint = gunSightPoint,
                lockPoint = lockAlive ? lockTarget.Centre : Vector3.zero,
                lockRadius = lockAlive ? TargetRadius(lockTarget) : 0f,
                missionTime = missionTime,
                waypoint = waypoint,
                waypointLabel = waypointLabel,
                waypointDistance = waypointDistance,
                waypointActive = waypointActive
            });
        }

        ApacheTarget Nearest(List<ApacheTarget> targets)
        {
            ApacheTarget best = null;
            float bestDistance = float.MaxValue;
            Vector3 position = Cockpit.Root.transform.position;
            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                if (target == null || !target.Alive) continue;
                float d = (target.Position - position).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = target; }
            }
            return best;
        }

        void Voice(string resource, string text, float subtitleSeconds = 4f)
        {
            Audio.StopVoice();
            float length = Audio.PlayVoice(resource);
            if (!string.IsNullOrEmpty(text)) UI.ShowSubtitle(text, Mathf.Max(subtitleSeconds, length));
        }

        void UpdateEffects(float dt)
        {
            if (health < maxHealth * 0.35f && CurrentState == State.Playing)
            {
                if (UnityEngine.Random.value < dt * 18f)
                {
                    Vector3 p = Cockpit.Root.transform.position - Cockpit.Root.transform.forward * 2f + Vector3.up * 1.4f;
                    Vfx.Smoke(p, -Cockpit.Root.transform.forward * 3f + Vector3.up * 1.5f, UnityEngine.Random.Range(0.5f, 1.2f), new Color(0.18f, 0.16f, 0.14f, 0.7f), UnityEngine.Random.Range(1.2f, 2.4f), -0.5f, 0.7f);
                }
            }
        }

        // Implemented in ApacheCombat.cs.
        partial void UpdateWeapons(float dt);
        partial void UpdateEnemies(float dt);
        partial void UpdateProjectiles(float dt);
        partial void ClearCombat();
        partial void HandleTargetKilled(ApacheTarget target, bool byRocket);
        partial void ApplySplashDamage(Vector3 point, float radius, float damage, ApacheTarget ignore);
    }
}
