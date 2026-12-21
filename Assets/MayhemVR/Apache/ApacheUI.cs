using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace MayhemVR
{
    public struct ApacheHudState
    {
        public bool active;
        public float speed;
        public float altitude;
        public float heading;
        public float health01;
        public float throttle;
        public int gunAmmo;
        public int rockets;
        public int ridgeLeft;
        public int ridgeTotal;
        public int siloLeft;
        public int siloTotal;
        public bool rtb;
        public bool radarDown;
        public bool aimValid;
        public float aimYaw;
        public float aimPitch;
        public bool lowAltitude;
        public bool radarMasked;
        public bool takingFire;
        public bool rocketMode;
        public bool lockActive;
        public float lockProgress;
        public bool locked;
        public float lockDistance;
        public string lockLabel;
        public Vector3 sightPoint;   // where the cannon rounds actually land
        public Vector3 lockPoint;    // centre of the target the seeker is on
        public float lockRadius;
        public float missionTime;
        public Vector3 waypoint;
        public string waypointLabel;
        public float waypointDistance;
        public bool waypointActive;
    }

    /// <summary>Cockpit HUD, dashboard MFDs, objective markers, and the holographic mission board.
    /// Built entirely from runtime meshes + uGUI so it needs no authored prefab.</summary>
    public sealed class ApacheUI
    {
        static Font cachedFont;
        public static Material TextMaterial { get; private set; }
        public static Font Font
        {
            get
            {
                if (cachedFont != null) return cachedFont;
                cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (cachedFont == null) cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                if (cachedFont == null) cachedFont = Font.CreateDynamicFontFromOSFont("Arial", 32);
                return cachedFont;
            }
        }

        sealed class Button
        {
            public GameObject Root;
            public BoxCollider Collider;
            public Renderer Glow;
            public TextMesh Label;
            public Action Action;
            public int TileIndex = -1;
            public float BaseScale = 1f;
        }

        sealed class Blip
        {
            public Image Image;
            public ApacheTarget Target;
            public bool Friendly;
        }

        sealed class Marker
        {
            public GameObject Root;
            public TextMesh Text;
            public Renderer Glow;
            public ApacheTarget Target;
            public bool Friendly;
            public Color Colour;
            public float NextLabel;
        }

        ApacheMaterials materials;
        Camera camera;
        Transform cockpit;
        float eyeHeight;
        readonly List<Button> buttons = new List<Button>();
        readonly Dictionary<Collider, Button> buttonLookup = new Dictionary<Collider, Button>();
        readonly List<Button> menuButtons = new List<Button>();
        readonly List<Button> pauseButtons = new List<Button>();
        readonly List<Button> resultButtons = new List<Button>();
        readonly List<Marker> markers = new List<Marker>();
        readonly List<Blip> blips = new List<Blip>();
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        Mesh quadMesh;
        Material panelMaterial, glowMaterial;
        Texture2D placeholderTexture, triangleTexture;
        Sprite circleSprite, triangleSprite, whiteSprite;
        LineRenderer pointerLine;
        Transform pointerDot;
        Material pointerMaterial;
        Button hovered;
        int selectedMap = -1;
        bool silosRevealed, rtbMarker;
        GameObject hudRoot, dashboardRoot, menuRoot, pauseRoot, resultsRoot, markerRoot, reticleRoot;
        Canvas hudCanvas, dashboardCanvas, overlayCanvas, reticleCanvas;
        Image fadeImage, damageImage, healthFill, reticleHorizontal, reticleVertical, reticleDot, waypointArrow;
        Canvas lockCanvas;
        RectTransform lockBox;
        Image lockFill;
        readonly Image[] lockCorners = new Image[8];
        Text lockText;
        ApacheHudState sightState;
        bool sightStateValid;
        Transform menuScanLine;
        Text objectiveText, statusText, flightText, weaponText, warningText, subtitleText, radarText, systemsText, waypointText;
        TextMesh menuTitle, menuSubtitle, selectedTitle, selectedThreat, selectedIntel, selectedBrief, selectedBest, selectedTargets, controlsHint;
        TextMesh pauseTitle, pauseBody, resultTitle, resultBody;
        TextMesh[] menuTileLabels = new TextMesh[5];
        Renderer[] menuTileGlows = new Renderer[5];
        TextMesh[] pauseButtonLabels = new TextMesh[4];
        TextMesh[] resultButtonLabels = new TextMesh[4];
        Action<int> onSelectMap;
        Action onLaunch, onLobby, onResume, onRestart, onMissionSelect;
        Action resultPrimaryAction, resultReplayAction, resultSelectAction, resultLobbyAction;
        public Action ClickSound, HoverSound;
        RectTransform radarRect, waypointRect;
        Image sweep;
        float nextHudRefresh, nextRadarRefresh, nextMarkerRefresh, subtitleUntil, warningUntil, damageFlash, scanY;
        Color warningColour;
        string warningValue = "";
        bool pointerWasActive;

        public void Initialize(ApacheMaterials sharedMaterials, Camera viewCamera, Transform cockpitRoot, float pilotEyeHeight)
        {
            materials = sharedMaterials;
            camera = viewCamera;
            cockpit = cockpitRoot;
            eyeHeight = pilotEyeHeight;
            if (TextMaterial == null && Font.material != null)
            {
                TextMaterial = new Material(Font.material) { name = "Apache TextMesh on top" };
                TextMaterial.renderQueue = 3100;
            }
            quadMesh = ApacheGeometry.Quad("Apache UI quad");
            owned.Add(quadMesh);
            panelMaterial = materials.Panel;
            glowMaterial = new Material(materials.Additive) { name = "Apache UI glow" };
            glowMaterial.SetTexture("_MainTex", materials.White);
            glowMaterial.SetColor("_Color", Color.white);
            owned.Add(panelMaterial); owned.Add(glowMaterial);
            placeholderTexture = MakePlaceholder();
            whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f), 100f);
            circleSprite = materials.CircleSprite;
            triangleTexture = MakeTriangleTexture();
            triangleSprite = Sprite.Create(triangleTexture, new Rect(0, 0, triangleTexture.width, triangleTexture.height), new Vector2(0.5f, 0.5f), 100f);
            owned.Add(triangleTexture); owned.Add(triangleSprite);
            BuildHud();
            BuildDashboard();
            BuildOverlay();
            BuildMenu();
            BuildPausePanel();
            BuildResultsPanel();
            BuildPointer();
            RefreshButtonMap();
            SetSelectedMap(0);
            ShowMenu();
        }

        // ---------------------------------------------------------------- public controls
        public void SetMapCallbacks(Action<int> selectMap, Action launch, Action lobby)
        {
            onSelectMap = selectMap; onLaunch = launch; onLobby = lobby;
        }

        public void SetSelectedMap(int index)
        {
            if (index < 0 || index >= ApacheMap.All.Length) return;
            selectedMap = index;
            var map = ApacheMap.All[index];
            if (menuTitle != null)
            {
                selectedTitle.text = string.Format("{0:00}  {1}", index + 1, map.title);
                selectedTitle.color = map.accent;
                selectedThreat.text = "THREAT " + map.difficulty + "     " + map.callsign;
                selectedThreat.color = new Color(0.78f, 0.88f, 0.92f);
                selectedIntel.text = Wrap(map.intel, 32);
                selectedBrief.text = Wrap(map.briefingText, 48);
                selectedTargets.text = "TARGETS  " + map.siloCount + " FUEL SILOS / " + map.ridgeTowerCount + " RIDGE TOWERS";
                float best = PlayerPrefs.GetFloat(map.BestKey, 0f);
                bool done = PlayerPrefs.GetInt(map.DoneKey, 0) != 0;
                selectedBest.text = done ? "BEST TIME  " + FormatTime(best) + "     COMPLETED" : "BEST TIME  --:--     UNTESTED";
                selectedBest.color = done ? map.accent : new Color(0.6f, 0.68f, 0.7f);
            }
            for (int i = 0; i < menuTileGlows.Length; i++)
                if (menuTileGlows[i] != null) menuTileGlows[i].enabled = i == selectedMap || IsHoveredTile(i);
            RefreshTileLabels();
            RefreshHover();
        }

        public void ShowMenu()
        {
            menuRoot.SetActive(true);
            pauseRoot.SetActive(false);
            resultsRoot.SetActive(false);
            hudRoot.SetActive(false);
            if (reticleRoot != null) reticleRoot.SetActive(false);
            if (markerRoot != null) markerRoot.SetActive(false);
            HidePointer();
            hovered = null;
            RefreshHover();
        }

        public void ShowHud()
        {
            menuRoot.SetActive(false);
            pauseRoot.SetActive(false);
            resultsRoot.SetActive(false);
            hudRoot.SetActive(true);
            if (reticleRoot != null) reticleRoot.SetActive(true);
            if (markerRoot != null) markerRoot.SetActive(true);
            HidePointer();
        }

        public void ShowPause(Action resume, Action restart, Action selectMission, Action lobby)
        {
            onResume = resume; onRestart = restart; onMissionSelect = selectMission; onLobby = lobby;
            menuRoot.SetActive(false); resultsRoot.SetActive(false); pauseRoot.SetActive(true); hudRoot.SetActive(false); if (reticleRoot != null) reticleRoot.SetActive(false);
            hovered = null;
            SetButtonText(pauseButtons, 0, "RESUME", resume);
            SetButtonText(pauseButtons, 1, "RESTART MISSION", restart);
            SetButtonText(pauseButtons, 2, "MISSION SELECT", selectMission);
            SetButtonText(pauseButtons, 3, "RETURN TO LOBBY", lobby);
            pauseTitle.text = "PAUSED";
            pauseBody.text = Wrap("MISSION PAUSED\n\nLEFT STICK  FORWARD / REVERSE\nRIGHT STICK X  TURN\nRIGHT STICK Y  ALTITUDE\nA  CANNON     B  ROCKETS", 32);
            RefreshHover();
        }

        public void ShowResults(bool success, string title, string body, string primaryLabel, Action primary, Action replay, Action selectMission, Action lobby)
        {
            resultPrimaryAction = primary ?? replay; resultReplayAction = replay; resultSelectAction = selectMission; resultLobbyAction = lobby;
            menuRoot.SetActive(false); pauseRoot.SetActive(false); resultsRoot.SetActive(true); hudRoot.SetActive(false); if (reticleRoot != null) reticleRoot.SetActive(false);
            hovered = null;
            resultTitle.text = title;
            resultTitle.color = success ? new Color(0.45f, 1f, 0.72f) : new Color(1f, 0.36f, 0.28f);
            resultBody.text = body;
            SetButtonText(resultButtons, 0, primaryLabel, resultPrimaryAction);
            SetButtonText(resultButtons, 1, "REPLAY MISSION", replay);
            SetButtonText(resultButtons, 2, "MISSION SELECT", selectMission);
            SetButtonText(resultButtons, 3, "RETURN TO LOBBY", lobby);
            RefreshHover();
        }

        public void HidePauseAndResults()
        {
            pauseRoot.SetActive(false);
            resultsRoot.SetActive(false);
        }

        public void SetWorld(ApacheWorld world)
        {
            ClearWorld();
            if (world == null) return;
            markerRoot = new GameObject("Apache objective markers");
            markerRoot.transform.SetParent(world.Root.transform, false);
            if (world.Radar != null) AddMarker(world.Radar, world.Radar.Label, new Color(0.82f, 0.5f, 1f));
            foreach (var tower in world.RidgeTowers) AddMarker(tower, tower.Label, new Color(1f, 0.64f, 0.22f));
            foreach (var silo in world.Silos) AddMarker(silo, silo.Label, new Color(1f, 0.26f, 0.18f));
            AddFriendlyMarker(world.FriendlyPad);
            BuildRadarTargets(world);
            silosRevealed = false;
            rtbMarker = false;
        }

        public void ClearWorld()
        {
            for (int i = 0; i < markers.Count; i++) if (markers[i].Root != null) UnityEngine.Object.Destroy(markers[i].Root);
            markers.Clear();
            for (int i = 0; i < blips.Count; i++) if (blips[i].Image != null) blips[i].Image.gameObject.SetActive(false);
            for (int i = 0; i < blips.Count; i++) blips[i].Target = null;
            markerRoot = null;
        }

        public void RevealSilos() => silosRevealed = true;
        public void ShowRtbMarker(bool show) => rtbMarker = show;

        public void ShowSubtitle(string text, float seconds)
        {
            if (subtitleText == null) return;
            subtitleText.text = text ?? "";
            subtitleUntil = Time.unscaledTime + Mathf.Max(0.5f, seconds);
        }

        public void ShowWarning(string text, Color colour, float seconds)
        {
            warningValue = text ?? "";
            warningColour = colour;
            warningUntil = Time.unscaledTime + seconds;
        }

        public void DamageFlash() => damageFlash = Mathf.Min(0.65f, damageFlash + 0.35f);

        public void SetFade(float alpha)
        {
            if (fadeImage == null) return;
            var c = fadeImage.color; c.a = Mathf.Clamp01(alpha); fadeImage.color = c;
            fadeImage.raycastTarget = false;
        }

        public void HidePointer()
        {
            if (pointerLine != null) pointerLine.enabled = false;
            if (pointerDot != null) pointerDot.gameObject.SetActive(false);
            if (hovered != null) { hovered = null; RefreshHover(); }
        }

        // ---------------------------------------------------------------- pointer / clicks
        readonly RaycastHit[] hitBuffer = new RaycastHit[16];

        public void UpdatePointer(Vector3 origin, Vector3 direction, bool clicked, bool active)
        {
            if (!active)
            {
                if (pointerWasActive) HidePointer();
                pointerWasActive = false;
                return;
            }
            pointerWasActive = true;
            if (pointerLine == null) return;
            pointerLine.enabled = true;
            Button found = null;
            float nearest = float.MaxValue;
            Vector3 end = origin + direction * 2.6f;
            int count = Physics.RaycastNonAlloc(origin, direction, hitBuffer, 3.2f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var hit = hitBuffer[i];
                if (hit.collider == null) continue;
                if (!buttonLookup.TryGetValue(hit.collider, out var candidate)) continue;
                if (!candidate.Root.activeInHierarchy) continue;
                if (hit.distance < nearest) { nearest = hit.distance; found = candidate; end = hit.point; }
            }
            pointerLine.SetPosition(0, origin);
            pointerLine.SetPosition(1, end);
            if (pointerDot != null)
            {
                pointerDot.gameObject.SetActive(true);
                pointerDot.position = end;
                pointerDot.rotation = Quaternion.LookRotation(pointerDot.position - camera.transform.position, camera.transform.up);
            }
            if (found != hovered)
            {
                hovered = found;
                RefreshHover();
                if (hovered != null) HoverSound?.Invoke();
            }
            if (clicked && hovered != null && hovered.Action != null)
            {
                ClickSound?.Invoke();
                var action = hovered.Action;
                hovered = null;
                RefreshHover();
                action();
            }
        }

        void RefreshHover()
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                var b = buttons[i];
                if (b.Root == null) continue;
                bool active = b.Root.activeInHierarchy;
                bool isTile = b.TileIndex >= 0;
                bool glow = active && (b == hovered || isTile && (b.TileIndex == selectedMap));
                if (b.Glow != null) b.Glow.enabled = glow;
                float scale = b.BaseScale;
                if (isTile && b.TileIndex == selectedMap) scale *= 1.07f;
                if (b == hovered) scale *= 1.05f;
                b.Root.transform.localScale = Vector3.one * scale;
                if (b.Label != null)
                {
                    if (isTile) b.Label.color = b.TileIndex == selectedMap ? ApacheMap.All[b.TileIndex].accent : new Color(0.82f, 0.9f, 0.92f);
                    else b.Label.color = b == hovered ? new Color(0.6f, 1f, 1f) : new Color(0.86f, 0.95f, 0.98f);
                }
            }
            for (int i = 0; i < menuTileGlows.Length; i++)
                if (menuTileGlows[i] != null) menuTileGlows[i].enabled = i == selectedMap || IsHoveredTile(i);
        }

        bool IsHoveredTile(int index) => hovered != null && hovered.TileIndex == index;

        void RefreshTileLabels()
        {
            for (int i = 0; i < menuTileLabels.Length; i++)
                if (menuTileLabels[i] != null) menuTileLabels[i].color = i == selectedMap ? ApacheMap.All[i].accent : new Color(0.82f, 0.9f, 0.92f);
        }

        void SetButtonText(List<Button> list, int index, string text, Action action)
        {
            if (index < 0 || index >= list.Count) return;
            var button = list[index];
            if (button.Label != null) button.Label.text = text;
            button.Action = action;
            button.Root.SetActive(action != null);
        }

        // ---------------------------------------------------------------- per-frame
        public void Tick(float dt, float time)
        {
            if (hudRoot != null && hudRoot.activeSelf)
            {
                UpdateSubtitle();
                UpdateDamage();
                UpdateMarkers(time);
                UpdateRadar(time);
                if (sweep != null) sweep.rectTransform.localEulerAngles = new Vector3(0f, 0f, -time * 140f);
            }
            if (menuRoot != null && menuRoot.activeSelf)
            {
                // A slow holographic scan line keeps the board alive without any extra draw calls.
                if (menuScanLine != null)
                {
                    scanY += dt * 0.18f;
                    if (scanY > 0.34f) scanY = -0.34f;
                    menuScanLine.localPosition = new Vector3(0f, scanY, -0.018f);
                }
            }
            if (damageImage != null)
            {
                var c = damageImage.color;
                c.a = Mathf.MoveTowards(c.a, 0f, dt * 1.6f);
                damageImage.color = c;
            }
        }

        void UpdateSubtitle()
        {
            if (subtitleText == null) return;
            float remaining = subtitleUntil - Time.unscaledTime;
            var c = subtitleText.color;
            c.a = remaining > 0f ? Mathf.Clamp01(remaining / 0.35f) : 0f;
            subtitleText.color = c;
        }

        void UpdateDamage() => damageFlash = Mathf.MoveTowards(damageFlash, 0f, Time.unscaledDeltaTime * 1.2f);

        public void UpdateHud(ApacheHudState state)
        {
            if (hudRoot == null) return;
            if (Time.unscaledTime >= nextHudRefresh)
            {
                nextHudRefresh = Time.unscaledTime + 0.09f;
                int ridgeDone = state.ridgeTotal - state.ridgeLeft;
                int siloDone = state.siloTotal - state.siloLeft;
                objectiveText.text = state.rtb
                    ? "RTB  FRIENDLY BASE"
                    : "RIDGE " + ridgeDone + "/" + state.ridgeTotal + "    SILOS " + siloDone + "/" + state.siloTotal + "    RADAR " + (state.radarDown ? "DOWN" : "ON");
                statusText.text = "HULL " + Mathf.RoundToInt(state.health01 * 100f) + "%    " +
                    (state.takingFire ? "AA FIRE" : state.radarMasked ? "RADAR MASKED" : state.ridgeLeft > 0 ? "RIDGE GUNS" : "LOW THREAT") + "    " +
                    FormatTime(state.missionTime);
                flightText.text = "SPD " + Mathf.RoundToInt(Mathf.Abs(state.speed) * 1.94f) + " KT    ALT " + Mathf.RoundToInt(state.altitude) + " M    HDG " + Mathf.RoundToInt(state.heading).ToString("000");
                // The selected weapon (B switches) is shown in brackets.
                weaponText.text = state.rocketMode ? "30MM " + state.gunAmmo + "    [ HYDRA " + state.rockets + " ]" : "[ 30MM " + state.gunAmmo + " ]    HYDRA " + state.rockets;
                if (healthFill != null) healthFill.fillAmount = Mathf.Clamp01(state.health01);
                radarText.text = state.radarDown ? "RADAR\nDESTROYED" : "RADAR\nONLINE";
                systemsText.text = "FIRESTORM ONE\n" +
                    "HULL  " + Mathf.RoundToInt(state.health01 * 100f) + "%\n" +
                    (state.rocketMode ? "  " : "> ") + "30MM  " + state.gunAmmo + "\n" +
                    (state.rocketMode ? "> " : "  ") + "HYDRA " + state.rockets + "\n" +
                    "ALT   " + Mathf.RoundToInt(state.altitude) + "M";
                UpdateWaypoint(state);
            }
            bool invalidAim = !state.aimValid;
            Color reticleColour = invalidAim ? new Color(1f, 0.3f, 0.22f, 0.95f) : new Color(0.55f, 1f, 0.92f, 0.95f);
            if (state.locked) reticleColour = new Color(1f, 0.25f, 0.2f, 0.98f);
            if (reticleHorizontal != null) reticleHorizontal.color = reticleColour;
            if (reticleVertical != null) reticleVertical.color = reticleColour;
            if (reticleDot != null) reticleDot.color = reticleColour;
            sightState = state; sightStateValid = true;
            PlaceSights();
            string warning = warningUntil > Time.unscaledTime ? warningValue : "";
            if (string.IsNullOrEmpty(warning))
            {
                if (state.lowAltitude) { warning = "PULL UP"; warningColour = new Color(1f, 0.32f, 0.2f); }
                else if (state.radarMasked) { warning = "RADAR MASKED"; warningColour = new Color(0.4f, 1f, 0.7f); }
                else if (state.takingFire) { warning = "AA FIRE"; warningColour = new Color(1f, 0.58f, 0.2f); }
            }
            if (warningText != null)
            {
                warningText.text = warning;
                warningText.color = warningColour;
            }
        }

        // One canvas pixel covers this many radians, whatever distance the sight is drawn at.
        const float SightRadiansPerPixel = 0.001f / 0.55f;

        /// <summary>Puts a sight canvas on the line from the eye to a world point, far out in front of the cockpit
        /// (so both eyes focus on it with the scenery) but always short of what it marks. Its scale keeps its size on
        /// screen constant.</summary>
        void PlaceOnLine(Transform canvas, Vector3 eye, Vector3 point)
        {
            Vector3 to = point - eye;
            float distance = to.magnitude;
            Vector3 direction = distance > 0.001f ? to / distance : cockpit.forward;
            float d = Mathf.Clamp(distance * 0.85f, 4f, 45f);
            canvas.position = eye + direction * d;
            canvas.rotation = Quaternion.LookRotation(direction, cockpit.up);
            canvas.localScale = Vector3.one * (d * SightRadiansPerPixel);
        }

        /// <summary>Called right before each frame renders, after the head pose: the crosshair sits exactly over
        /// where the cannon rounds land, and the lock box slides from the crosshair onto the target it locks.</summary>
        public void PlaceSights()
        {
            if (!sightStateValid || reticleCanvas == null || camera == null) return;
            var state = sightState;
            bool shown = reticleRoot.activeSelf;
            Vector3 eye = camera.transform.position;
            if (shown) PlaceOnLine(reticleCanvas.transform, eye, state.sightPoint);
            bool active = shown && state.lockActive;
            if (lockCanvas == null) return;
            if (lockCanvas.gameObject.activeSelf != active) lockCanvas.gameObject.SetActive(active);
            if (!active) return;

            float progress = Mathf.Clamp01(state.lockProgress);
            float slide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 1.8f));
            Vector3 toSight = (state.sightPoint - eye).normalized;
            Vector3 toTarget = state.lockPoint - eye;
            float targetDistance = Mathf.Max(1f, toTarget.magnitude);
            Vector3 direction = Vector3.Slerp(toSight, toTarget / targetDistance, slide);
            PlaceOnLine(lockCanvas.transform, eye, eye + direction * targetDistance);

            float fit = Mathf.Max(30f, Mathf.Atan(state.lockRadius / targetDistance) / SightRadiansPerPixel * 1.25f);
            float half = Mathf.Lerp(110f, fit, slide);
            if (state.locked) half *= 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 16f);
            float arm = Mathf.Clamp(half * 0.55f, 10f, 40f);
            int c = 0;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    var bar = lockCorners[c++].rectTransform;
                    bar.anchoredPosition = new Vector2(sx * (half - arm * 0.5f), sy * half);
                    bar.sizeDelta = new Vector2(arm, 3f);
                    var post = lockCorners[c++].rectTransform;
                    post.anchoredPosition = new Vector2(sx * half, sy * (half - arm * 0.5f));
                    post.sizeDelta = new Vector2(3f, arm);
                }
            lockFill.rectTransform.sizeDelta = new Vector2(half * 2f, half * 2f);
            Color colour = state.locked
                ? new Color(1f, 0.22f, 0.18f, 0.98f)
                : Color.Lerp(new Color(1f, 0.85f, 0.25f, 0.9f), new Color(1f, 0.5f, 0.18f, 0.95f), progress);
            for (int i = 0; i < lockCorners.Length; i++) lockCorners[i].color = colour;
            lockFill.color = new Color(colour.r, colour.g, colour.b, state.locked ? 0.2f + 0.08f * Mathf.Sin(Time.unscaledTime * 16f) : 0.07f * slide);
            lockText.rectTransform.anchoredPosition = new Vector2(0f, -half - 22f);
            lockText.color = colour;
            lockText.text = state.locked
                ? "LOCKED  " + state.lockLabel + "   " + Mathf.RoundToInt(state.lockDistance) + " M"
                : "SEEKING  " + state.lockLabel;
        }

        void UpdateWaypoint(ApacheHudState state)
        {
            if (waypointArrow == null) return;
            bool show = state.waypointActive;
            waypointArrow.gameObject.SetActive(show);
            waypointText.gameObject.SetActive(show);
            if (!show) return;
            Vector3 local = Quaternion.Inverse(camera.transform.rotation) * (state.waypoint - camera.transform.position);
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            waypointArrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, -angle);
            waypointText.text = (state.waypointLabel ?? "OBJECTIVE") + "   " + Mathf.RoundToInt(state.waypointDistance / 10f) * 10 + " M";
        }

        void UpdateMarkers(float time)
        {
            if (markers.Count == 0) return;
            bool canLabel = Time.unscaledTime >= nextMarkerRefresh;
            if (canLabel) nextMarkerRefresh = Time.unscaledTime + 0.14f;
            for (int i = 0; i < markers.Count; i++)
            {
                var marker = markers[i];
                if (marker.Root == null) continue;
                bool visible;
                Vector3 position;
                if (marker.Friendly)
                {
                    visible = rtbMarker;
                    position = markerFriendlyPosition;
                    marker.Root.transform.position = position;
                    float friendlyDistance = Vector3.Distance(camera.transform.position, position);
                    marker.Root.transform.localScale = Vector3.one * Mathf.Clamp(friendlyDistance * 0.3f, 2f, 800f);
                }
                else
                {
                    var target = marker.Target;
                    if (target == null || !target.Alive || target.Root == null) { marker.Root.SetActive(false); continue; }
                    position = target.Centre + Vector3.up * (target.Height * 0.55f + 7f);
                    marker.Root.transform.position = position;
                    float distance = Vector3.Distance(camera.transform.position, position);
                    bool silo = target.Kind == ApacheTargetKind.Silo;
                    bool radar = target.Kind == ApacheTargetKind.Radar;
                    visible = distance < 1900f && (!silo || silosRevealed || distance < 960f) && (!radar || distance < 900f);
                    if (canLabel) marker.Text.text = target.Label + "  " + Mathf.RoundToInt(distance / 10f) * 10 + "m";
                    marker.Root.transform.localScale = Vector3.one * Mathf.Clamp(distance * 0.3f, 2f, 800f);
                }
                marker.Root.SetActive(visible);
                if (!visible) continue;
                marker.Root.transform.rotation = Quaternion.LookRotation(marker.Root.transform.position - camera.transform.position, camera.transform.up);
                if (canLabel && marker.Friendly) marker.Text.text = rtbMarker ? "RTB  FRIENDLY BASE" : "";
            }
        }

        void UpdateRadar(float time)
        {
            if (Time.unscaledTime < nextRadarRefresh) return;
            nextRadarRefresh = Time.unscaledTime + 0.1f;
            if (blips.Count == 0 || radarRect == null) return;
            float yaw = cockpit.eulerAngles.y;
            Quaternion inverse = Quaternion.Euler(0f, -yaw, 0f);
            Vector3 origin = cockpit.position;
            const float range = 1150f;
            const float radius = 68f;
            for (int i = 0; i < blips.Count; i++)
            {
                var blip = blips[i];
                if (blip.Image == null) continue;
                Vector3 world;
                if (blip.Friendly)
                {
                    world = markerFriendlyPosition;
                }
                else
                {
                    var target = blip.Target;
                    if (target == null || !target.Alive) { blip.Image.gameObject.SetActive(false); continue; }
                    world = target.Position;
                }
                Vector3 local = inverse * (world - origin);
                Vector2 flat = new Vector2(local.x, local.z);
                float distance = flat.magnitude;
                if (distance > range)
                {
                    blip.Image.gameObject.SetActive(false);
                    continue;
                }
                blip.Image.gameObject.SetActive(true);
                Vector2 pos = flat / range * radius;
                blip.Image.rectTransform.anchoredPosition = pos;
            }
        }

        Vector3 markerFriendlyPosition;

        // ---------------------------------------------------------------- HUD construction
        Canvas MakeCanvas(string name, Transform parent, Vector3 localPos, float width, float height, int order)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            canvas.sortingOrder = order;
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(width, height);
            go.transform.localScale = Vector3.one * 0.001f;
            go.transform.localPosition = localPos;
            return canvas;
        }

        RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        Image Panel(Transform parent, Vector2 position, Vector2 size, Color colour)
        {
            var rect = Rect(parent, "Panel", position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        Text Label(Transform parent, string name, string value, Vector2 position, Vector2 size, int fontSize, Color colour, TextAnchor alignment)
        {
            var rect = Rect(parent, name, position, size);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = Font;
            text.fontSize = fontSize;
            text.color = colour;
            text.text = value;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = 1.1f;
            text.raycastTarget = false;
            text.supportRichText = false;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(1f, -1f);
            return text;
        }

        Image Icon(Transform parent, Vector2 position, Vector2 size, Color colour, Sprite sprite = null)
        {
            var rect = Rect(parent, "Icon", position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = colour;
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        Image Icon(Transform parent, string name, Vector2 position, Vector2 size, Color colour, Sprite sprite = null)
        {
            var image = Icon(parent, position, size, colour, sprite);
            image.name = name;
            return image;
        }

        void BuildHud()
        {
            hudCanvas = MakeCanvas("Apache HUD", camera.transform, new Vector3(0f, 0f, 0.8f), 900f, 500f, 20);
            hudRoot = hudCanvas.gameObject;
            var parent = hudCanvas.transform;
            // Corner readouts only - no backing panels, so the view stays clear.
            objectiveText = Label(parent, "Objectives", "", new Vector2(-285f, 206f), new Vector2(320f, 26f), 17, new Color(0.7f, 1f, 0.9f, 0.9f), TextAnchor.MiddleLeft);
            statusText = Label(parent, "Status", "", new Vector2(285f, 206f), new Vector2(320f, 26f), 17, new Color(0.92f, 0.95f, 1f, 0.9f), TextAnchor.MiddleRight);
            flightText = Label(parent, "Flight", "", new Vector2(-285f, -208f), new Vector2(320f, 26f), 17, new Color(0.72f, 0.92f, 1f, 0.9f), TextAnchor.MiddleLeft);
            weaponText = Label(parent, "Weapons", "", new Vector2(285f, -208f), new Vector2(320f, 26f), 17, new Color(1f, 0.88f, 0.68f, 0.9f), TextAnchor.MiddleRight);
            warningText = Label(parent, "Warning", "", new Vector2(0f, 150f), new Vector2(520f, 32f), 22, new Color(1f, 0.5f, 0.2f), TextAnchor.MiddleCenter);
            subtitleText = Label(parent, "Subtitle", "", new Vector2(0f, -92f), new Vector2(700f, 40f), 19, new Color(0.9f, 0.96f, 1f, 0f), TextAnchor.MiddleCenter);
            // A thin hull strip at the bottom edge replaces the old centre-screen bar.
            healthFill = Icon(parent, new Vector2(-90f, -238f), new Vector2(180f, 3f), new Color(0.26f, 0.9f, 0.62f, 0.85f), whiteSprite);
            healthFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            healthFill.type = Image.Type.Filled;
            healthFill.fillMethod = Image.FillMethod.Horizontal;
            healthFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            healthFill.fillAmount = 1f;
            waypointRect = Rect(parent, "Waypoint", new Vector2(0f, 218f), new Vector2(300f, 54f));
            waypointArrow = Icon(waypointRect, new Vector2(-106f, 0f), new Vector2(20f, 20f), new Color(0.55f, 1f, 0.85f), triangleSprite);
            waypointText = Label(waypointRect, "Waypoint text", "", new Vector2(12f, 0f), new Vector2(260f, 28f), 18, new Color(0.6f, 1f, 0.9f), TextAnchor.MiddleLeft);
            waypointArrow.gameObject.SetActive(false);
            waypointText.gameObject.SetActive(false);

            // The crosshair is fixed to the airframe, not to the pilot's head.
            reticleCanvas = MakeCanvas("Apache fixed reticle", cockpit, new Vector3(0f, eyeHeight, 0.55f), 900f, 500f, 19);
            reticleRoot = reticleCanvas.gameObject;
            var reticle = reticleCanvas.transform;
            reticleHorizontal = Icon(reticle, new Vector2(0f, 0f), new Vector2(42f, 2f), new Color(0.55f, 1f, 0.92f), whiteSprite);
            reticleVertical = Icon(reticle, new Vector2(0f, 0f), new Vector2(2f, 42f), new Color(0.55f, 1f, 0.92f), whiteSprite);
            reticleDot = Icon(reticle, new Vector2(0f, 0f), new Vector2(6f, 6f), new Color(0.55f, 1f, 0.92f), circleSprite);
            Icon(reticle, new Vector2(-15f, 0f), new Vector2(5f, 2f), new Color(0.55f, 1f, 0.92f), whiteSprite);
            Icon(reticle, new Vector2(15f, 0f), new Vector2(5f, 2f), new Color(0.55f, 1f, 0.92f), whiteSprite);
            // The rocket seeker: a box that slides from the crosshair onto the target it is locking and frames it.
            lockCanvas = MakeCanvas("Apache lock box", cockpit, new Vector3(0f, eyeHeight, 0.55f), 900f, 900f, 21);
            lockBox = Rect(lockCanvas.transform, "Lock box", Vector2.zero, new Vector2(900f, 900f));
            var lockColour = new Color(1f, 0.85f, 0.25f, 0.9f);
            lockFill = Icon(lockBox, Vector2.zero, new Vector2(60f, 60f), new Color(1f, 0.3f, 0.2f, 0f), whiteSprite);
            for (int i = 0; i < lockCorners.Length; i++) lockCorners[i] = Icon(lockBox, Vector2.zero, new Vector2(10f, 3f), lockColour, whiteSprite);
            lockText = Label(lockBox, "Lock text", "", new Vector2(0f, -62f), new Vector2(460f, 26f), 18, lockColour, TextAnchor.MiddleCenter);
            lockCanvas.gameObject.SetActive(false);
        }

        void BuildDashboard()
        {
            dashboardCanvas = MakeCanvas("Apache dashboard MFDs", cockpit, new Vector3(0f, eyeHeight - 0.55f, 0.72f), 700f, 200f, 12);
            dashboardCanvas.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
            dashboardRoot = dashboardCanvas.gameObject;
            var parent = dashboardCanvas.transform;
            Panel(parent, new Vector2(-172f, 0f), new Vector2(304f, 174f), new Color(0.01f, 0.035f, 0.035f, 0.62f));
            Panel(parent, new Vector2(178f, 0f), new Vector2(238f, 174f), new Color(0.01f, 0.035f, 0.035f, 0.62f));
            systemsText = Label(parent, "Systems", "", new Vector2(-172f, 0f), new Vector2(280f, 152f), 22, new Color(0.55f, 1f, 0.76f, 0.8f), TextAnchor.MiddleLeft);
            Label(parent, "Radar title", "TACTICAL", new Vector2(178f, 74f), new Vector2(200f, 22f), 17, new Color(0.55f, 1f, 0.76f, 0.8f), TextAnchor.MiddleCenter);
            radarRect = Rect(parent, "Radar scope", new Vector2(178f, -8f), new Vector2(148f, 148f));
            Icon(radarRect, "Scope background", Vector2.zero, new Vector2(148f, 148f), new Color(0.02f, 0.12f, 0.1f, 0.72f), circleSprite);
            Icon(radarRect, "Scope ring 1", Vector2.zero, new Vector2(100f, 100f), new Color(0.2f, 0.8f, 0.55f, 0.22f), circleSprite);
            Icon(radarRect, "Scope ring 2", Vector2.zero, new Vector2(52f, 52f), new Color(0.2f, 0.8f, 0.55f, 0.22f), circleSprite);
            Icon(radarRect, "Player", Vector2.zero, new Vector2(7f, 7f), new Color(0.8f, 1f, 0.9f), circleSprite);
            sweep = Icon(radarRect, "Sweep", new Vector2(0f, 35f), new Vector2(2f, 70f), new Color(0.3f, 1f, 0.65f, 0.4f), whiteSprite);
            sweep.rectTransform.pivot = new Vector2(0.5f, 0f);
            radarText = Label(parent, "Radar state", "", new Vector2(178f, -78f), new Vector2(200f, 24f), 15, new Color(0.5f, 0.9f, 0.7f), TextAnchor.MiddleCenter);
            for (int i = 0; i < 32; i++)
            {
                var blip = new Blip { Image = Icon(radarRect, "Blip " + i, Vector2.zero, new Vector2(7f, 7f), Color.red, circleSprite) };
                blip.Image.gameObject.SetActive(false);
                blips.Add(blip);
            }
        }

        void BuildOverlay()
        {
            overlayCanvas = MakeCanvas("Apache fade", camera.transform, new Vector3(0f, 0f, 0.46f), 2400f, 1400f, 30);
            var parent = overlayCanvas.transform;
            damageImage = Icon(parent, Vector2.zero, new Vector2(2400f, 1400f), new Color(0.75f, 0.02f, 0.02f, 0f));
            fadeImage = Icon(parent, Vector2.zero, new Vector2(2400f, 1400f), new Color(0f, 0f, 0f, 0f));
        }

        // ---------------------------------------------------------------- menu construction
        void BuildMenu()
        {
            menuRoot = new GameObject("Apache mission board");
            menuRoot.transform.SetParent(cockpit, false);
            menuRoot.transform.localPosition = new Vector3(0f, eyeHeight + 0.02f, 1.3f);
            var parent = menuRoot.transform;
            MakeQuad(parent, "Board", panelMaterial, new Vector2(1.5f, 0.83f), new Vector3(0f, 0f, 0.02f));
            AddBorder(parent, 1.5f, 0.83f);
            menuTitle = WorldLabel(parent, "Title", "APACHE STRIKE", new Vector3(0f, 0.355f, -0.021f), 0.0105f, new Color(0.92f, 1f, 0.96f), TextAnchor.MiddleCenter);
            menuSubtitle = WorldLabel(parent, "Subtitle", "OPERATION IRON TALON   /   SELECT AREA OF OPERATIONS", new Vector3(0f, 0.296f, -0.021f), 0.0043f, new Color(0.55f, 0.95f, 0.86f), TextAnchor.MiddleCenter);
            for (int i = 0; i < 5; i++)
            {
                int index = i;
                float x = -0.52f + i * 0.26f;
                var tileRoot = new GameObject("Map tile " + i);
                tileRoot.transform.SetParent(parent, false);
                tileRoot.transform.localPosition = new Vector3(x, 0.18f, 0f);
                var glow = MakeQuad(tileRoot.transform, "Selected glow", glowMaterial, new Vector2(0.245f, 0.148f), new Vector3(0f, 0f, -0.006f));
                var tileColour = ApacheMap.All[i].accent;
                var glowBlock = new MaterialPropertyBlock();
                glowBlock.SetColor("_Color", new Color(tileColour.r, tileColour.g, tileColour.b, 0.28f));
                glow.GetComponent<Renderer>().SetPropertyBlock(glowBlock);
                glow.GetComponent<Renderer>().enabled = false;
                menuTileGlows[i] = glow.GetComponent<Renderer>();
                var frame = MakeQuad(tileRoot.transform, "Frame", panelMaterial, new Vector2(0.23f, 0.137f), new Vector3(0f, 0f, 0.003f));
                frame.GetComponent<Renderer>().sharedMaterial = panelMaterial;
                var preview = MakeQuad(tileRoot.transform, "Preview", MapMaterial(ApacheMap.All[i]), new Vector2(0.22f, 0.125f), new Vector3(0f, 0f, 0f));
                preview.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                string shortTitle = ApacheMap.All[i].title.Split(' ')[0];
                menuTileLabels[i] = WorldLabel(tileRoot.transform, "Tile label", string.Format("{0:00}  {1}", i + 1, shortTitle), new Vector3(0f, -0.083f, -0.012f), 0.0038f, new Color(0.9f, 0.97f, 0.98f), TextAnchor.MiddleCenter);
                var collider = tileRoot.AddComponent<BoxCollider>();
                collider.center = new Vector3(0f, -0.015f, -0.005f);
                collider.size = new Vector3(0.25f, 0.19f, 0.05f);
                var button = new Button { Root = tileRoot, Collider = collider, Glow = menuTileGlows[i], Label = menuTileLabels[i], TileIndex = i, BaseScale = 1f };
                button.Action = () => { onSelectMap?.Invoke(index); SetSelectedMap(index); };
                buttons.Add(button);
                menuButtons.Add(button);
            }
            selectedTitle = WorldLabel(parent, "Selected title", "", new Vector3(-0.66f, 0.03f, -0.02f), 0.0052f, Color.white, TextAnchor.UpperLeft);
            selectedThreat = WorldLabel(parent, "Selected threat", "", new Vector3(-0.66f, -0.014f, -0.02f), 0.0032f, new Color(0.7f, 0.9f, 0.9f), TextAnchor.UpperLeft);
            selectedTargets = WorldLabel(parent, "Selected targets", "", new Vector3(0.27f, 0.018f, -0.02f), 0.0032f, new Color(0.9f, 0.78f, 0.58f), TextAnchor.UpperLeft);
            selectedBest = WorldLabel(parent, "Selected best", "", new Vector3(0.27f, -0.028f, -0.02f), 0.0030f, new Color(0.6f, 0.68f, 0.7f), TextAnchor.UpperLeft);
            selectedBrief = WorldLabel(parent, "Selected brief", "", new Vector3(-0.66f, -0.055f, -0.02f), 0.0036f, new Color(0.9f, 0.96f, 0.94f), TextAnchor.UpperLeft);
            selectedIntel = WorldLabel(parent, "Selected intel", "", new Vector3(0.27f, -0.095f, -0.02f), 0.0030f, new Color(0.6f, 0.84f, 0.8f), TextAnchor.UpperLeft);
            controlsHint = WorldLabel(parent, "Controls hint", "CONTROLS\nLEFT STICK  FWD / REVERSE\nRIGHT X  TURN   RIGHT Y  ALT\nA  GUN     B  ROCKETS\nMENU  PAUSE     MENU STICK L/R  SNAP TURN", new Vector3(0.27f, -0.168f, -0.02f), 0.0025f, new Color(0.6f, 0.76f, 0.78f), TextAnchor.UpperLeft);
            MakeQuad(parent, "Briefing backing", panelMaterial, new Vector2(0.90f, 0.29f), new Vector3(-0.29f, -0.155f, -0.003f));
            var launch = MakeBoardButton(parent, "Launch", "LAUNCH MISSION", new Vector3(0.44f, -0.33f, -0.012f), () => onLaunch?.Invoke(), 0.36f, 0.09f);
            var lobby = MakeBoardButton(parent, "Lobby", "RETURN TO LOBBY", new Vector3(-0.44f, -0.33f, -0.012f), () => onLobby?.Invoke(), 0.36f, 0.09f);
            menuButtons.Add(launch); menuButtons.Add(lobby);
            var scan = MakeQuad(parent, "Scan line", glowMaterial, new Vector2(1.4f, 0.0035f), new Vector3(0f, 0f, -0.018f));
            scan.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            menuScanLine = scan.transform;
        }

        Material MapMaterial(ApacheMap map)
        {
            var texture = Resources.Load<Texture2D>("ApacheMaps/" + map.id);
            if (texture == null) texture = placeholderTexture;
            var material = materials.Textured(texture, "Apache map preview " + map.id);
            owned.Add(material);
            return material;
        }

        void AddBorder(Transform parent, float width, float height)
        {
            MakeQuad(parent, "Top border", glowMaterial, new Vector2(width, 0.006f), new Vector3(0f, height * 0.5f, -0.003f));
            MakeQuad(parent, "Bottom border", glowMaterial, new Vector2(width, 0.006f), new Vector3(0f, -height * 0.5f, -0.003f));
            MakeQuad(parent, "Left border", glowMaterial, new Vector2(0.006f, height), new Vector3(-width * 0.5f, 0f, -0.003f));
            MakeQuad(parent, "Right border", glowMaterial, new Vector2(0.006f, height), new Vector3(width * 0.5f, 0f, -0.003f));
        }

        GameObject MakeQuad(Transform parent, string name, Material material, Vector2 size, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            return go;
        }

        TextMesh WorldLabel(Transform parent, string name, string text, Vector3 position, float size, Color colour, TextAnchor anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = Font;
            mesh.fontSize = 64;
            mesh.characterSize = size;
            mesh.anchor = anchor;
            mesh.alignment = anchor == TextAnchor.UpperLeft ? TextAlignment.Left : TextAlignment.Center;
            mesh.color = colour;
            mesh.lineSpacing = 1.12f;
            mesh.richText = false;
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = TextMaterial != null ? TextMaterial : Font.material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return mesh;
        }

        Button MakeBoardButton(Transform parent, string name, string caption, Vector3 position, Action action, float width, float height)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            var glow = MakeQuad(root.transform, "Glow", glowMaterial, new Vector2(width + 0.02f, height + 0.02f), new Vector3(0f, 0f, 0.004f));
            glow.GetComponent<Renderer>().enabled = false;
            MakeQuad(root.transform, "Body", panelMaterial, new Vector2(width, height), Vector3.zero);
            var label = WorldLabel(root.transform, "Label", caption, new Vector3(0f, 0f, -0.012f), 0.0048f, new Color(0.86f, 0.95f, 0.98f), TextAnchor.MiddleCenter);
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(width, height, 0.05f);
            var button = new Button { Root = root, Collider = collider, Glow = glow.GetComponent<Renderer>(), Label = label, BaseScale = 1f, Action = action };
            buttons.Add(button);
            return button;
        }

        // ---------------------------------------------------------------- pause / results
        GameObject MakePanel(string name, out TextMesh title, out TextMesh body, out List<Button> list)
        {
            var root = new GameObject(name);
            root.transform.SetParent(cockpit, false);
            root.transform.localPosition = new Vector3(0f, eyeHeight + 0.02f, 1.3f);
            var parent = root.transform;
            MakeQuad(parent, "Board", panelMaterial, new Vector2(1.26f, 0.74f), new Vector3(0f, 0f, 0.02f));
            AddBorder(parent, 1.26f, 0.74f);
            title = WorldLabel(parent, "Title", "", new Vector3(0f, 0.29f, -0.02f), 0.010f, Color.white, TextAnchor.MiddleCenter);
            body = WorldLabel(parent, "Body", "", new Vector3(-0.55f, 0.13f, -0.02f), 0.0025f, new Color(0.82f, 0.9f, 0.92f), TextAnchor.UpperLeft);
            list = new List<Button>();
            float[] xs = { -0.29f, 0.29f, -0.29f, 0.29f };
            float[] ys = { -0.20f, -0.20f, -0.31f, -0.31f };
            for (int i = 0; i < 4; i++)
            {
                var button = MakeBoardButton(parent, "Button " + i, "", new Vector3(xs[i], ys[i], -0.012f), null, 0.46f, 0.085f);
                list.Add(button);
            }
            root.SetActive(false);
            return root;
        }

        void BuildPausePanel()
        {
            pauseRoot = MakePanel("Apache pause board", out pauseTitle, out pauseBody, out var list);
            pauseButtons.AddRange(list);
            pauseRoot.SetActive(false);
        }

        void BuildResultsPanel()
        {
            resultsRoot = MakePanel("Apache results board", out resultTitle, out resultBody, out var list);
            resultButtons.AddRange(list);
            resultsRoot.SetActive(false);
        }

        // ---------------------------------------------------------------- pointer
        void BuildPointer()
        {
            pointerMaterial = new Material(materials.Additive) { name = "Apache pointer material" };
            pointerMaterial.SetTexture("_MainTex", materials.White);
            pointerMaterial.SetColor("_Color", new Color(0.35f, 1f, 0.95f, 1f));
            owned.Add(pointerMaterial);
            var go = new GameObject("Apache UI pointer");
            go.transform.SetParent(cockpit, false);
            pointerLine = go.AddComponent<LineRenderer>();
            pointerLine.sharedMaterial = pointerMaterial;
            pointerLine.positionCount = 2;
            pointerLine.widthMultiplier = 0.005f;
            pointerLine.numCapVertices = 2;
            pointerLine.shadowCastingMode = ShadowCastingMode.Off;
            pointerLine.receiveShadows = false;
            pointerLine.enabled = false;
            var dot = new GameObject("Pointer dot");
            dot.transform.SetParent(cockpit, false);
            dot.transform.localScale = Vector3.one * 0.022f;
            dot.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            var renderer = dot.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.Additive;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            pointerDot = dot.transform;
            dot.SetActive(false);
        }

        void RefreshButtonMap()
        {
            buttonLookup.Clear();
            for (int i = 0; i < buttons.Count; i++)
                if (buttons[i].Collider != null) buttonLookup[buttons[i].Collider] = buttons[i];
        }

        // ---------------------------------------------------------------- markers / radar
        void AddMarker(ApacheTarget target, string label, Color colour)
        {
            if (target == null || target.Root == null) return;
            var root = new GameObject("Marker " + label);
            root.transform.SetParent(markerRoot.transform, false);
            root.transform.position = target.Centre + Vector3.up * (target.Height * 0.55f + 7f);
            var glow = MakeQuad(root.transform, "Diamond", materials.Additive, new Vector2(0.022f, 0.022f), Vector3.zero);
            glow.GetComponent<Renderer>().sharedMaterial = materials.Additive;
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", new Color(colour.r, colour.g, colour.b, 0.95f));
            glow.GetComponent<Renderer>().SetPropertyBlock(block);
            var text = WorldLabel(root.transform, "Label", label, new Vector3(0f, 0.018f, 0f), 0.003f, colour, TextAnchor.MiddleCenter);
            markers.Add(new Marker { Root = root, Text = text, Glow = glow.GetComponent<Renderer>(), Target = target, Colour = colour, NextLabel = 0f });
        }

        void AddFriendlyMarker(Vector3 pad)
        {
            markerFriendlyPosition = pad + Vector3.up * 12f;
            var root = new GameObject("Marker RTB");
            root.transform.SetParent(markerRoot.transform, false);
            root.transform.position = markerFriendlyPosition;
            var glow = MakeQuad(root.transform, "Diamond", materials.Additive, new Vector2(0.022f, 0.022f), Vector3.zero);
            glow.GetComponent<Renderer>().sharedMaterial = materials.Additive;
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", new Color(0.3f, 1f, 0.5f, 0.95f));
            glow.GetComponent<Renderer>().SetPropertyBlock(block);
            var text = WorldLabel(root.transform, "Label", "RTB  FRIENDLY BASE", new Vector3(0f, 0.018f, 0f), 0.003f, new Color(0.35f, 1f, 0.55f), TextAnchor.MiddleCenter);
            markers.Add(new Marker { Root = root, Text = text, Glow = glow.GetComponent<Renderer>(), Friendly = true, Colour = new Color(0.35f, 1f, 0.55f), NextLabel = 0f });
            root.SetActive(false);
        }

        void BuildRadarTargets(ApacheWorld world)
        {
            int index = 0;
            foreach (var target in world.AllTargets)
            {
                if (index >= blips.Count) break;
                blips[index].Target = target;
                blips[index].Friendly = false;
                blips[index].Image.color = BlipColour(target.Kind);
                blips[index].Image.gameObject.SetActive(true);
                index++;
            }
            if (index < blips.Count)
            {
                blips[index].Friendly = true;
                blips[index].Target = null;
                blips[index].Image.color = new Color(0.35f, 1f, 0.5f, 0.95f);
                blips[index].Image.gameObject.SetActive(true);
                index++;
            }
            for (int i = index; i < blips.Count; i++) { blips[i].Target = null; blips[i].Image.gameObject.SetActive(false); }
        }

        static Color BlipColour(ApacheTargetKind kind)
        {
            switch (kind)
            {
                case ApacheTargetKind.Silo: return new Color(1f, 0.24f, 0.18f, 0.95f);
                case ApacheTargetKind.RidgeTower: return new Color(1f, 0.62f, 0.22f, 0.95f);
                case ApacheTargetKind.PerimeterTower: return new Color(1f, 0.45f, 0.28f, 0.8f);
                case ApacheTargetKind.AntiAir: return new Color(1f, 0.3f, 0.2f, 0.9f);
                case ApacheTargetKind.Radar: return new Color(0.8f, 0.5f, 1f, 0.95f);
                default: return Color.white;
            }
        }

        // ---------------------------------------------------------------- helpers
        static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        static string Wrap(string text, int width)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var words = text.Split(' ');
            var builder = new System.Text.StringBuilder(text.Length + 8);
            int line = 0;
            for (int i = 0; i < words.Length; i++)
            {
                int length = words[i].Length;
                if (line > 0 && line + 1 + length > width) { builder.Append('\n'); line = 0; }
                else if (line > 0) { builder.Append(' '); line++; }
                builder.Append(words[i]);
                line += length;
            }
            return builder.ToString();
        }

        Texture2D MakePlaceholder()
        {
            var texture = new Texture2D(128, 72, TextureFormat.RGBA32, false) { name = "Apache map placeholder" };
            var pixels = new Color32[128 * 72];
            for (int y = 0; y < 72; y++)
            for (int x = 0; x < 128; x++)
            {
                float t = y / 71f;
                pixels[y * 128 + x] = Color32.Lerp(new Color(0.05f, 0.18f, 0.26f), new Color(0.2f, 0.42f, 0.38f), t);
            }
            texture.SetPixels32(pixels); texture.Apply(false, false);
            owned.Add(texture);
            return texture;
        }

        Texture2D MakeTriangleTexture()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Apache arrow" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                float edge = -0.88f + (ny + 1f) * 0.55f;
                float alpha = ny > -0.75f && Mathf.Abs(nx) < edge ? 1f : 0f;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
            }
            texture.SetPixels32(pixels); texture.Apply(false, false);
            return texture;
        }

        public void Dispose()
        {
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) UnityEngine.Object.Destroy(owned[i]);
            owned.Clear();
        }
    }
}
