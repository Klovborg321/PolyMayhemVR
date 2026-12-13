using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.SceneManagement;
using CommonUsages = UnityEngine.XR.CommonUsages;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MayhemVR
{
    public enum WeaponKind { Pulse, Scatter, Rail, Sniper, Paint, Rocket, Grenade, Mine }

    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormPlayer")]
    public sealed partial class MayhemPlayer : MonoBehaviour
    {
        public Transform View => view;
        public bool IsVR { get; private set; }
        public Vector3 BodyPosition => view.position - Vector3.up * .45f;
        public bool RestartPressed { get; private set; }
        public bool ShootingEnabled { get; set; } = true;
        [SerializeField,Range(30,180)] float turnDegreesPerSecond=90f;
        public bool InputBlocked {get;set;}
        public bool MenuLocomotion {get;set;}
        public bool LocomotionBlocked=>InputBlocked&&!MenuLocomotion;
        public bool PracticeMode {get;set;}
        public event Action<Vector3,Vector3,WeaponKind> ExplosiveReleased;
        public bool LocalDamageEnabled {get;set;}=true;
        public event Action<Vector3,Vector3,WeaponKind> ShotFired;
        /// <summary>A shot traced without damage (co-op client): what it touched, for the host to check and apply.</summary>
        public event Action<Vector3,Vector3,WeaponKind,MayhemBallistics.ShotResult> ShotTraced;
        public event Action<Vector3,Vector3,WeaponKind,bool> ShotResolved;
        public bool RestrictMovementToBounds {get;set;}
        [SerializeField] float movementSpeed=12f;
        [SerializeField,Min(0)] float hoverHeight=.65f;
        public bool SelectorMode {get;private set;}
        public Transform RightSelector => right.Root;
        public Transform LeftSelector=>left.Root;
        bool paddleMode;
        public void SetPaddleMode(bool enabled)
        {
            if(paddleMode==enabled)return;paddleMode=enabled;
            if(enabled){foreach(var bolt in bolts)if(bolt!=null)bolt.Visual.gameObject.SetActive(false);foreach(var beam in networkBeams.Values){beam.Until=0;beam.Line.enabled=false;}}
            if(left!=null)BuildWeapon(left);if(right!=null)BuildWeapon(right);
            foreach(var peer in peers.Values){var saved=equipped;equipped=peer.Weapon;BuildWeapon(peer.Left);BuildWeapon(peer.Right);equipped=saved;}
        }
        public void SetSelectorMode(bool enabled)
        {
            SelectorMode=enabled;
            if(right==null)return;
            if(enabled){CancelBeam(left);CancelBeam(right);}
            right.Model.gameObject.SetActive(!enabled);
            if(enabled) { right.Beam.enabled=false;right.Flash.SetActive(false); }
        }
        public Transform LeftAim => left.Muzzle;
        public Transform RightAim => right.Muzzle;
        public Bounds MovementBounds {get;set;}=new Bounds(new Vector3(0,0,-2),new Vector3(20,0,20));
        public event Action<int> WeaponRequested;
        public string LaserStatus
        {
            get{if(right==null)return "ready";if(right.Laser.Active(Time.time)||(IsVR&&left.Laser.Active(Time.time)))return "firing";float ready=IsVR?Mathf.Min(left.Laser.ReadyAt,right.Laser.ReadyAt):right.Laser.ReadyAt;return ready>Time.time?"recharge "+Mathf.CeilToInt(ready-Time.time)+"s":"ready";}
        }
        public string WeaponName => MayhemRules.WeaponName(equipped);
        public ulong ShooterId {get;set;}
        public Func<WeaponKind,bool> AuthorizeShot;
        public bool MovementEnabled {get;set;}=true;
        public float NormalMovementSpeed=>movementSpeed;
        public WeaponKind EquippedWeapon
        {
            get => equipped;
            set
            {
                if (equipped == value) return;
                equipped = value;
                if (left != null) BuildWeapon(left);
                if (right != null) BuildWeapon(right);
            }
        }
        sealed class Hand
        {
            public Transform Root, Model, Muzzle;
            public LineRenderer Beam;
            public GameObject Flash;
            public bool ThrowHeld;
            public float NextShot, TraceUntil, Recoil,NextLaserTick;
            public readonly MayhemLaserCycle Laser=new MayhemLaserCycle();
            public Transform ChargeMeter;public Camera ScopeCamera;public RenderTexture ScopeTexture;public TextMesh ScopeLabel;public Material ScopeSurface;public int ShownZoom;
            // Where the physical controller is, before any magnetic lock (e.g. on the race wheel) moves the visible hand.
            // Kept in the rig's local space: the rig may be moved after tracking (the race driver snaps it into the car),
            // so world positions captured while tracking would be a frame behind.
            public Vector3 TrackedLocalPosition;public Quaternion TrackedLocalRotation=Quaternion.identity;
        }
        sealed class Bolt
        {
            public Transform Visual;
            public Renderer Renderer;
            public Vector3 Start, End;
            public float Distance, Travelled,Speed;
        }
        readonly Bolt[] bolts = new Bolt[32];
        int nextBolt;
        Mesh barrelMesh;
        static readonly Vector3 SpawnPosition = new Vector3(0, 0, -12);
        readonly List<Material> materials = new List<Material>();
        readonly List<XRInputSubsystem> inputSubsystems = new List<XRInputSubsystem>();
        readonly HashSet<MayhemSegment> railHits = new HashSet<MayhemSegment>();
        readonly MayhemSniperZoom sniperZoom=new MayhemSniperZoom();
        readonly MayhemFlightMotor flightMotor=new MayhemFlightMotor();CapsuleCollider flightProbe;
        void MoveThroughCity(Vector3 delta)
        {
            if(groundedOnly&&!groundGravityMove)delta=GroundDelta(delta);
            if(delta.sqrMagnitude<.0000001f)return;
            if(flightProbe==null)
            {
                var probe=new GameObject("Flight collision probe");probe.layer=2;probe.transform.SetParent(transform,false);
                flightProbe=probe.AddComponent<CapsuleCollider>();flightProbe.radius=.18f;flightProbe.isTrigger=true;flightProbe.enabled=true;
            }
            var bottom=new Vector3(view.position.x,transform.position.y+.3f,view.position.z);
            var top=new Vector3(bottom.x,Mathf.Max(bottom.y+.3f,view.position.y-.15f),bottom.z);
            var center=(bottom+top)*.5f;float height=top.y-bottom.y+flightProbe.radius*2;
            Physics.SyncTransforms();transform.position+=flightMotor.Move(gameObject.scene.GetPhysicsScene(),flightProbe,center,height,delta,transform);
            var position=transform.position;if(!groundedOnly)position.y=Mathf.Max(stageFloorHeight+hoverHeight,position.y);transform.position=position;
        }
        MayhemSwarm swarm;
        Action<Vector3, bool> shotCallback;
        Transform view, torso;
        Hand left, right;
        Material dark, metal, glove, cyan, amber, violet, beamMaterial;
        WeaponKind equipped;
        float pitch, yaw,stageFloorHeight;
        bool leftStickClickHeld, rightStickClickHeld, secondaryHeld, primaryHeld, floorOrigin, initialized;

        public void Initialize(MayhemSwarm targetSwarm, Action<Vector3, bool> onShot)
        {
            if (initialized) return;
            initialized = true;
            swarm = targetSwarm;
            shotCallback = onShot;
            dark = MakeMaterial("Armor", new Color(.035f, .055f, .085f), false);
            metal = MakeMaterial("Gun metal", new Color(.17f, .23f, .29f), false);
            glove = MakeMaterial("Gloves", new Color(.07f, .12f, .16f), false);
            cyan = MakeMaterial("Pulse cyan", new Color(.06f, .95f, 1f), true);
            amber = MakeMaterial("Scatter amber", new Color(1f, .54f, .08f), true);
            violet = MakeMaterial("Rail violet", new Color(.7f, .3f, 1f), true);
            beamMaterial = MakeMaterial("Shot beam", Color.white, true);
            var cameraObject = new GameObject("Player View");
            cameraObject.transform.SetParent(transform, false);
            view = cameraObject.transform;
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 160f;
            camera.fieldOfView = 78;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.075f, .10f, .16f);
            cameraObject.AddComponent<AudioListener>();
            torso = new GameObject("Player Armor").transform;
            torso.SetParent(transform, false);
            Box(torso, "Chest", new Vector3(0, -.45f, -.035f), new Vector3(.35f, .32f, .19f), dark);
            Box(torso, "Chest Light", new Vector3(0, -.45f, .065f), new Vector3(.17f, .025f, .012f), cyan);
            Box(torso, "Belt", new Vector3(0, -.68f, -.035f), new Vector3(.33f, .09f, .2f), metal);
            barrelMesh = CreateBarrelMesh();
            CreateBolts();
            left = CreateHand("Left Hand");
            right = CreateHand("Right Hand");
            BuildWeapon(left);
            BuildWeapon(right);
            ResetPose();
            Application.onBeforeRender += BeforeRender;
        }
        public void Teleport(Vector3 position,float facing)
        {stageFloorHeight=position.y-hoverHeight;hasSafeGround=false;transform.SetPositionAndRotation(position,Quaternion.Euler(0,facing,0));yaw=facing;pitch=0;if(groundedOnly)SnapToGround();}
        /// <summary>Turns the rig about the head so the player looks (yaw only) at a point, whichever way the
        /// headset happened to face when tracking started.</summary>
        public void FaceTowards(Vector3 target)
        {
            if(view==null)return;var to=target-view.position;to.y=0;if(to.sqrMagnitude<.01f)return;
            float delta=Mathf.DeltaAngle(view.eulerAngles.y,Quaternion.LookRotation(to).eulerAngles.y);
            transform.RotateAround(view.position,Vector3.up,delta);yaw=transform.eulerAngles.y;
        }
        public void SetFlightFloor(float altitude){stageFloorHeight=altitude-hoverHeight;}
        public void ResetPose()
        {
            stageFloorHeight=0;transform.SetPositionAndRotation(SpawnPosition+Vector3.up*hoverHeight, Quaternion.identity);
            yaw = pitch = 0;
            if (view == null) return;
            if (!IsVR)
            {
                view.localPosition = new Vector3(0, 1.65f, 0);
                view.localRotation = Quaternion.identity;
            }
        }
        void Update()
        {
            if (!initialized) return;
            RestartPressed = false;
            var headset = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            bool vrNow = XRSettings.isDeviceActive || headset.isValid;
            if (vrNow != IsVR)
            {
                IsVR = vrNow;
                if (IsVR)
                {
                    ConfigureTrackingOrigin();
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                else
                {
                    view.localPosition = new Vector3(0, 1.65f, 0);
                    view.localRotation = Quaternion.identity;
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
            if (IsVR) UpdateVR(); else UpdateDesktop();
            TickGroundedMovement(Time.deltaTime);
            UpdateBolts();
            InterpolatePeers();
            UpdateHandEffects(left);
            UpdateHandEffects(right);
            torso.position = view.position;
            torso.rotation = Quaternion.Euler(0, view.eulerAngles.y, 0);
        }
        void ConfigureTrackingOrigin()
        {
            inputSubsystems.Clear();
            SubsystemManager.GetSubsystems(inputSubsystems);
            floorOrigin = false;
            foreach (var subsystem in inputSubsystems)
            {
                if ((subsystem.GetSupportedTrackingOriginModes() & TrackingOriginModeFlags.Floor) != 0)
                    subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                if (subsystem.GetTrackingOriginMode() == TrackingOriginModeFlags.Floor) floorOrigin = true;
            }
        }
        void BeforeRender() { if (initialized && IsVR) { UpdateTrackedPoses(); ClampRigToIntersection(); } }
        void UpdateTrackedPoses()
        {
            var headset = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            var offset = floorOrigin ? Vector3.zero : Vector3.up * 1.65f;
            if (headset.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position)) view.localPosition = position + offset;
            if (headset.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation)) view.localRotation = rotation;
            TrackHand(left, XRNode.LeftHand, offset);
            TrackHand(right, XRNode.RightHand, offset);
            ApplyHandLocks();
        }
        static void TrackHand(Hand hand, XRNode node, Vector3 offset)
        {
            var device = InputDevices.GetDeviceAtXRNode(node);
            bool valid = device.isValid && device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position)
                && device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation);
#if ENABLE_INPUT_SYSTEM
            var tracked=node==XRNode.LeftHand?UnityEngine.InputSystem.XR.XRController.leftHand:UnityEngine.InputSystem.XR.XRController.rightHand;
            valid|=tracked!=null&&tracked.isTracked.isPressed;
#endif
            hand.Root.gameObject.SetActive(valid);
            if (!valid) return;
            device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p);
            device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion q);
            // Grip pose follows the handle of a Touch controller, not its aim ray.
            // Use OpenXR's pointer pose so the visible barrel and bullets agree.
            bool aimed = false;
#if ENABLE_INPUT_SYSTEM
            var controller = node == XRNode.LeftHand
                ? UnityEngine.InputSystem.XR.XRController.leftHand
                : UnityEngine.InputSystem.XR.XRController.rightHand;
            if (controller != null && controller.isTracked.isPressed)
            {
                var gripPosition=controller.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector3Control>("devicePosition");
                var gripRotation=controller.TryGetChildControl<UnityEngine.InputSystem.Controls.QuaternionControl>("deviceRotation");
                if(gripPosition!=null)p=gripPosition.ReadValue();
                if(gripRotation!=null)q=gripRotation.ReadValue();
                var aimRotation = controller.TryGetChildControl<UnityEngine.InputSystem.Controls.QuaternionControl>("pointerRotation");
                var aimPosition = controller.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector3Control>("pointerPosition");
                if (aimRotation != null && aimPosition != null)
                {
                    var aim = aimRotation.ReadValue();
                    if (aim.x*aim.x + aim.y*aim.y + aim.z*aim.z + aim.w*aim.w > .5f)
                    { q = aim; p = aimPosition.ReadValue(); aimed = true; }
                }
            }
#endif
            if (!aimed) q *= Quaternion.Euler(40, 0, 0);
            hand.TrackedLocalPosition = p + offset;
            hand.TrackedLocalRotation = q;
            hand.Root.localPosition = p + offset;
            hand.Root.localRotation = q;
        }
        // ---------------------------------------------------------------- magnetic hand lock (race wheel)
        readonly Vector3[] handLockPosition = new Vector3[2];
        readonly Quaternion[] handLockRotation = new Quaternion[2];
        readonly bool[] handLocked = new bool[2];
        /// <summary>Where the physical controller is relative to the rig as it is now, ignoring a magnetic lock on the
        /// visible hand. Re-anchoring through the current parent is essential: the race driver calls SnapRig() after
        /// tracking, so a world position captured during tracking would be one frame of car movement behind.</summary>
        public Vector3 TrackedHandPosition(int side)
        {
            var hand = side == 0 ? left : right;
            if (hand == null || hand.Root == null || hand.Root.parent == null) return Vector3.zero;
            return hand.Root.parent.TransformPoint(hand.TrackedLocalPosition);
        }
        public Quaternion TrackedHandRotation(int side)
        {
            var hand = side == 0 ? left : right;
            if (hand == null || hand.Root == null || hand.Root.parent == null) return Quaternion.identity;
            return hand.Root.parent.rotation * hand.TrackedLocalRotation;
        }
        /// <summary>Sticks a visible hand to a world pose (the race wheel rim). It is re-applied after tracking each
        /// frame and just before rendering, so BeforeRender cannot undo it.</summary>
        public void LockHand(int side, Vector3 worldPosition, Quaternion worldRotation)
        {
            if (side < 0 || side > 1) return;
            handLockPosition[side] = worldPosition;
            handLockRotation[side] = worldRotation;
            handLocked[side] = true;
            ApplyHandLock(side);
        }
        public void UnlockHand(int side)
        {
            if (side < 0 || side > 1) return;
            handLocked[side] = false;
        }
        void ApplyHandLock(int side)
        {
            if (!handLocked[side]) return;
            var hand = side == 0 ? left : right;
            if (hand != null && hand.Root.gameObject.activeInHierarchy) hand.Root.SetPositionAndRotation(handLockPosition[side], handLockRotation[side]);
        }
        void ApplyHandLocks() { ApplyHandLock(0); ApplyHandLock(1); }
        void UpdateVR()
        {
            UpdateTrackedPoses();
            var leftDevice = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var rightDevice = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool jump=Button(rightDevice,CommonUsages.primaryButton),zoom=Button(leftDevice,CommonUsages.primaryButton);
#if ENABLE_INPUT_SYSTEM
            var inputRight=UnityEngine.InputSystem.XR.XRController.rightHand;var inputLeft=UnityEngine.InputSystem.XR.XRController.leftHand;
            var inputA=inputRight?.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("primaryButton");var inputX=inputLeft?.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("primaryButton");
            jump|=inputA!=null&&inputA.isPressed;zoom|=inputX!=null&&inputX.isPressed;
#endif
            ReadActionButtons(jump,zoom);
            if(LocomotionBlocked||!MovementEnabled) { CancelBeam(left);CancelBeam(right);return; }
            // Flight follows the pointing controller; rotation remains yaw-only
            // so steering cannot tilt the horizon.
            transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            leftDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 leftMove);
            rightDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 rightMove);
            // Either stick can turn or move. Separate axes also allow one stick
            // to move forward while the other turns, without doubling speed.
            float turn= Mathf.Abs(leftMove.x)>=Mathf.Abs(rightMove.x)?leftMove.x:rightMove.x;
            bool driveLeft=Mathf.Abs(leftMove.y)>=Mathf.Abs(rightMove.y);
            float travel=driveLeft?leftMove.y:rightMove.y;
            if(Mathf.Abs(turn)>.18f)
            {
                float strength=Mathf.Sign(turn)*Mathf.Clamp01((Mathf.Abs(turn)-.18f)/.82f);
                transform.RotateAround(view.position,Vector3.up,strength*turnDegreesPerSecond*Time.deltaTime);
            }
            if (Mathf.Abs(travel) > .18f)
            {
                var steeringHand=driveLeft?left.Root:right.Root;
                Vector3 forward=steeringHand.gameObject.activeSelf?steeringHand.forward:view.forward;
                float strength = Mathf.Sign(travel)*Mathf.Clamp01((Mathf.Abs(travel)-.18f)/.82f);
                MoveThroughCity(forward * strength * movementSpeed * (Button(leftDevice,CommonUsages.primary2DAxisClick)?1.7f:1f) * Time.deltaTime);
            }
            bool leftClick = Button(leftDevice, CommonUsages.primary2DAxisClick);
            bool rightClick = Button(rightDevice, CommonUsages.primary2DAxisClick);
            if (rightClick && !rightStickClickHeld)
                transform.RotateAround(view.position, Vector3.up, 180f);
            if(leftClick&&!leftStickClickHeld)PulseHand(0,.15f,.035f);
            leftStickClickHeld = leftClick;
            rightStickClickHeld = rightClick;
            ClampRigToIntersection();
            bool secondary = Button(leftDevice, CommonUsages.secondaryButton) || Button(rightDevice, CommonUsages.secondaryButton);
            if (secondary && !secondaryHeld) WeaponRequested?.Invoke(((int)equipped + 1) % MayhemRules.WeaponCount);
            secondaryHeld = secondary;
            UpdateVRTrigger(left, leftDevice);
            UpdateVRTrigger(right, rightDevice);
        }
        void ReadActionButtons(bool jump,bool zoom){sniperZoom.ReadButton(zoom,equipped==WeaponKind.Sniper&&!InputBlocked&&MovementEnabled&&!SelectorMode);if(jump&&!primaryHeld)TryJump();primaryHeld=jump;}
        static bool Button(UnityEngine.XR.InputDevice device, InputFeatureUsage<bool> usage) => device.TryGetFeatureValue(usage, out bool pressed) && pressed;
        void UpdateVRTrigger(Hand hand, UnityEngine.XR.InputDevice device)
        {
            device.TryGetFeatureValue(CommonUsages.trigger,out float trigger);
            bool pressed=Button(device,CommonUsages.triggerButton)||trigger>.25f;
#if ENABLE_INPUT_SYSTEM
            var controller=hand==left?UnityEngine.InputSystem.XR.XRController.leftHand:UnityEngine.InputSystem.XR.XRController.rightHand;
            if(controller!=null)
            {
                var axis=controller.TryGetChildControl<UnityEngine.InputSystem.Controls.AxisControl>("trigger");
                var button=controller.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("triggerPressed");
                pressed|=(axis!=null&&axis.ReadValue()>.25f)||(button!=null&&button.isPressed);
            }
#endif
            DriveWeapon(hand,pressed,hand.Muzzle.position,hand.Muzzle.forward);
        }
        public void PulseHand(int hand,float strength,float duration)
        {
            for(int side=0;side<2;side++)if(hand<0||side==hand){var device=InputDevices.GetDeviceAtXRNode(side==0?XRNode.LeftHand:XRNode.RightHand);if(device.TryGetHapticCapabilities(out var caps)&&caps.supportsImpulse)device.SendHapticImpulse(0,strength,duration);}
        }
        void CancelBeam(Hand hand){hand.ThrowHeld=false;hand.Laser.Cancel(Time.time);hand.Beam.enabled=false;hand.Flash.SetActive(false);}
        void DriveWeapon(Hand hand,bool pressed,Vector3 origin,Vector3 forward)
        {
            if(paddleMode||!ShootingEnabled||InputBlocked||!hand.Root.gameObject.activeSelf||SelectorMode){CancelBeam(hand);return;}
            if(MayhemRules.Throwable(equipped)){bool released=hand.ThrowHeld&&!pressed;hand.ThrowHeld=pressed;if(released&&Time.time>=hand.NextShot)Fire(hand,origin,forward);return;}
            if(equipped!=WeaponKind.Rail){if(pressed&&Time.time>=hand.NextShot)Fire(hand,origin,forward);return;}
            if(pressed)hand.Laser.TryStart(Time.time);
            if(!hand.Laser.Active(Time.time))return;
            if(Time.time>=hand.NextLaserTick){Fire(hand,origin,forward);hand.NextLaserTick=Time.time+.1f;}
            hand.Beam.SetPosition(0,hand.Muzzle.position);
            hand.Beam.SetPosition(1,MayhemBallistics.BeamEnd(origin,forward,Physics.defaultPhysicsScene,ShooterId));
            hand.TraceUntil=Time.time+.05f;hand.Beam.enabled=true;hand.Flash.SetActive(true);
        }
        void UpdateDesktop()
        {
            left.Root.gameObject.SetActive(false);
            right.Root.gameObject.SetActive(true);
            if(LocomotionBlocked||!MovementEnabled) { CancelBeam(left);CancelBeam(right);right.Root.SetPositionAndRotation(view.TransformPoint(new Vector3(.24f,-.24f,.42f)),view.rotation);return; }
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            bool capturedThisFrame = false;
            if (!InputBlocked && mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; capturedThisFrame = true; }
            if (keyboard != null)
            {
                RestartPressed = keyboard.rKey.wasPressedThisFrame;
                if(keyboard.spaceKey.wasPressedThisFrame)TryJump();
                sniperZoom.ReadButton(keyboard.zKey.isPressed,equipped==WeaponKind.Sniper&&!SelectorMode);
                if (keyboard.digit1Key.wasPressedThisFrame) WeaponRequested?.Invoke(0);
                if (keyboard.digit2Key.wasPressedThisFrame) WeaponRequested?.Invoke(1);
                if (keyboard.digit3Key.wasPressedThisFrame) WeaponRequested?.Invoke(2);
                if(keyboard.digit4Key.wasPressedThisFrame)WeaponRequested?.Invoke(3);
                if(keyboard.digit5Key.wasPressedThisFrame)WeaponRequested?.Invoke(4);
                if(keyboard.digit6Key.wasPressedThisFrame)WeaponRequested?.Invoke(5);
                if(keyboard.digit7Key.wasPressedThisFrame)WeaponRequested?.Invoke(6);
                if(keyboard.digit8Key.wasPressedThisFrame)WeaponRequested?.Invoke(7);
            }
            if (Cursor.lockState == CursorLockMode.Locked || MenuLocomotion)
            {
                if (mouse != null && (!MenuLocomotion || mouse.rightButton.isPressed))
                { Vector2 delta = mouse.delta.ReadValue() * .075f; yaw += delta.x; pitch = Mathf.Clamp(pitch - delta.y, -80, 80); }
                transform.rotation = Quaternion.Euler(0, yaw, 0);
                view.localRotation = Quaternion.Euler(pitch, 0, 0);
                if (keyboard != null)
                {
                    Vector3 movement = new Vector3((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0), 0,
                        (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
                    float speed = keyboard.leftShiftKey.isPressed ? 24f : 16f;
                    Vector3 direction=view.forward*movement.z+view.right*movement.x;
                    MoveThroughCity(Vector3.ClampMagnitude(direction,1) * speed * Time.deltaTime);
                    ClampRigToIntersection();
                }
                bool fire = mouse != null && mouse.leftButton.isPressed;
                DriveWeapon(right,fire&&!capturedThisFrame,view.position+view.forward*.08f,view.forward);
            }
#endif
            right.Root.SetPositionAndRotation(view.TransformPoint(new Vector3(.24f, -.24f, .42f)), view.rotation);
        }
        bool Fire(Hand hand, Vector3 origin, Vector3 forward)
        {
            if(AuthorizeShot!=null&&!AuthorizeShot(equipped)){hand.NextShot=Time.time+.2f;return false;}
            if(MayhemRules.Throwable(equipped)){hand.NextShot=Time.time+MayhemRules.Interval(equipped);Vector3 velocity=forward*(equipped==WeaponKind.Mine?3:13)+Vector3.up*(equipped==WeaponKind.Mine?0:3);if(IsVR&&equipped==WeaponKind.Grenade){var device=InputDevices.GetDeviceAtXRNode(hand==left?XRNode.LeftHand:XRNode.RightHand);if(device.TryGetFeatureValue(CommonUsages.deviceVelocity,out Vector3 gesture))velocity+=transform.TransformDirection(Vector3.ClampMagnitude(gesture,7));}ExplosiveReleased?.Invoke(origin,Vector3.ClampMagnitude(velocity,24),equipped);hand.Recoil=.025f;PulseHand(hand==left?0:1,.3f,.05f);return false;}
            ShotFired?.Invoke(origin,forward,equipped);
            float cooldown = MayhemRules.Interval(equipped);
            hand.NextShot = Time.time + cooldown;
            var shot = MayhemBallistics.Fire(origin, forward, equipped, LocalDamageEnabled||PracticeMode,Physics.defaultPhysicsScene,ShooterId);
            bool anyHit = (LocalDamageEnabled||PracticeMode) && shot.Hit;
            if(!LocalDamageEnabled&&!PracticeMode)ShotTraced?.Invoke(origin,forward,equipped,shot);
            Vector3 end = shot.Ends[0];
            if(equipped!=WeaponKind.Rail)foreach(var endpoint in shot.Ends) LaunchBolt(hand.Muzzle.position,endpoint,equipped);
            ShotResolved?.Invoke(origin,end,equipped,anyHit);
            hand.Beam.SetPosition(0, hand.Muzzle.position); hand.Beam.SetPosition(1, end);
            Color tint = equipped==WeaponKind.Sniper?new Color(.85f,.96f,1):equipped == WeaponKind.Pulse ? cyan.color : equipped == WeaponKind.Scatter ? amber.color : violet.color;
            hand.Beam.startColor = tint; hand.Beam.endColor = tint;
            hand.Beam.widthMultiplier = equipped == WeaponKind.Rail ? .16f : equipped==WeaponKind.Paint?.20f:.04f;
            hand.Beam.enabled = true; hand.Flash.SetActive(true);
            hand.TraceUntil = Time.time + .13f; hand.Recoil = .045f;
            shotCallback?.Invoke(end, anyHit);
            if(IsVR)
            {
                var device=InputDevices.GetDeviceAtXRNode(hand==left?XRNode.LeftHand:XRNode.RightHand);
                if(device.TryGetHapticCapabilities(out var caps)&&caps.supportsImpulse)device.SendHapticImpulse(0,anyHit?.45f:.18f,.04f);
            }
            return anyHit;
        }
        public void ConfirmNetworkHit(Vector3 endpoint,int hand)
        {
            shotCallback?.Invoke(endpoint,true);
            var device=InputDevices.GetDeviceAtXRNode(hand==0?XRNode.LeftHand:XRNode.RightHand);
            if(device.TryGetHapticCapabilities(out var caps)&&caps.supportsImpulse) device.SendHapticImpulse(0,.55f,.08f);
        }
        // A 20 m square. Clamp the headset position, including room-scale offsets.
        public static Vector3 ClampIntersectionPosition(Vector3 position)
        {
            position.x = Mathf.Clamp(position.x, -10, 10);
            position.z = Mathf.Clamp(position.z, -12, 8);
            return position;
        }
        void ClampRigToIntersection()
        {
            if(!RestrictMovementToBounds) return;
            var p=view.position;
            p.x=Mathf.Clamp(p.x,MovementBounds.min.x,MovementBounds.max.x);
            p.z=Mathf.Clamp(p.z,MovementBounds.min.z,MovementBounds.max.z);
            transform.position += p-view.position;
        }
        void UpdateHandEffects(Hand hand)
        {
            if (Time.time >= hand.TraceUntil) { hand.Beam.enabled = false; hand.Flash.SetActive(false); }
            hand.Recoil = Mathf.MoveTowards(hand.Recoil, 0, Time.deltaTime * .35f);
            hand.Model.localPosition = new Vector3(0, 0, -hand.Recoil);
            if(hand.ScopeCamera!=null)
            {
                hand.ScopeCamera.fieldOfView=sniperZoom.FieldOfView(view.GetComponent<Camera>().fieldOfView);
                if(hand.ShownZoom!=sniperZoom.Magnification){hand.ShownZoom=sniperZoom.Magnification;hand.ScopeLabel.text=hand.ShownZoom+"x   "+(IsVR?"X":"Z")+": ZOOM";}
                var other=hand==left?right:left;float eyeDistance=Vector3.Distance(view.position,hand.Model.TransformPoint(new Vector3(0,.29f,.09f)));float otherDistance=other!=null&&other.Root.gameObject.activeInHierarchy?Vector3.Distance(view.position,other.Model.TransformPoint(new Vector3(0,.29f,.09f))):float.MaxValue;
                hand.ScopeCamera.enabled=equipped==WeaponKind.Sniper&&!InputBlocked&&!SelectorMode&&hand.Model.gameObject.activeInHierarchy&&eyeDistance<.95f&&(eyeDistance<otherDistance||Mathf.Approximately(eyeDistance,otherDistance)&&hand==right);
            }
            if(hand.ChargeMeter!=null&&equipped==WeaponKind.Rail)
            {
                float charge=hand.Laser.Active(Time.time)?1-Mathf.Clamp01((Time.time-hand.Laser.StartedAt)/2):Mathf.Clamp01(1-(hand.Laser.ReadyAt-Time.time)/2);
                hand.ChargeMeter.localScale=new Vector3(.025f,.025f,.24f*Mathf.Max(.02f,charge));
            }
        }
        Hand CreateHand(string name)
        {
            var hand = new Hand();
            hand.Root = new GameObject(name).transform; hand.Root.SetParent(transform, false);
            Box(hand.Root, "Glove", new Vector3(0, -.035f, -.015f), new Vector3(.09f, .1f, .14f), glove);
            Box(hand.Root, "Knuckle Guard", new Vector3(0, .018f, -.015f), new Vector3(.1f, .025f, .105f), metal);
            Box(hand.Root, "Forearm", new Vector3(0, -.045f, -.22f), new Vector3(.10f, .11f, .27f), dark);
            Box(hand.Root, "Wrist Light", new Vector3(0, .015f, -.16f), new Vector3(.055f, .012f, .065f), cyan);
            hand.Model = new GameObject("Weapon").transform; hand.Model.SetParent(hand.Root, false);
            hand.Beam = new GameObject("Shot Trace").AddComponent<LineRenderer>();
            hand.Beam.transform.SetParent(hand.Root, false); hand.Beam.sharedMaterial = beamMaterial;
            hand.Beam.positionCount = 2; hand.Beam.useWorldSpace = true; hand.Beam.numCapVertices = 2;
            hand.Beam.enabled = false; hand.Beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; hand.Beam.receiveShadows = false;
            return hand;
        }
        void BuildWeapon(Hand hand)
        {
            hand.Laser.Cancel(Time.time);hand.NextShot=0;hand.Beam.enabled=false;hand.Recoil=0;hand.TraceUntil=0;
            hand.Model.localPosition=Vector3.zero;hand.Model.localRotation=Quaternion.identity;
            foreach(Transform child in hand.Root)if(child!=hand.Model&&child.GetComponent<LineRenderer>()==null)child.gameObject.SetActive(!paddleMode);
            if(hand.ScopeSurface!=null){materials.Remove(hand.ScopeSurface);MayhemSwarm.DestroyOwned(hand.ScopeSurface);hand.ScopeSurface=null;}
            hand.ScopeLabel=null;hand.ShownZoom=0;
            if(hand.ScopeTexture!=null){hand.ScopeTexture.Release();MayhemSwarm.DestroyOwned(hand.ScopeTexture);hand.ScopeTexture=null;hand.ScopeCamera=null;}
            for (int i = hand.Model.childCount - 1; i >= 0; i--)
            { var old = hand.Model.GetChild(i).gameObject; old.SetActive(false); MayhemSwarm.DestroyOwned(old); }
            if(paddleMode)
            {
                Round(hand.Model,"Paddle handle",new Vector3(0,0,.10f),new Vector3(.055f,.075f,.27f),glove);
                Round(hand.Model,"Paddle wooden rim",MayhemBeachBallPhysics.PaddleHead,new Vector3(.055f,.49f,.55f),amber);
                Round(hand.Model,"Paddle coloured face",MayhemBeachBallPhysics.PaddleHead+Vector3.right*.022f,new Vector3(.018f,.46f,.52f),violet);
                Round(hand.Model,"Paddle black rubber back",MayhemBeachBallPhysics.PaddleHead-Vector3.right*.022f,new Vector3(.018f,.46f,.52f),glove);
                hand.Muzzle=new GameObject("Paddle tip").transform;hand.Muzzle.SetParent(hand.Model,false);hand.Muzzle.localPosition=MayhemBeachBallPhysics.PaddleHead;
                hand.Flash=Round(hand.Muzzle,"Inactive paddle flash",Vector3.zero,Vector3.one*.01f,cyan);hand.Flash.SetActive(false);hand.ChargeMeter=null;return;
            }
            if(MayhemRules.Throwable(equipped)){
                bool mine=equipped==WeaponKind.Mine;Round(hand.Model,mine?"Mine armoured disc":"Segmented grenade body",new Vector3(0,0,.1f),mine?new Vector3(.3f,.08f,.3f):new Vector3(.11f,.15f,.11f),metal);
                Round(hand.Model,"Safety collar",new Vector3(0,mine?.05f:.075f,.1f),new Vector3(mine?.25f:.09f,mine?.025f:.03f,mine?.25f:.09f),amber);
                Round(hand.Model,"Arming light",new Vector3(0,mine?.07f:.105f,.1f),Vector3.one*.025f,cyan);
                if(!mine){Box(hand.Model,"Safety spoon",new Vector3(.045f,.055f,.1f),new Vector3(.025f,.14f,.025f),dark);for(int i=-1;i<=1;i++)Round(hand.Model,"Grenade armour ribs",new Vector3(0,i*.035f,.1f),new Vector3(.12f,.012f,.12f),dark);}
                hand.Muzzle=new GameObject("Throw origin").transform;hand.Muzzle.SetParent(hand.Model,false);hand.Muzzle.localPosition=new Vector3(0,0,.22f);hand.Flash=Round(hand.Muzzle,"Inactive throw flash",Vector3.zero,Vector3.one*.01f,cyan);hand.Flash.SetActive(false);hand.ChargeMeter=null;hand.ThrowHeld=false;return;
            }
            Material accent = equipped == WeaponKind.Pulse ? cyan : equipped == WeaponKind.Scatter ? amber : violet;
            var grip = Round(hand.Model,"Sculpted rubber grip",new Vector3(0,-.055f,.015f),new Vector3(.075f,.18f,.095f),glove);
            grip.transform.localRotation = Quaternion.Euler(-18,0,0);
            Round(hand.Model,"Grip heel",new Vector3(0,-.13f,-.005f),new Vector3(.08f,.035f,.09f),metal);
            Round(hand.Model,"Trigger housing",new Vector3(0,-.025f,.09f),new Vector3(.07f,.065f,.13f),dark);
            float muzzleZ;
            if(equipped == WeaponKind.Pulse)
            {
                Round(hand.Model,"Pulse rounded receiver",new Vector3(0,.045f,.095f),new Vector3(.12f,.115f,.29f),metal);
                Barrel(hand.Model,"Pulse barrel",new Vector3(0,.045f,.255f),new Vector3(.078f,.078f,.19f),dark);
                Barrel(hand.Model,"Cyan muzzle collar",new Vector3(0,.045f,.325f),new Vector3(.086f,.086f,.035f),accent);
                for(int side=-1;side<=1;side+=2)
                    Round(hand.Model,"Pulse energy cell",new Vector3(side*.06f,.045f,.09f),new Vector3(.022f,.055f,.14f),accent);
                muzzleZ=.35f;
            }
            else if(equipped == WeaponKind.Scatter)
            {
                Round(hand.Model,"Scatter breech",new Vector3(0,.045f,.1f),new Vector3(.19f,.14f,.28f),metal);
                for(int side=-1;side<=1;side+=2)
                {
                    Barrel(hand.Model,"Twin shotgun barrel",new Vector3(side*.047f,.045f,.32f),new Vector3(.085f,.085f,.32f),dark);
                    Barrel(hand.Model,"Amber muzzle ring",new Vector3(side*.047f,.045f,.47f),new Vector3(.094f,.094f,.025f),accent);
                }
                Round(hand.Model,"Ribbed pump grip",new Vector3(0,-.015f,.3f),new Vector3(.18f,.07f,.18f),glove);
                for(int i=0;i<4;i++) Barrel(hand.Model,"Pump band",new Vector3(0,-.015f,.24f+i*.035f),new Vector3(.16f,.06f,.012f),metal);
                muzzleZ=.49f;
            }
            else if(equipped==WeaponKind.Sniper)
            {
                Round(hand.Model,"Long sniper receiver",new Vector3(0,.045f,.17f),new Vector3(.12f,.13f,.48f),metal);
                Barrel(hand.Model,"Precision barrel",new Vector3(0,.045f,.64f),new Vector3(.06f,.06f,.60f),dark);
                Barrel(hand.Model,"Muzzle brake",new Vector3(0,.045f,.94f),new Vector3(.11f,.11f,.12f),metal);
                Box(hand.Model,"Square monitor housing",new Vector3(0,.29f,.12f),new Vector3(.25f,.25f,.055f),metal);
                Box(hand.Model,"Monitor dark bezel",new Vector3(0,.29f,.090f),new Vector3(.23f,.23f,.008f),dark);
                Box(hand.Model,"Monitor mount",new Vector3(0,.145f,.12f),new Vector3(.07f,.10f,.10f),dark);
                Round(hand.Model,"Sniper stock",new Vector3(0,.02f,-.21f),new Vector3(.10f,.15f,.30f),glove);muzzleZ=1.02f;
            }
            else if(equipped==WeaponKind.Paint)
            {
                Round(hand.Model,"Large lethal paint canister",new Vector3(0,-.02f,.10f),new Vector3(.28f,.37f,.32f),violet);
                Barrel(hand.Model,"Paint pressure collar",new Vector3(0,.09f,.30f),new Vector3(.20f,.20f,.15f),metal);
                Barrel(hand.Model,"Wide paint nozzle",new Vector3(0,.09f,.43f),new Vector3(.15f,.15f,.20f),dark);
                Round(hand.Model,"Paint feed hose",new Vector3(.13f,-.08f,.18f),new Vector3(.07f,.15f,.25f),glove);muzzleZ=.55f;
            }
            else if(equipped==WeaponKind.Rocket)
            {
                Barrel(hand.Model,"Shoulder launch tube",new Vector3(0,.07f,.16f),new Vector3(.25f,.25f,.85f),metal);
                Barrel(hand.Model,"Launcher safety rim",new Vector3(0,.07f,.60f),new Vector3(.29f,.29f,.05f),amber);
                Round(hand.Model,"Rocket sight",new Vector3(.16f,.18f,.28f),new Vector3(.04f,.12f,.18f),cyan);muzzleZ=.64f;
            }
            else
            {
                Round(hand.Model,"Laser capacitor body",new Vector3(0,.045f,.12f),new Vector3(.13f,.13f,.36f),metal);
                Barrel(hand.Model,"Laser focusing barrel",new Vector3(0,.045f,.4f),new Vector3(.07f,.07f,.48f),dark);
                for(int i=0;i<4;i++) Barrel(hand.Model,"Laser focusing coil",new Vector3(0,.045f,.25f+i*.095f),new Vector3(.11f,.11f,.025f),accent);
                Round(hand.Model,"Shoulder pad",new Vector3(0,.025f,-.16f),new Vector3(.09f,.14f,.14f),glove);
                Barrel(hand.Model,"Tubular sight",new Vector3(0,.15f,.12f),new Vector3(.05f,.05f,.14f),dark);
                Barrel(hand.Model,"Sight lens",new Vector3(0,.15f,.195f),new Vector3(.043f,.043f,.008f),accent);
                muzzleZ=.65f;
            }
            Round(hand.Model,"Rear sight",new Vector3(0,.12f,.02f),new Vector3(.035f,.025f,.045f),dark);
            for(int side=-1;side<=1;side+=2)
                Round(hand.Model,"Receiver fastener",new Vector3(side*.061f,.05f,.01f),Vector3.one*.016f,dark);
            hand.Muzzle=new GameObject("Muzzle").transform; hand.Muzzle.SetParent(hand.Model,false);
            hand.Muzzle.localPosition=new Vector3(0,.045f,muzzleZ);
            hand.Flash=Round(hand.Muzzle,"Muzzle bloom",Vector3.zero,new Vector3(.12f,.12f,.17f),accent);
            hand.Flash.SetActive(false);
            hand.ChargeMeter=Round(hand.Model,"Laser energy meter",new Vector3(.075f,.10f,.20f),new Vector3(.025f,.025f,.24f),accent).transform;
            hand.ChargeMeter.gameObject.SetActive(equipped==WeaponKind.Rail);
            if(equipped==WeaponKind.Sniper&&(hand==left||hand==right))
            {
                hand.ScopeTexture=new RenderTexture(256,256,16){name="Sniper scope"};hand.ScopeTexture.Create();
                var cameraGo=new GameObject("Sniper scope camera");cameraGo.transform.SetParent(hand.Model,false);cameraGo.transform.localPosition=new Vector3(0,.045f,1.05f);
                hand.ScopeCamera=cameraGo.AddComponent<Camera>();hand.ScopeCamera.targetTexture=hand.ScopeTexture;hand.ScopeCamera.fieldOfView=sniperZoom.FieldOfView(view.GetComponent<Camera>().fieldOfView);hand.ScopeCamera.aspect=1;hand.ScopeCamera.cullingMask&=~(1<<5);hand.ScopeCamera.enabled=false;hand.ScopeCamera.nearClipPlane=.1f;hand.ScopeCamera.farClipPlane=500;hand.ScopeCamera.stereoTargetEye=StereoTargetEyeMask.None;hand.ScopeCamera.allowHDR=false;hand.ScopeCamera.allowMSAA=false;
                var screen=GameObject.CreatePrimitive(PrimitiveType.Quad);screen.name="Magnified scope screen";screen.layer=2;screen.transform.SetParent(hand.Model,false);screen.transform.localPosition=new Vector3(0,.29f,.085f);screen.transform.localScale=new Vector3(.205f,.205f,1);var shape=screen.GetComponent<Collider>();shape.enabled=false;MayhemSwarm.DestroyOwned(shape);
                var surface=MakeMaterial("Scope image",Color.white,true);hand.ScopeSurface=surface;surface.SetTexture("_BaseMap",hand.ScopeTexture);surface.SetTexture("_MainTex",hand.ScopeTexture);screen.GetComponent<Renderer>().sharedMaterial=surface;
                Box(hand.Model,"Scope crosshair",new Vector3(0,.29f,.083f),new Vector3(.075f,.0015f,.001f),cyan);Box(hand.Model,"Scope crosshair",new Vector3(0,.29f,.082f),new Vector3(.0015f,.075f,.001f),cyan);
                var label=new GameObject("Scope zoom level");label.layer=2;label.transform.SetParent(hand.Model,false);label.transform.localPosition=new Vector3(0,.175f,.080f);
                hand.ScopeLabel=label.AddComponent<TextMesh>();hand.ScopeLabel.fontSize=32;hand.ScopeLabel.characterSize=.012f;hand.ScopeLabel.anchor=TextAnchor.MiddleCenter;hand.ScopeLabel.alignment=TextAlignment.Center;hand.ScopeLabel.color=Color.cyan;
            }
            if(SelectorMode&&hand==right)hand.Model.gameObject.SetActive(false);
        }
        GameObject Round(Transform parent,string name,Vector3 position,Vector3 scale,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name=name; go.layer=2; go.transform.SetParent(parent,false);
            go.transform.localPosition=position; go.transform.localScale=scale;
            var collider=go.GetComponent<Collider>(); collider.enabled=false; MayhemSwarm.DestroyOwned(collider);
            var renderer=go.GetComponent<Renderer>(); renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows=false;
            return go;
        }
        void Barrel(Transform parent,string name,Vector3 position,Vector3 scale,Material material)
        {
            var go=new GameObject(name); go.layer=2; go.transform.SetParent(parent,false);
            go.transform.localPosition=position; go.transform.localScale=scale;
            go.AddComponent<MeshFilter>().sharedMesh=barrelMesh;
            var renderer=go.AddComponent<MeshRenderer>(); renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows=false;
        }
        internal static Mesh CreateBarrelMesh()
        {
            // A hollow, bevelled tube along local +Z, reused by barrels and coils.
            var profile=new[]{new Vector2(.42f,-.5f),new Vector2(.5f,-.4f),new Vector2(.5f,.4f),new Vector2(.42f,.5f),new Vector2(.28f,.5f),new Vector2(.28f,-.5f)};
            const int sides=16; var vertices=new Vector3[profile.Length*sides]; var triangles=new int[profile.Length*sides*6]; int t=0;
            for(int ring=0;ring<profile.Length;ring++) for(int i=0;i<sides;i++)
            {
                float angle=i*Mathf.PI*2/sides;
                vertices[ring*sides+i]=new Vector3(Mathf.Cos(angle)*profile[ring].x,Mathf.Sin(angle)*profile[ring].x,profile[ring].y);
                int a=ring*sides+i,b=ring*sides+(i+1)%sides,c=((ring+1)%profile.Length)*sides+i,d=((ring+1)%profile.Length)*sides+(i+1)%sides;
                triangles[t++]=a;triangles[t++]=b;triangles[t++]=c;triangles[t++]=b;triangles[t++]=d;triangles[t++]=c;
            }
            var mesh=new Mesh{name="Bevelled hollow barrel"}; mesh.vertices=vertices;mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        void CreateBolts()
        {
            for(int i=0;i<bolts.Length;i++)
            {
                var go=Round(transform,"Visible energy bolt",Vector3.zero,Vector3.one*.14f,cyan);
                go.SetActive(false); bolts[i]=new Bolt{Visual=go.transform,Renderer=go.GetComponent<Renderer>()};
            }
        }
        void LaunchBolt(Vector3 start,Vector3 end,WeaponKind kind)
        {
            var bolt=bolts[nextBolt++%bolts.Length]; bolt.Start=start;bolt.End=end;bolt.Distance=Vector3.Distance(start,end);bolt.Travelled=0;bolt.Speed=MayhemBallistics.VisualSpeed(kind);
            bolt.Renderer.sharedMaterial=kind==WeaponKind.Pulse?cyan:kind==WeaponKind.Scatter?amber:violet;
            float diameter=kind==WeaponKind.Paint?.32f:kind==WeaponKind.Rocket?.38f:kind==WeaponKind.Sniper?.12f:kind==WeaponKind.Scatter?.12f:kind==WeaponKind.Rail?.20f:.17f;
            bolt.Visual.localScale=new Vector3(diameter,diameter,diameter*2.8f);
            bolt.Visual.position=start;
            if(bolt.Distance>.001f) bolt.Visual.rotation=Quaternion.LookRotation(end-start);
            bolt.Visual.gameObject.SetActive(bolt.Distance>.001f);
        }
        sealed class NetworkBeam {public LineRenderer Line;public float Until;}
        readonly Dictionary<(ulong,int),NetworkBeam> networkBeams=new Dictionary<(ulong,int),NetworkBeam>();
        void UpdateBolts()
        {
            foreach(var beam in networkBeams.Values)beam.Line.enabled=Time.time<beam.Until;
            foreach(var bolt in bolts)
            {
                if(bolt==null||!bolt.Visual.gameObject.activeSelf) continue;
                bolt.Travelled+=Time.deltaTime*bolt.Speed;
                if(bolt.Travelled>=bolt.Distance) { bolt.Visual.gameObject.SetActive(false);continue; }
                bolt.Visual.position=Vector3.Lerp(bolt.Start,bolt.End,bolt.Travelled/bolt.Distance);
            }
        }
        sealed class PeerAvatar
        {
            public Transform Root, Head,Body;public Renderer Visor;public GameObject Talking;public TextMesh Tag;public string Name;public bool Friendly=true;
            public Hand Left,Right;
            public WeaponKind Weapon;
            public Vector3 TargetHead,TargetLeft,TargetRight;
            public Quaternion TargetHeadQ,TargetLeftQ,TargetRightQ;
            public readonly List<PeerSample> Samples=new List<PeerSample>(PeerBufferSize);
        }
        struct PeerSample{public float Time;public Vector3 Head,Left,Right;public Quaternion HeadQ,LeftQ,RightQ;}
        const int PeerBufferSize=12;
        // Remote players are drawn this far in the past so there are always two poses to blend between (poses arrive at 20 Hz).
        const float PeerInterpolationDelay=.1f;
        readonly Dictionary<ulong,PeerAvatar> peers=new Dictionary<ulong,PeerAvatar>();
        public void UpdatePeer(ulong id,Vector3 headPosition,Quaternion headRotation,Vector3 leftPosition,Quaternion leftRotation,Vector3 rightPosition,Quaternion rightRotation,WeaponKind weapon,bool leftVisible)
        {
            if(!peers.TryGetValue(id,out var peer))
            {
                peer=new PeerAvatar();peer.Root=new GameObject("Co-op player "+id).transform;peer.Root.SetParent(transform.parent,false);
                peer.Body=Round(peer.Root,"Flying armour",Vector3.zero,new Vector3(.43f,.58f,.26f),dark).transform;
                Round(peer.Body,"Team chest light",new Vector3(0,.2f,.5f),new Vector3(.55f,.15f,.08f),cyan);
                peer.Head=Round(peer.Root,"Helmet",Vector3.zero,Vector3.one*.25f,metal).transform;
                Round(peer.Head,"Visor",new Vector3(0,0,.43f),new Vector3(.84f,.40f,.35f),cyan);
                peer.Left=CreateHand("Partner left gun");peer.Right=CreateHand("Partner right gun");
                peer.Left.Root.SetParent(peer.Root,false);peer.Right.Root.SetParent(peer.Root,false);
                peer.Weapon=weapon;var saved=equipped;equipped=weapon;BuildWeapon(peer.Left);BuildWeapon(peer.Right);equipped=saved;
                peer.Visor=peer.Head.Find("Visor").GetComponent<Renderer>();peers.Add(id,peer);
                peer.Head.SetPositionAndRotation(headPosition,headRotation);
                peer.Left.Root.SetPositionAndRotation(leftPosition,leftRotation);
                peer.Right.Root.SetPositionAndRotation(rightPosition,rightRotation);
            }
            if(peer.Weapon!=weapon)
            { var saved=equipped;equipped=weapon;BuildWeapon(peer.Left);BuildWeapon(peer.Right);equipped=saved;peer.Weapon=weapon; }
            peer.TargetHead=headPosition;peer.TargetHeadQ=headRotation;
            peer.TargetLeft=leftPosition;peer.TargetLeftQ=leftRotation;
            peer.TargetRight=rightPosition;peer.TargetRightQ=rightRotation;
            if(peer.Samples.Count>=PeerBufferSize)peer.Samples.RemoveAt(0);
            peer.Samples.Add(new PeerSample{Time=Time.unscaledTime,Head=headPosition,HeadQ=headRotation,Left=leftPosition,LeftQ=leftRotation,Right=rightPosition,RightQ=rightRotation});
            peer.Left.Root.gameObject.SetActive(leftVisible);
        }
        public void SetPeerState(ulong id,bool alive,bool friendly)
        {
            if(!peers.TryGetValue(id,out var peer))return;peer.Root.gameObject.SetActive(alive);peer.Friendly=friendly;if(peer.Tag!=null){peer.Tag.color=friendly?FriendTag:EnemyTag;peer.Tag.gameObject.SetActive(peerNamesVisible);}
            if(peer.Visor!=null){if(teamBlock==null)teamBlock=new MaterialPropertyBlock();var color=friendly?Color.cyan:new Color(1,.15f,.12f);teamBlock.SetColor("_BaseColor",color);teamBlock.SetColor("_Color",color);peer.Visor.SetPropertyBlock(teamBlock);}
        }
        MaterialPropertyBlock teamBlock;
        static readonly Color FriendTag=new Color(.55f,1f,1f),EnemyTag=new Color(1f,.45f,.4f);
        bool peerNamesVisible;
        /// <summary>Lobby only: during a round a floating tag gives away anyone trying to hide.</summary>
        public void SetPeerNameTags(bool visible)
        {
            if(peerNamesVisible==visible)return;peerNamesVisible=visible;
            foreach(var peer in peers.Values)if(peer.Tag!=null)peer.Tag.gameObject.SetActive(visible);
        }
        /// <summary>Name tag floating over a remote player's head; it turns to face the viewer every frame.</summary>
        public void SetPeerName(ulong id,string name)
        {
            if(!peers.TryGetValue(id,out var peer)||peer.Name==name)return;peer.Name=name;
            if(peer.Tag==null)
            {
                var go=new GameObject("Name tag");go.layer=2;go.transform.SetParent(peer.Root,false);
                peer.Tag=go.AddComponent<TextMesh>();peer.Tag.anchor=TextAnchor.LowerCenter;peer.Tag.alignment=TextAlignment.Center;
                peer.Tag.fontSize=64;peer.Tag.characterSize=.022f;peer.Tag.fontStyle=FontStyle.Bold;
            }
            peer.Tag.text=name;peer.Tag.color=peer.Friendly?FriendTag:EnemyTag;peer.Tag.gameObject.SetActive(peerNamesVisible);
        }
        public void SetLocalTeam(int team,bool teamMode,bool protectedSpawn)
        {
            if(torso==null)return;Color color=teamMode?MayhemTeamVisuals.ColorFor(team):Color.cyan;
            if(protectedSpawn)color=Color.Lerp(color,Color.white,.25f+Mathf.Sin(Time.unscaledTime*7)*.15f);
            TintTeam(torso,"Chest Light",color);if(left!=null)TintTeam(left.Root,"Wrist Light",color);if(right!=null)TintTeam(right.Root,"Wrist Light",color);
        }
        void TintTeam(Transform root,string name,Color color)
        {
            var part=root.Find(name);if(part==null)return;var renderer=part.GetComponent<Renderer>();if(renderer==null)return;
            if(teamBlock==null)teamBlock=new MaterialPropertyBlock();teamBlock.SetColor("_BaseColor",color);teamBlock.SetColor("_Color",color);teamBlock.SetColor("_EmissionColor",color*.3f);renderer.SetPropertyBlock(teamBlock);
        }
        /// <summary>Shows a small speaking light above a remote player's helmet while Vivox hears them talk.</summary>
        public void SetPeerTalking(ulong id,bool talking)
        {
            if(!peers.TryGetValue(id,out var peer))return;
            if(peer.Talking==null){peer.Talking=Round(peer.Head,"Voice speaking light",new Vector3(0,1.25f,0),new Vector3(.45f,.12f,.45f),cyan);}
            peer.Talking.SetActive(talking);
        }
        /// <summary>Remote players, as drawn here, whose body the shot ray passes through before reach metres.</summary>
        public void PeersOnRay(Vector3 start,Vector3 direction,float radius,float reach,List<ulong> into)
        {
            foreach(var pair in peers)
            {
                var peer=pair.Value;if(peer.Root==null||!peer.Root.gameObject.activeSelf||peer.Head==null)continue;
                if(MayhemBallistics.BodyDistance(start,direction,reach,peer.Head.position,out _)<=radius+MayhemBallistics.BodyRadius)into.Add(pair.Key);
            }
        }
        public void RemovePeer(ulong id) { if(peers.TryGetValue(id,out var peer)) { MayhemSwarm.DestroyOwned(peer.Root.gameObject);peers.Remove(id); } for(int hand=0;hand<2;hand++)if(networkBeams.TryGetValue((id,hand),out var beam)){if(beam.Line!=null)MayhemSwarm.DestroyOwned(beam.Line.gameObject);networkBeams.Remove((id,hand));} }
        void InterpolatePeers()
        {
            float renderTime=Time.unscaledTime-PeerInterpolationDelay;
            foreach(var peer in peers.Values)
            {
                var samples=peer.Samples;if(samples.Count==0)continue;
                // Find the two received poses around renderTime and blend between them; hold the newest if packets are late.
                PeerSample a=samples[0],b=a;float t=0;
                if(renderTime>=samples[samples.Count-1].Time){a=b=samples[samples.Count-1];}
                else if(renderTime>samples[0].Time)
                    for(int i=1;i<samples.Count;i++)if(samples[i].Time>=renderTime){a=samples[i-1];b=samples[i];t=Mathf.InverseLerp(a.Time,b.Time,renderTime);break;}
                peer.Head.SetPositionAndRotation(Vector3.Lerp(a.Head,b.Head,t),Quaternion.Slerp(a.HeadQ,b.HeadQ,t));
                peer.Left.Root.SetPositionAndRotation(Vector3.Lerp(a.Left,b.Left,t),Quaternion.Slerp(a.LeftQ,b.LeftQ,t));
                peer.Right.Root.SetPositionAndRotation(Vector3.Lerp(a.Right,b.Right,t),Quaternion.Slerp(a.RightQ,b.RightQ,t));
                peer.Body.SetPositionAndRotation(peer.Head.position+Vector3.down*.5f,Quaternion.Euler(0,peer.Head.rotation.eulerAngles.y,0));
                if(peer.Tag!=null&&view!=null)
                {
                    // Above the helmet, facing the viewer, and a little larger far away so it stays readable.
                    var tagPosition=peer.Head.position+Vector3.up*.32f;var toTag=tagPosition-view.position;float distance=toTag.magnitude;
                    peer.Tag.transform.SetPositionAndRotation(tagPosition,distance>.01f?Quaternion.LookRotation(toTag,Vector3.up):Quaternion.identity);
                    peer.Tag.transform.localScale=Vector3.one*Mathf.Clamp(distance/5f,1f,3f);
                }
            }
        }
        public void ClearPeers() { foreach(var peer in peers.Values) if(peer.Root!=null) MayhemSwarm.DestroyOwned(peer.Root.gameObject);peers.Clear();foreach(var beam in networkBeams.Values)if(beam.Line!=null)MayhemSwarm.DestroyOwned(beam.Line.gameObject);networkBeams.Clear(); }
        public void ShowNetworkShot(Vector3 start,Vector3 end,WeaponKind kind,ulong actor=ulong.MaxValue,int hand=1)
        {
            if(kind!=WeaponKind.Rail){LaunchBolt(start,end,kind);return;}
            var key=(actor,hand);
            if(!networkBeams.TryGetValue(key,out var beam))
            {
                var line=new GameObject("Partner laser beam").AddComponent<LineRenderer>();line.transform.SetParent(transform,false);line.sharedMaterial=beamMaterial;line.positionCount=2;line.widthMultiplier=.16f;line.startColor=line.endColor=violet.color;line.numCapVertices=4;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                beam=new NetworkBeam{Line=line};networkBeams[key]=beam;
            }
            beam.Line.SetPosition(0,start);beam.Line.SetPosition(1,end);beam.Line.enabled=true;beam.Until=Time.time+.2f;
        }
        GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.layer = 2;
            go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localScale = scale;
            var collider = go.GetComponent<Collider>(); collider.enabled = false; MayhemSwarm.DestroyOwned(collider);
            var renderer = go.GetComponent<Renderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false;
            return go;
        }
        Material MakeMaterial(string name, Color color, bool emissive)
        {
            Shader shader = Shader.Find(emissive ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = name, color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .55f);
            materials.Add(material); return material;
        }
        void OnDisable()
        { if (!IsVR) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } }
        void OnDestroy()
        { Application.onBeforeRender -= BeforeRender; foreach(var hand in new[]{left,right})if(hand!=null&&hand.ScopeTexture!=null){hand.ScopeTexture.Release();MayhemSwarm.DestroyOwned(hand.ScopeTexture);} if(barrelMesh!=null) MayhemSwarm.DestroyOwned(barrelMesh); foreach (var material in materials) if (material != null) MayhemSwarm.DestroyOwned(material); }
    }
}





