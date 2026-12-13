using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using XRUsages=UnityEngine.XR.CommonUsages;
namespace MayhemVR
{
    /// <summary>
    /// The local player's race car: arcade physics, a steering wheel you grab (GRIP) and turn with your hands, gas on the right
    /// trigger, brake / reverse on the left trigger, A to fire rockets, X to drop mines, B or Y to get back on the track. The VR rig rides
    /// in the seat (yaw only, so slopes do not tilt your view). Also draws the other players' cars, the boost pads,
    /// rocket and mine effects, and the dashboard (place, lap, lap times, weapon, countdown and the controls hint).
    /// </summary>
    public sealed class MayhemRaceDriver:MonoBehaviour
    {
        const float MaxSpeed=44,BoostSpeed=88,Accel=17,BrakeDecel=24,ReverseSpeed=10,WheelLock=135,RimRadius=.18f,Wheelbase=3f,Rest=.6f,Spring=13000,Damper=2400;
        const int Mask=~(1<<2);const float RideHeight=.42f;
        // Driver's eye inside the race car models: above the bonnet (which tops out at .84 here) and under the roof (1.27),
        // just behind the windscreen. The track's own seat is for the plain box car.
        static readonly Vector3 PackSeat=new Vector3(-.4f,1.08f,.45f);
        Vector3 Seat=>track.carPrefabs!=null&&track.carPrefabs.Length>0?PackSeat:track.seat;
        static readonly Vector3 BodySize=new Vector3(2.1f,.8f,4.7f);
        static readonly Vector2[] Corners={new Vector2(-.9f,-1.5f),new Vector2(.9f,-1.5f),new Vector2(-.9f,1.45f),new Vector2(.9f,1.45f)};
        MayhemGame game;MayhemRaceTrack track;
        Rigidbody body;Transform car,wheelSpin,wheelFrame;readonly List<Transform> carWheels=new List<Transform>();readonly List<Quaternion> wheelRest=new List<Quaternion>();readonly List<bool> wheelFront=new List<bool>();
        int modelIndex=-1;float steer,wheelAngle,throttle,brake,boostUntil,padCooldown,wheelSpinAngle,speed,upsideSince,lastHands=-99;readonly bool[] holding=new bool[2];readonly Transform[] controlHands=new Transform[2];readonly bool[] controlGrips=new bool[2];float previousHandAngle;int previousHeld;readonly List<Renderer> rim=new List<Renderer>();int rimState=-1;
        // While you squeeze GRIP the visible hand is glued to the rim and turns with the wheel; the input still comes
        // from the physical controller pose, so the wheel cannot feed back into itself.
        readonly bool[] handGrabbed=new bool[2];readonly Vector3[] grabRimPoint=new Vector3[2];readonly Quaternion[] grabHandRotation=new Quaternion[2];readonly Vector3[] handSample=new Vector3[2];
        readonly List<Transform> turnSigns=new List<Transform>();bool signsBuilt;Mesh turnArrowMesh;
        static readonly Color[] SignColors={new Color(.2f,1f,1f),new Color(1f,.85f,.15f),new Color(1f,.25f,.8f),new Color(.45f,1f,.3f)};
        
        Vector3 headCalibration;float yawCalibration;AudioSource engineSource,sfxSource;float rpm,gasInput,lastBeep=-1,crashAt;Vector3 lastVelocity;bool parked=true,calibrate=true,firePressed,resetPressed,greenShown;
        Canvas dash,hint,hud,mini;readonly List<RectTransform> miniRoad=new List<RectTransform>(),miniCars=new List<RectTransform>();RectTransform miniSelf,miniFinish;Text hudLine,dashPlace,dashTimes,dashItem,dashSpeed,dashNotice,hintText;float noticeUntil;int shownLap=-1;bool shownOut,shownFinish;float lastTimer;
        Transform carModelCache;
        // The terrain tile under this point (scenes can have several), not just the "active" one.
        static Terrain TerrainUnder(Vector3 p){foreach(var t in Terrain.activeTerrains){if(t==null||t.terrainData==null)continue;var o=t.transform.position;var size=t.terrainData.size;if(p.x>=o.x&&p.x<=o.x+size.x&&p.z>=o.z&&p.z<=o.z+size.z)return t;}return null;}
        sealed class Remote{public Transform modelT;public BoxCollider box;public AudioSource engine;public Transform root,tag;public Text tagText;public float tagRefresh;public Rigidbody body;public int model=-1;public Vector3 target;public Quaternion targetQ;public float seen,speed,steer,spin,changedAt;public Vector3 velocity;public readonly List<Transform> wheels=new List<Transform>();public readonly List<Quaternion> rest=new List<Quaternion>();public readonly List<bool> front=new List<bool>();}
        readonly Dictionary<ulong,Remote> remotes=new Dictionary<ulong,Remote>();readonly List<ulong> stale=new List<ulong>();
        readonly List<Transform> pads=new List<Transform>();Material padMaterial;bool ownPadMaterial;
        sealed class Effect{public Transform t;public MayhemRaceShot shot;public float start;public LineRenderer trail;}
        readonly List<Effect> effects=new List<Effect>();int shotCursor;
        readonly Dictionary<Color,Material> materials=new Dictionary<Color,Material>();
        public void Initialize(MayhemGame owner){game=owner;}
        public bool Driving=>car!=null;
        Material Mat(Color color){if(!materials.TryGetValue(color,out var m)){m=new Material(Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Color")){color=color,enableInstancing=true};materials[color]=m;}return m;}
        GameObject Shape(Transform parent,string name,PrimitiveType type,Vector3 position,Vector3 scale,Color color)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.layer=2;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;
            var collider=go.GetComponent<Collider>();collider.enabled=false;Discard(collider);var r=go.GetComponent<Renderer>();r.sharedMaterial=Mat(color);r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;return go;
        }
        // The editor's cockpit preview builds these pieces outside play mode, where only DestroyImmediate is allowed.
        static void Discard(Object o){if(Application.isPlaying)Destroy(o);else DestroyImmediate(o);}
        static void SetLayer(Transform t){t.gameObject.layer=2;foreach(Transform child in t)SetLayer(child);}
        MayhemFighter Fighter(ulong id){foreach(var f in game.RaceFighters)if(f.id==id)return f;return null;}
        int CarIndex(ulong id){int slot=0;foreach(var f in game.RaceFighters)if(f.id<id)slot++;return slot;}
        Color CarColour(ulong id){var f=Fighter(id);if(f==null)return Color.white;return game.RaceTeams?MayhemTeamVisuals.ColorFor(f.team):MayhemTeamVisuals.ColorFor(CarIndex(id)%4);}
        // ------------------------------------------------------------ Life cycle
        void Update()
        {
            if(game==null)return;
            if(!game.RaceActive){if(car!=null||remotes.Count>0||pads.Count>0)Teardown();return;}
            if(track!=game.RaceTrack){Teardown();track=game.RaceTrack;}
            if(pads.Count==0)BuildPads();
            if(!signsBuilt)BuildTurnSigns();
            if(car==null){var f=game.LocalFighter;if(f!=null)Place(f.spawn,f.spawnYaw);else return;}
            game.Player.SetDrivingHands(true);
            ReadControls();UpdateRemotes();UpdatePads();UpdateEffects();UpdateDash();AnimateCar();CheckStuck();if(mirrorCam!=null)mirrorCam.enabled=Time.frameCount%2==0;
        }
        void Teardown()
        {
            if(car!=null)Destroy(car.gameObject);car=null;body=null;carWheels.Clear();wheelRest.Clear();wheelFront.Clear();modelIndex=-1;
            foreach(var r in remotes.Values)if(r.root!=null)Destroy(r.root.gameObject);remotes.Clear();
            foreach(var p in pads)if(p!=null)Destroy(p.gameObject);pads.Clear();
            foreach(var s in turnSigns)if(s!=null)Destroy(s.gameObject);turnSigns.Clear();signsBuilt=false;
            if(ownPadMaterial&&padMaterial!=null)Destroy(padMaterial);padMaterial=null;ownPadMaterial=false;
            foreach(var e in effects)if(e.t!=null)Destroy(e.t.gameObject);effects.Clear();
            if(game!=null&&game.Player!=null){game.Player.SetDrivingHands(false);game.Player.UnlockHand(0);game.Player.UnlockHand(1);}track=null;shownLap=-1;shownOut=shownFinish=greenShown=false;
        }
        void OnDestroy(){Teardown();if(turnArrowMesh!=null)Destroy(turnArrowMesh);if(mirrorTexture!=null){mirrorTexture.Release();Destroy(mirrorTexture);}if(mirrorMaterial!=null)Destroy(mirrorMaterial);foreach(var m in materials.Values)Destroy(m);if(ownPadMaterial&&padMaterial!=null)Destroy(padMaterial);}
        /// <summary>Puts the car on the grid or back on the track (the host moved this player's spawn).</summary>
        public void Place(Vector3 ground,float yaw)
        {
            if(game==null||!game.RaceActive)return;track=game.RaceTrack;EnsureCar();
            var rotation=Quaternion.Euler(0,yaw,0);var position=ground+Vector3.up*(RideHeight+.05f);
            body.position=position;body.rotation=rotation;car.SetPositionAndRotation(position,rotation);body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;
            Physics.SyncTransforms();wheelAngle=steer=0;calibrate=true;upsideSince=0;
        }
        void EnsureCar()
        {
            int wanted=CarIndex(game.LocalId);
            if(car!=null&&modelIndex==wanted)return;
            if(car==null)
            {
                var go=new GameObject("Your race car");go.layer=2;car=go.transform;
                body=go.AddComponent<Rigidbody>();body.mass=1000;body.linearDamping=0;body.angularDamping=1.5f;body.interpolation=RigidbodyInterpolation.Interpolate;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                ownBox=go.AddComponent<BoxCollider>();var box=ownBox;box.size=BodySize;box.center=new Vector3(0,.15f,0);box.sharedMaterial=new PhysicsMaterial("Car body"){dynamicFriction=.05f,staticFriction=.05f,bounciness=.15f,frictionCombine=PhysicsMaterialCombine.Minimum};
                body.centerOfMass=new Vector3(0,-.35f,0);
                go.AddComponent<MayhemRaceCrashGuard>().driver=this;
                BuildWheel();BuildDash();BuildMirror();
                engineSource=go.AddComponent<AudioSource>();engineSource.clip=EngineClip;engineSource.loop=true;engineSource.spatialBlend=0;engineSource.playOnAwake=false;engineSource.Play();
                sfxSource=go.AddComponent<AudioSource>();sfxSource.spatialBlend=0;sfxSource.playOnAwake=false;
            }
            var old=car.Find("Car model");if(old!=null){old.name="Old car model";Destroy(old.gameObject);}carModelCache=null;
            modelIndex=wanted;BuildModel(car,modelIndex,CarColour(game.LocalId),carWheels,wheelRest,wheelFront);
        }
        void BuildModel(Transform parent,int index,Color colour,List<Transform> wheels,List<Quaternion> rest,List<bool> front)
        {
            wheels.Clear();rest.Clear();front.Clear();
            var holder=new GameObject("Car model").transform;holder.SetParent(parent,false);holder.gameObject.layer=2;
            var prefabs=track.carPrefabs;GameObject model=null;
            if(prefabs!=null&&prefabs.Length>0&&prefabs[index%prefabs.Length]!=null)model=Instantiate(prefabs[index%prefabs.Length],holder);
            if(model!=null)
            {
                foreach(var c in model.GetComponentsInChildren<Collider>(true))Destroy(c);
                SetLayer(model.transform);model.transform.localPosition=Vector3.zero;model.transform.localRotation=Quaternion.Euler(0,track.modelFacesBack?180:0,0);
                bool any=false;var bounds=new Bounds();
                foreach(var r in model.GetComponentsInChildren<Renderer>()){var b=r.bounds;var a=holder.InverseTransformPoint(b.min);var z=holder.InverseTransformPoint(b.max);var local=new Bounds((a+z)*.5f,new Vector3(Mathf.Abs(z.x-a.x),Mathf.Abs(z.y-a.y),Mathf.Abs(z.z-a.z)));if(!any){bounds=local;any=true;}else bounds.Encapsulate(local);}
                if(any){var scale=Mathf.Clamp(4.9f/Mathf.Max(.5f,bounds.size.z),.2f,5f);if(Mathf.Abs(scale-1)<.25f)scale=1;model.transform.localScale*=scale;bounds=new Bounds(bounds.center*scale,bounds.size*scale);model.transform.localPosition=new Vector3(-bounds.center.x,-RideHeight-bounds.min.y,-bounds.center.z);}
                // The prefab's own origin and non-uniform scale can leave the wheels a few centimetres off the parent's
                // origin (the pack cars sat visibly above the road). Measure the real lowest vertex in the holder's frame
                // and drop the model so its wheels are exactly RideHeight below the car's origin, like the player's car.
                float lowest=float.MaxValue;
                foreach(var r in model.GetComponentsInChildren<Renderer>())
                {
                    var lb=r.localBounds;
                    for(int c=0;c<8;c++)
                    {
                        var corner=new Vector3((c&1)==0?lb.min.x:lb.max.x,(c&2)==0?lb.min.y:lb.max.y,(c&4)==0?lb.min.z:lb.max.z);
                        lowest=Mathf.Min(lowest,holder.InverseTransformPoint(r.transform.TransformPoint(corner)).y);
                    }
                }
                if(lowest<float.MaxValue){var p=model.transform.localPosition;p.y+=-RideHeight-lowest;model.transform.localPosition=p;}
                foreach(var t in model.GetComponentsInChildren<Transform>())if(t.name.ToLowerInvariant().StartsWith("wheel")){wheels.Add(t);rest.Add(t.localRotation);front.Add(holder.InverseTransformPoint(t.position).z>0);}
            }
            else
            {
                Shape(holder,"Body",PrimitiveType.Cube,new Vector3(0,-.1f,0),new Vector3(1.9f,.5f,4.4f),colour);Shape(holder,"Cockpit",PrimitiveType.Sphere,new Vector3(0,.25f,-.3f),new Vector3(1,.5f,1.4f),new Color(.1f,.12f,.15f));
                for(int i=0;i<4;i++){var w=Shape(holder,"Wheel",PrimitiveType.Cylinder,new Vector3(Corners[i].x*1.05f,-.25f,Corners[i].y),new Vector3(.7f,.15f,.7f),new Color(.05f,.05f,.06f));w.transform.localRotation=Quaternion.Euler(0,0,90);wheels.Add(w.transform);rest.Add(w.transform.localRotation);front.Add(Corners[i].y>0);}
            }
            // Your own car from the driver's seat: you sit in the same car everyone else sees, with its mirrors and wings
            // in view. The model is a hollow shell drawn from outside only, and its bonnet slopes away below the cowl, so
            // from the seat you'd look straight through to the wheels and bumper: a dashboard, door trims, roof lining and
            // windscreen pillars close it in like a real cabin.
            if(parent==car&&model!=null)
            {
                var paint=Paint(model,colour);
                // From the seat you'd see the inside of the pack body: keep only its shadow, the cabin below is the car.
                foreach(var r in model.GetComponentsInChildren<Renderer>())r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                BuildCabin(holder,paint);
            }
            // Coloured light bar so you can tell the cars (and teams) apart at a glance.
            Shape(holder,"Player light bar",PrimitiveType.Cube,new Vector3(0,1.33f,-.65f),new Vector3(.9f,.1f,.18f),colour);
            Shape(holder,"Player antenna",PrimitiveType.Cylinder,new Vector3(.5f,1.25f,-1.6f),new Vector3(.03f,.55f,.03f),new Color(.1f,.1f,.1f));
            Shape(holder,"Player pennant",PrimitiveType.Cube,new Vector3(.5f,1.72f,-1.75f),new Vector3(.02f,.22f,.3f),colour);
        }
        Transform speedNeedle,revNeedle;
        readonly Dictionary<string,Material> litMaterials=new Dictionary<string,Material>();
        /// <summary>A lit material (the cockpit needs shading; the rest of the race props are unlit).</summary>
        Material Lit(Color c,float smooth,float metal=0,Color emission=default)
        {
            var key=c+"|"+smooth+"|"+metal+"|"+emission;if(litMaterials.TryGetValue(key,out var m))return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard")){enableInstancing=true};
            m.SetColor("_BaseColor",c);m.color=c;m.SetFloat("_Smoothness",smooth);m.SetFloat("_Metallic",metal);
            if(emission.maxColorComponent>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",emission);m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;}
            litMaterials[key]=m;return m;
        }
        Material RimMat(int state)=>state==2?Lit(new Color(.08f,.2f,.1f),.45f,0,new Color(.15f,.8f,.3f)):state==1?Lit(new Color(.2f,.16f,.05f),.45f,0,new Color(.6f,.45f,.08f)):Lit(new Color(.06f,.06f,.065f),.4f);
        GameObject MeshShape(Transform parent,string name,Mesh mesh,Vector3 position,Quaternion rotation,Material material)
        {
            var go=new GameObject(name);go.layer=2;go.transform.SetParent(parent,false);go.transform.SetLocalPositionAndRotation(position,rotation);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;return go;
        }
        /// <summary>The bonnet surface (crowned, tapering to the nose) or one stripe on it (offset x, half width).</summary>
        static Mesh Bonnet(float stripeX,float stripeHalf,bool full)
        {
            const float z0=1.2f,z1=2.45f;int nx=full?16:3,nz=18;var v=new List<Vector3>();var t=new List<int>();
            float Width(float f)=>Mathf.Lerp(.92f,.8f,f*f);
            float Top(float x,float f){float w=Width(f);float u=Mathf.Clamp01(Mathf.Abs(x)/w);float nose=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,1,f));return .8f-.12f*f-.2f*nose*nose+.045f*(1-u*u)-.04f*Mathf.Pow(u,6);}
            for(int k=0;k<=nz;k++){float f=k/(float)nz;float z=Mathf.Lerp(z0,z1,f);float w=Width(f);
                for(int i=0;i<=nx;i++){float x=full?Mathf.Lerp(-w,w,i/(float)nx):stripeX*w/.92f+Mathf.Lerp(-stripeHalf,stripeHalf,i/(float)nx);v.Add(new Vector3(x,Top(x,f)+(full?0:.004f),z));}}
            for(int k=0;k<nz;k++)for(int i=0;i<nx;i++){int a=k*(nx+1)+i,b=a+nx+1;t.AddRange(new[]{a,b,a+1,a+1,b,b+1});}
            if(full)
            {
                // Wings down the sides and a face under the rear lip, so you can't see into the body.
                foreach(int side in new[]{-1,1}){int start=v.Count;for(int k=0;k<=nz;k++){float f=k/(float)nz;float z=Mathf.Lerp(z0,z1,f);float x=side*Width(f);v.Add(new Vector3(x,Top(x,f),z));v.Add(new Vector3(x,.38f,z));}
                    for(int k=0;k<nz;k++){int a=start+k*2;if(side>0)t.AddRange(new[]{a,a+1,a+2,a+2,a+1,a+3});else t.AddRange(new[]{a,a+2,a+1,a+2,a+3,a+1});}}
                int back=v.Count;for(int i=0;i<=nx;i++){var p=v[nz*(nx+1)+i];v.Add(p);v.Add(new Vector3(p.x,.38f,p.z));}
                for(int i=0;i<nx;i++){int a=back+i*2;t.AddRange(new[]{a,a+2,a+1,a+2,a+3,a+1});}
            }
            var m=new Mesh{name=full?"Bonnet":"Stripe"};m.SetVertices(v);m.SetTriangles(t,0);m.RecalculateNormals();m.RecalculateBounds();return DoubleSided(m);
        }
        static Mesh Torus(float radius,float tube,int around,int sides)
        {
            var v=new List<Vector3>();var n=new List<Vector3>();var t=new List<int>();
            for(int i=0;i<=around;i++){float a=i*Mathf.PI*2/around;var c=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                for(int j=0;j<=sides;j++){float b=j*Mathf.PI*2/sides;var dir=c*Mathf.Cos(b)+Vector3.forward*Mathf.Sin(b);v.Add(c*radius+dir*tube);n.Add(dir);}}
            for(int i=0;i<around;i++)for(int j=0;j<sides;j++){int a0=i*(sides+1)+j,a1=a0+sides+1;t.AddRange(new[]{a0,a0+1,a1,a1,a0+1,a1+1});}
            var m=new Mesh{name="Torus"};m.SetVertices(v);m.SetNormals(n);m.SetTriangles(t,0);m.RecalculateBounds();FixWinding(m);return m;
        }
        /// <summary>A shape swept sideways: the profile is (z,y) points; the ends curve back by wrap, like a wraparound dash.</summary>
        static Mesh Loft(Vector2[] profile,float halfWidth,float wrap,int steps)
        {
            var v=new List<Vector3>();var t=new List<int>();int k=profile.Length;
            for(int i=0;i<=steps;i++){float x=Mathf.Lerp(-halfWidth,halfWidth,i/(float)steps);float back=wrap*(x/halfWidth)*(x/halfWidth);foreach(var p in profile)v.Add(new Vector3(x,p.y,p.x-back));}
            for(int i=0;i<steps;i++)for(int j=0;j<k-1;j++){int a0=i*k+j,a1=a0+k;t.AddRange(new[]{a0,a1,a0+1,a0+1,a1,a1+1});}
            var m=new Mesh{name="Loft"};m.SetVertices(v);m.SetTriangles(t,0);m.RecalculateNormals();m.RecalculateBounds();return DoubleSided(m);
        }
        // Torus winding follows its normals; lofts are drawn from both sides (you see some of them from behind).
        static void FixWinding(Mesh m){var v=m.vertices;var n=m.normals;var t=m.triangles;for(int i=0;i<t.Length;i+=3){var f=Vector3.Cross(v[t[i+1]]-v[t[i]],v[t[i+2]]-v[t[i]]);if(Vector3.Dot(f,n[t[i]])<0){(t[i+1],t[i+2])=(t[i+2],t[i+1]);}}m.triangles=t;}
        static Mesh DoubleSided(Mesh m)
        {
            var v=m.vertices;var n=m.normals;var t=m.triangles;int c=v.Length;var v2=new Vector3[c*2];var n2=new Vector3[c*2];var t2=new int[t.Length*2];
            for(int i=0;i<c;i++){v2[i]=v[i];v2[i+c]=v[i];n2[i]=n[i];n2[i+c]=-n[i];}
            for(int i=0;i<t.Length;i+=3){t2[i]=t[i];t2[i+1]=t[i+1];t2[i+2]=t[i+2];t2[t.Length+i]=t[i]+c;t2[t.Length+i+1]=t[i+2]+c;t2[t.Length+i+2]=t[i+1]+c;}
            m.vertices=v2;m.normals=n2;m.triangles=t2;m.RecalculateBounds();return m;
        }
        Material Box(Transform parent,string name,Vector3 position,Vector3 size,Material material,float pitch=0)
        {
            var go=Shape(parent,name,PrimitiveType.Cube,position,size,Color.white);go.transform.localRotation=Quaternion.Euler(pitch,0,0);go.GetComponent<Renderer>().sharedMaterial=material;return material;
        }
        /// <summary>
        /// The inside of your own car. The pack model is a hollow shell drawn from outside only, so this adds what you'd
        /// see from the seat of an open-top car: a long painted bonnet with stripes running out from the wheel, two gauges
        /// (live speed and revs) set into it, a centre console and door cards. Positions are in the car's frame and fit
        /// the pack cars.
        /// </summary>
        const float z1Front=2.45f;
        void BuildCabin(Transform holder,Color paint)
        {
            var plastic=Lit(new Color(.09f,.09f,.1f),.28f);var soft=Lit(new Color(.16f,.16f,.17f),.15f);
            var painted=Lit(paint,.8f,.25f);var chrome=Lit(new Color(.8f,.8f,.82f),.9f,1);var carpet=Lit(new Color(.06f,.06f,.065f),0);
            // Open top: no dash, just a long glossy bonnet in the car's paint running out from the wheel, with racing
            // stripes and wings that drop down to hide the hollow inside of the body.
            var stripe=Lit(Color.Lerp(paint,Color.white,.85f),.85f,.2f);
            MeshShape(holder,"Bonnet",Bonnet(0,0,true),Vector3.zero,Quaternion.identity,Lit(paint,.85f,.3f));
            foreach(int side in new[]{-1,1})MeshShape(holder,"Bonnet stripe",Bonnet(side*.2f,.075f,false),Vector3.zero,Quaternion.identity,stripe);
            // Low flat dash across the car, ending where the short bonnet starts.
            Box(holder,"Dash",new Vector3(0,.62f,1.02f),new Vector3(1.9f,.32f,.36f),plastic);
            Box(holder,"Dash top",new Vector3(0,.785f,1.02f),new Vector3(1.86f,.012f,.34f),soft);
            Box(holder,"Bonnet lip",new Vector3(0,.8f,1.205f),new Vector3(1.7f,.02f,.03f),chrome);
            Box(holder,"Grille",new Vector3(0,.48f,z1Front+.002f),new Vector3(.9f,.14f,.02f),plastic);
            foreach(int side in new[]{-1,1})
            {
                var lamp=Shape(holder,"Headlight",PrimitiveType.Cylinder,new Vector3(side*.6f,.52f,z1Front+.01f),new Vector3(.2f,.012f,.2f),Color.white);lamp.transform.localRotation=Quaternion.Euler(90,0,0);lamp.GetComponent<Renderer>().sharedMaterial=Lit(new Color(.9f,.9f,.8f),.9f,0,new Color(.8f,.8f,.6f));
                // Side mirrors level with the wheel.
                var arm=new Vector3(side*1f,.86f,.98f);Box(holder,"Mirror arm",arm-new Vector3(side*.05f,.04f,0),new Vector3(.1f,.03f,.04f),plastic);
                Box(holder,"Side mirror",arm+new Vector3(side*.06f,.05f,0),new Vector3(.2f,.13f,.06f),painted);
                Box(holder,"Side mirror glass",arm+new Vector3(side*.06f,.05f,-.032f),new Vector3(.17f,.1f,.005f),Lit(new Color(.55f,.7f,.85f),.95f,1));
            }
            // Gauges flat on the dash to the right of the wheel.
            var pod=new GameObject("Gauges").transform;pod.SetParent(holder,false);pod.localPosition=new Vector3(.02f,.8f,.95f);pod.localRotation=Quaternion.Euler(62,-12,0);pod.localScale=Vector3.one*1.1f;pod.gameObject.layer=2;
            Box(pod,"Gauge panel",new Vector3(0,0,.006f),new Vector3(.38f,.15f,.01f),plastic);
            var face=Lit(new Color(.02f,.02f,.03f),.6f,0,new Color(.02f,.05f,.09f));var glow=Lit(new Color(.3f,.6f,1f),.5f,0,new Color(.35f,.75f,1.3f));var needleMat=Lit(new Color(1,.25f,.1f),.5f,0,new Color(1.6f,.35f,.1f));
            foreach(int side in new[]{-1,1})
            {
                var dial=new GameObject(side<0?"Speedometer":"Rev counter").transform;dial.SetParent(pod,false);dial.localPosition=new Vector3(side*.09f,-.004f,-.004f);dial.localScale=Vector3.one*.78f;dial.gameObject.layer=2;
                var disc=Shape(dial,"Face",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.14f,.002f,.14f),Color.white);disc.transform.localRotation=Quaternion.Euler(90,0,0);disc.GetComponent<Renderer>().sharedMaterial=face;
                MeshShape(dial,"Bezel",Torus(.072f,.006f,28,6),Vector3.zero,Quaternion.identity,chrome);
                for(int i=0;i<=8;i++){float a=(120-i*30)*Mathf.Deg2Rad;var tick=Shape(dial,"Tick",PrimitiveType.Cube,new Vector3(Mathf.Sin(a)*-.055f,Mathf.Cos(a)*.055f,-.002f),new Vector3(.004f,.014f,.002f),Color.white);tick.transform.localRotation=Quaternion.Euler(0,0,(120-i*30));tick.GetComponent<Renderer>().sharedMaterial=i>=7&&side>0?needleMat:glow;}
                var pivot=new GameObject("Needle").transform;pivot.SetParent(dial,false);pivot.localPosition=new Vector3(0,0,-.004f);pivot.gameObject.layer=2;
                Shape(pivot,"Needle",PrimitiveType.Cube,new Vector3(0,.025f,0),new Vector3(.004f,.052f,.002f),Color.white).GetComponent<Renderer>().sharedMaterial=needleMat;
                if(side<0)speedNeedle=pivot;else revNeedle=pivot;
            }
            // Centre console and the floor.
            MeshShape(holder,"Console",Loft(new[]{new Vector2(.05f,.02f),new Vector2(.05f,.42f),new Vector2(.1f,.44f),new Vector2(.7f,.46f),new Vector2(.84f,.5f),new Vector2(.86f,.46f),new Vector2(.86f,.02f)},.13f,0,2),Vector3.zero,Quaternion.identity,soft);
            Box(holder,"Gear lever",new Vector3(0,.55f,.45f),new Vector3(.025f,.14f,.025f),chrome);Box(holder,"Gear knob",new Vector3(0,.63f,.45f),new Vector3(.05f,.05f,.05f),plastic);
            Box(holder,"Cabin floor",new Vector3(0,.02f,.1f),new Vector3(1.95f,.04f,2.3f),carpet);Box(holder,"Footwell",new Vector3(0,.25f,1.2f),new Vector3(1.95f,.5f,.05f),carpet);
            // Door cards: padded trim, armrest, painted top rail with a chrome handle.
            foreach(int side in new[]{-1,1})
            {
                Box(holder,"Door card",new Vector3(side*.975f,.38f,.05f),new Vector3(.05f,.72f,2.1f),soft);
                Box(holder,"Door rail",new Vector3(side*.95f,.755f,.0f),new Vector3(.09f,.035f,2f),painted);
                Box(holder,"Armrest",new Vector3(side*.92f,.55f,.15f),new Vector3(.08f,.05f,.5f),plastic);
                Box(holder,"Door handle",new Vector3(side*.93f,.63f,.6f),new Vector3(.02f,.025f,.12f),chrome);
            }
        }
        static readonly Dictionary<Material,Color> paints=new Dictionary<Material,Color>();
        /// <summary>The car body's main paint colour (from its texture), for the parts of the cabin that are painted metal.</summary>
        static Color Paint(GameObject model,Color fallback)
        {
            Renderer body=null;foreach(var r in model.GetComponentsInChildren<Renderer>())if(!r.name.ToLowerInvariant().StartsWith("wheel")&&(body==null||r.bounds.size.sqrMagnitude>body.bounds.size.sqrMagnitude))body=r;
            var mat=body!=null?body.sharedMaterial:null;if(mat==null)return fallback;if(paints.TryGetValue(mat,out var got))return got;
            var colour=fallback;var tex=mat.mainTexture;
            if(tex!=null)
            {
                // Textures aren't readable on the headset: shrink it on the GPU and read that back.
                var rt=RenderTexture.GetTemporary(16,16,0);Graphics.Blit(tex,rt);var was=RenderTexture.active;RenderTexture.active=rt;
                var small=new Texture2D(16,16,TextureFormat.RGB24,false);small.ReadPixels(new Rect(0,0,16,16),0,0);RenderTexture.active=was;RenderTexture.ReleaseTemporary(rt);
                Color sum=Color.clear;int n=0;Color all=Color.clear;
                foreach(var c in small.GetPixels()){all+=c;Color.RGBToHSV(c,out _,out float sat,out float val);if(sat>.35f&&val>.2f){sum+=c;n++;}}
                Discard(small);colour=n>12?sum/n:all/256;colour.a=1;
            }
            colour*=mat.HasProperty("_BaseColor")?mat.GetColor("_BaseColor"):Color.white;colour.a=1;
            paints[mat]=colour;return colour;
        }
        Camera mirrorCam;RenderTexture mirrorTexture;Material mirrorMaterial;
        /// <summary>
        /// Rear-view mirror at the top middle of the view. A small camera behind the car's tail looks back into a
        /// low-res texture, redrawn every other frame to keep the Quest cost down; the picture is flipped like a mirror.
        /// </summary>
        void BuildMirror()
        {
            if(mirrorTexture!=null){if(mirrorCam!=null)mirrorCam.targetTexture=null;mirrorTexture.Release();Destroy(mirrorTexture);} // one per race car built, not one per race
            mirrorTexture=new RenderTexture(384,112,16){name="Rear-view mirror",antiAliasing=1};mirrorTexture.Create();
            var camGo=new GameObject("Rear-view camera");camGo.transform.SetParent(car,false);camGo.transform.localPosition=new Vector3(0,1.35f,-2.9f);camGo.transform.localRotation=Quaternion.Euler(6,180,0);
            mirrorCam=camGo.AddComponent<Camera>();mirrorCam.targetTexture=mirrorTexture;mirrorCam.stereoTargetEye=StereoTargetEyeMask.None;mirrorCam.fieldOfView=28;mirrorCam.nearClipPlane=.3f;mirrorCam.farClipPlane=160;mirrorCam.depth=-10;
            mirrorCam.cullingMask&=~(1<<5);var extra=mirrorCam.GetUniversalAdditionalCameraData();if(extra!=null){extra.renderShadows=false;extra.renderPostProcessing=false;extra.antialiasing=UnityEngine.Rendering.Universal.AntialiasingMode.None;}
            var mount=new GameObject("Mirror").transform;mount.SetParent(car,false);mount.localPosition=Seat+new Vector3(0,.24f,1.15f);mount.localRotation=Quaternion.Euler(-12,0,0);mount.gameObject.layer=2;
            Box(mount,"Mirror frame",new Vector3(0,0,.012f),new Vector3(.44f,.14f,.02f),Lit(new Color(.07f,.07f,.08f),.4f));
            var glass=GameObject.CreatePrimitive(PrimitiveType.Quad);glass.name="Mirror glass";glass.layer=2;glass.transform.SetParent(mount,false);glass.transform.localScale=new Vector3(.41f,.12f,1);
            Discard(glass.GetComponent<Collider>());var r=glass.GetComponent<Renderer>();r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            if(mirrorMaterial!=null)Destroy(mirrorMaterial);var m=mirrorMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Texture"));m.mainTexture=mirrorTexture;m.SetTexture("_BaseMap",mirrorTexture);m.color=Color.white;m.SetTextureScale("_BaseMap",new Vector2(-1,1));m.SetTextureOffset("_BaseMap",new Vector2(1,0));m.mainTextureScale=new Vector2(-1,1);m.mainTextureOffset=new Vector2(1,0);r.sharedMaterial=m;
        }
        void BuildWheel()
        {
            rim.Clear();rimState=-1;
            wheelFrame=new GameObject("Steering wheel").transform;wheelFrame.SetParent(car,false);wheelFrame.localPosition=Seat+new Vector3(0,-.33f,.33f);wheelFrame.localRotation=Quaternion.Euler(22,0,0);
            wheelSpin=new GameObject("Turning part").transform;wheelSpin.SetParent(wheelFrame,false);
            // Leather rim (one smooth ring), three brushed spokes and a centre boss in the car's colour.
            var rimGo=MeshShape(wheelSpin,"Rim",Torus(RimRadius,.019f,40,10),Vector3.zero,Quaternion.identity,RimMat(0));rim.Add(rimGo.GetComponent<Renderer>());
            var metal=Lit(new Color(.55f,.57f,.6f),.75f,.8f);
            for(int i=0;i<3;i++){float a=(i*120-90)*Mathf.Deg2Rad;var spoke=Shape(wheelSpin,"Spoke",PrimitiveType.Cube,new Vector3(Mathf.Cos(a)*.085f,Mathf.Sin(a)*.085f,.004f),new Vector3(.15f,.03f,.012f),Color.white);spoke.transform.localRotation=Quaternion.Euler(0,0,i*120-90);spoke.GetComponent<Renderer>().sharedMaterial=metal;}
            var boss=Shape(wheelSpin,"Hub",PrimitiveType.Cylinder,new Vector3(0,0,.006f),new Vector3(.075f,.012f,.075f),Color.white);boss.transform.localRotation=Quaternion.Euler(90,0,0);boss.GetComponent<Renderer>().sharedMaterial=Lit(new Color(.1f,.1f,.11f),.5f);
            var badge=Shape(wheelSpin,"Badge",PrimitiveType.Cylinder,new Vector3(0,0,-.002f),new Vector3(.035f,.004f,.035f),Color.white);badge.transform.localRotation=Quaternion.Euler(90,0,0);badge.GetComponent<Renderer>().sharedMaterial=Lit(new Color(.9f,.7f,.15f),.8f,.9f);
            var column=Shape(wheelFrame,"Column",PrimitiveType.Cylinder,new Vector3(0,0,.17f),new Vector3(.055f,.16f,.055f),Color.white);column.transform.localRotation=Quaternion.Euler(90,0,0);column.GetComponent<Renderer>().sharedMaterial=Lit(new Color(.07f,.07f,.08f),.3f);
        }
        // ------------------------------------------------------------ Controls
        static float XrAxis(XRNode node,InputFeatureUsage<float> usage){var d=InputDevices.GetDeviceAtXRNode(node);return d.isValid&&d.TryGetFeatureValue(usage,out float v)?v:0;}
        static bool XrButton(XRNode node,InputFeatureUsage<bool> usage){var d=InputDevices.GetDeviceAtXRNode(node);return d.isValid&&d.TryGetFeatureValue(usage,out bool v)&&v;}
        static Vector2 XrStick(XRNode node){var d=InputDevices.GetDeviceAtXRNode(node);return d.isValid&&d.TryGetFeatureValue(XRUsages.primary2DAxis,out Vector2 v)?v:Vector2.zero;}
#if ENABLE_INPUT_SYSTEM
        static float IsAxis(bool left,string name){var c=left?UnityEngine.InputSystem.XR.XRController.leftHand:UnityEngine.InputSystem.XR.XRController.rightHand;var a=c?.TryGetChildControl<UnityEngine.InputSystem.Controls.AxisControl>(name);return a!=null?a.ReadValue():0;}
        static bool IsButton(bool left,string name){var c=left?UnityEngine.InputSystem.XR.XRController.leftHand:UnityEngine.InputSystem.XR.XRController.rightHand;var b=c?.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>(name);return b!=null&&b.isPressed;}
#endif
        float Trigger(bool left){float v=XrAxis(left?XRNode.LeftHand:XRNode.RightHand,XRUsages.trigger);
#if ENABLE_INPUT_SYSTEM
            v=Mathf.Max(v,IsAxis(left,"trigger"));
#endif
            return v;}
        bool Grip(bool left){bool g=XrAxis(left?XRNode.LeftHand:XRNode.RightHand,XRUsages.grip)>.5f||XrButton(left?XRNode.LeftHand:XRNode.RightHand,XRUsages.gripButton);
#if ENABLE_INPUT_SYSTEM
            g|=IsAxis(left,"grip")>.5f||IsButton(left,"gripPressed");
#endif
            return g;}
        bool Primary(bool left){bool p=XrButton(left?XRNode.LeftHand:XRNode.RightHand,XRUsages.primaryButton);
#if ENABLE_INPUT_SYSTEM
            p|=IsButton(left,"primaryButton");
#endif
            return p;}
        bool Secondary(bool left){bool p=XrButton(left?XRNode.LeftHand:XRNode.RightHand,XRUsages.secondaryButton);
#if ENABLE_INPUT_SYSTEM
            p|=IsButton(left,"secondaryButton");
#endif
            return p;}
        float HandAngle(Vector3 world){var v=wheelFrame.InverseTransformPoint(world);return Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg;}
        void ReadControls()
        {
            var f=game.LocalFighter;bool menuOpen=game.Multiplayer!=null&&game.Multiplayer.MenuOpen;
            bool canDrive=game.RaceGreen&&f!=null&&f.Alive&&!f.raceOut&&!menuOpen;
            float gas=0,stop=0,stickSteer=0;bool fire=false,reset=false,fireA=false,fireX=false;var player=game.Player;
            if(player.IsVR)
            {
                // The pause menu needs the real controllers: let go of the wheel and give the pointer back.
                if(menuOpen){holding[0]=holding[1]=false;handGrabbed[0]=handGrabbed[1]=false;player.UnlockHand(0);player.UnlockHand(1);}
                gas=Trigger(false);stop=Trigger(true);fireA=Primary(false);fireX=Primary(true);fire=fireA||fireX;reset=Secondary(false)||Secondary(true);
                // Steering: grab the wheel rim with GRIP (one or both hands) and turn it like a real wheel. The rig is moved
                // into the seat first, so the hands are measured against where the car is this frame, even at full speed.
                // Once grabbed, the visible hand is magnetically locked to the rim and turns with it, so it never slides
                // off while the wheel spins. The wheel's own angle comes from the physical controller pose.
                SnapRig();
                controlHands[0]=player.LeftSelector;controlHands[1]=player.RightSelector;controlGrips[0]=Grip(true);controlGrips[1]=Grip(false);int near=0;
                var handPos=handSample;
                for(int h=0;h<2;h++)
                {
                    handPos[h]=player.TrackedHandPosition(h);
                    var v=wheelFrame.InverseTransformPoint(handPos[h]);float toRim=Mathf.Sqrt(Mathf.Pow(new Vector2(v.x,v.y).magnitude-RimRadius,2)+v.z*v.z);
                    bool close=controlHands[h].gameObject.activeInHierarchy&&toRim<.16f;if(close)near|=1<<h;
                    if(menuOpen||!controlGrips[h]){holding[h]=false;handGrabbed[h]=false;player.UnlockHand(h);}
                    else if(!holding[h]&&close)
                    {
                        holding[h]=true;handGrabbed[h]=true;player.PulseHand(h,.35f,.06f);
                        // Remember where on the rim the hand landed and how it was turned, in the wheel's turning frame.
                        var local=wheelSpin.InverseTransformPoint(handPos[h]);float radius=Mathf.Sqrt(local.x*local.x+local.y*local.y);
                        if(radius<.02f){local.x=RimRadius;local.y=0f;}else{local.x*=RimRadius/radius;local.y*=RimRadius/radius;}
                        grabRimPoint[h]=new Vector3(local.x,local.y,Mathf.Clamp(local.z,-.06f,.06f));
                        grabHandRotation[h]=Quaternion.Inverse(wheelSpin.rotation)*player.TrackedHandRotation(h);
                    }
                }
                int held=(holding[0]?1:0)+(holding[1]?2:0);
                if(held!=0)
                {
                    lastHands=Time.time;
                    Vector3 a=wheelFrame.InverseTransformPoint(handPos[0]),b=wheelFrame.InverseTransformPoint(handPos[1]);
                    float angle=held==3?Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg:HandAngle(handPos[held==1?0:1]);
                    if(held==previousHeld)wheelAngle=Mathf.Clamp(wheelAngle-Mathf.DeltaAngle(previousHandAngle,angle),-WheelLock,WheelLock);
                    previousHandAngle=angle;
                }
                else wheelAngle=Mathf.MoveTowards(wheelAngle,0,90*Time.deltaTime); // let go: the wheel slowly centres itself
                previousHeld=held;
                // The rim lights up when a hand can grab it, and turns green while held.
                int state=held!=0?2:near!=0?1:0;if(state!=rimState){rimState=state;var m=RimMat(state);foreach(var r in rim)if(r!=null)r.sharedMaterial=m;}
                if(canDrive&&held==0&&Time.time-lastHands>4&&Mathf.Abs(speed)<3&&Time.time>=noticeUntil)Notice("GRAB THE WHEEL",new Color(1,.85f,.2f),1);
            }
            else
            {
#if ENABLE_INPUT_SYSTEM
                var k=Keyboard.current;
                if(k!=null)
                {
                    gas=k.wKey.isPressed||k.upArrowKey.isPressed?1:0;stop=k.sKey.isPressed||k.downArrowKey.isPressed?1:0;stickSteer=(k.dKey.isPressed||k.rightArrowKey.isPressed?1:0)-(k.aKey.isPressed||k.leftArrowKey.isPressed?1:0);
                    fire=k.spaceKey.isPressed||k.fKey.isPressed;reset=k.rKey.isPressed||k.backspaceKey.isPressed;
                }
#endif
                wheelAngle=Mathf.MoveTowards(wheelAngle,stickSteer*WheelLock,(Mathf.Abs(stickSteer)>.1f?300:260)*Time.deltaTime);
            }
            float s=wheelAngle/120f;steer=Mathf.Abs(wheelAngle)<3?0:Mathf.Clamp(s,-1,1);
            gasInput=gas;throttle=canDrive?gas:0;brake=canDrive?stop:0;parked=!canDrive;
            // A (right hand) shoots rockets forward, X (left hand) drops mines behind; the keyboard's fire key does either.
            if(fire&&!firePressed&&canDrive)
            {
                bool keyboard=!fireA&&!fireX;bool mine=fireX||keyboard&&f.raceRockets==0;
                if(mine?f.raceMines>0:f.raceRockets>0){game.RequestRaceFire(mine?WeaponKind.Mine:WeaponKind.Rocket);player.PulseHand(mine?0:1,.4f,.1f);}
                else if(f.raceRockets+f.raceMines>0)Notice(mine?"NO MINES - A fires a rocket":"NO ROCKETS - X drops a mine",new Color(1,.85f,.2f),1.2f);
            }
            firePressed=fire;
            if(reset&&!resetPressed&&canDrive)BackOnTrack();
            resetPressed=reset;
            wheelSpin.localRotation=Quaternion.Euler(0,0,-wheelAngle);
            // Glue a gripping hand to its spot on the rim, after the wheel has been turned this frame.
            if(player.IsVR&&!menuOpen)
                for(int h=0;h<2;h++)
                {
                    if(holding[h])player.LockHand(h,wheelSpin.TransformPoint(grabRimPoint[h]),wheelSpin.rotation*grabHandRotation[h]);
                    else if(handGrabbed[h]){handGrabbed[h]=false;player.UnlockHand(h);}
                }
        }
        void BackOnTrack(){int i=track.Nearest(car.position,out _);Place(track.Point(i),track.Yaw(i));game.RaceNotice("Back on the track",Color.cyan);}
        void CheckStuck()
        {
            if(!game.RaceGreen)return;bool upside=Vector3.Dot(car.up,Vector3.up)<.35f&&body.linearVelocity.magnitude<4;
            if(upside){if(upsideSince<=0)upsideSince=Time.time;else if(Time.time-upsideSince>2.5f)BackOnTrack();}else upsideSince=0;
            var terrain=TerrainUnder(car.position);if(terrain!=null&&car.position.y<terrain.SampleHeight(car.position)+terrain.transform.position.y-6)BackOnTrack();
            else if(car.position.y<track.resetBelow)BackOnTrack();
            else{int near=track.Nearest(car.position,out float off);if(off<track.roadWidth*2&&car.position.y<track.Point(near).y-12)BackOnTrack();} // fell off a raised road
        }
        // ------------------------------------------------------------ Physics
        BoxCollider ownBox;
        /// <summary>
        /// Other cars are triggers to the physics engine: their positions arrive in steps from the network, and a solid
        /// kinematic box jumping into yours made the engine push you out hard enough to fly off the track. Instead an
        /// overlap gives a sideways nudge: you're moved clear and lose the speed you had into them, never upward.
        /// </summary>
        void BumpOtherCars()
        {
            if(ownBox==null)return;
            foreach(var r in remotes.Values)
            {
                if(r.box==null||r.root==null||(r.root.position-body.position).sqrMagnitude>36)continue;
                if(!Physics.ComputePenetration(ownBox,body.position,body.rotation,r.box,r.root.position,r.root.rotation,out var dir,out float depth))continue;
                dir.y=0;if(dir.sqrMagnitude<1e-4f)dir=Vector3.ProjectOnPlane(body.position-r.root.position,Vector3.up);if(dir.sqrMagnitude<1e-4f)continue;dir.Normalize();
                body.position+=dir*Mathf.Min(depth,.5f)*.6f;
                var v=body.linearVelocity;var them=r.velocity;them.y=0;float closing=Vector3.Dot(v-them,dir);
                if(closing<0){v-=dir*closing*1.25f;}
                v+=dir*Mathf.Clamp(depth*4,0,2.5f);
                if(v.y>1)v.y=1;body.linearVelocity=v;body.angularVelocity=new Vector3(body.angularVelocity.x*.5f,body.angularVelocity.y,body.angularVelocity.z*.5f);
                lastBump=Time.time;
            }
        }
        float lastBump=-9;
        void FixedUpdate()
        {
            if(body==null||car==null)return;
            BumpOtherCars();
            var physics=car.gameObject.scene.GetPhysicsScene();int grounded=0;var normal=Vector3.zero;var up=car.up;
            for(int i=0;i<4;i++)
            {
                var origin=car.TransformPoint(new Vector3(Corners[i].x,0,Corners[i].y));
                if(!physics.Raycast(origin,-up,out var hit,Rest+.35f,Mask,QueryTriggerInteraction.Ignore))continue;
                float compression=Rest-hit.distance;float along=Vector3.Dot(body.GetPointVelocity(origin),up);
                body.AddForceAtPosition(up*Mathf.Max(0,compression*Spring-along*Damper),origin);grounded++;normal+=hit.normal;
            }
            var v=body.linearVelocity;if((v-lastVelocity).magnitude>6&&lastVelocity.magnitude>6)crashAt=Time.time;lastVelocity=v;
            if(grounded>0)
            {
                normal.Normalize();var forward=Vector3.ProjectOnPlane(car.forward,normal).normalized;var side=Vector3.Cross(normal,forward);float grip=grounded/4f;
                speed=Vector3.Dot(v,forward);bool boosting=Time.time<boostUntil;float top=boosting?BoostSpeed:MaxSpeed;
                if(throttle>.05f&&speed<top){float push=Accel*throttle*(1-Mathf.Clamp01(speed/top)*Mathf.Clamp01(speed/top))+(boosting?34:0);body.AddForce(forward*push*body.mass*grip);}
                if(parked){body.AddForce(-forward*speed*6*body.mass*grip);} // on the grid / wrecked: hold the car still (it used to reverse here)
                else if(brake>.05f){if(speed>.8f)body.AddForce(-forward*BrakeDecel*brake*body.mass*grip);else if(speed>-ReverseSpeed)body.AddForce(-forward*Accel*.55f*brake*body.mass*grip);}
                if(throttle<.05f&&brake<.05f)body.AddForce(-forward*speed*.35f*body.mass*grip);
                body.AddForce(-side*Vector3.Dot(v,side)*7.5f*body.mass*grip);
                body.AddForce(-normal*Mathf.Abs(speed)*body.mass*.06f*grip);
                float angle=steer*Mathf.Lerp(30,8,Mathf.Clamp01(Mathf.Abs(speed)/MaxSpeed));float yawRate=speed*Mathf.Tan(angle*Mathf.Deg2Rad)/Wheelbase;
                var spin=body.angularVelocity;var around=Vector3.Dot(spin,normal);body.angularVelocity=spin+normal*((yawRate-around)*Mathf.Min(1,10*Time.fixedDeltaTime)*grip);
            }
            else speed=Vector3.Dot(v,car.forward);
            // A car launched by a bump should come back down quickly, not float like it is weightless.
            if(grounded==0){var air=body.linearVelocity;if(air.y>1.5f){air.y=Mathf.MoveTowards(air.y,1.5f,25f*Time.fixedDeltaTime);body.linearVelocity=air;}body.AddForce(Vector3.down*body.mass*7f,ForceMode.Force);}
            // Keeps the car upright, firmly in the air and gently on the ground.
            var level=Vector3.Cross(car.up,Vector3.up);body.AddTorque(level*body.mass*(grounded>0?4:12),ForceMode.Force);
            body.AddForce(-v*v.magnitude*.25f);
        }
        /// <summary>A hard contact with scenery must scrub speed, not launch the car. The solver can turn a fast
        /// front-end hit into a large upward velocity, which at boost speed threw the car clean off the map.</summary>
        public void HardImpact(Collision collision)
        {
            if(body==null||collision.relativeVelocity.magnitude<5f)return;
            var v=body.linearVelocity;
            if(v.y>1.5f){v.y=1.5f;body.linearVelocity=v;}
        }
        void LateUpdate()
        {
            if(car==null||game==null||!game.RaceActive)return;var player=game.Player;var view=player.View;
            if(calibrate&&(!player.IsVR||view.localPosition.sqrMagnitude>.01f)){headCalibration=view.localPosition;yawCalibration=view.localEulerAngles.y;calibrate=false;}
            SnapRig();
            // Re-anchor a held hand after the rig has been moved into the seat this frame, so the magnet follows the
            // wheel at the car's current position (otherwise a fast car leaves the hand a frame behind).
            if(player.IsVR&&wheelSpin!=null&&(game.Multiplayer==null||!game.Multiplayer.MenuOpen))
                for(int h=0;h<2;h++)if(holding[h])player.LockHand(h,wheelSpin.TransformPoint(grabRimPoint[h]),wheelSpin.rotation*grabHandRotation[h]);
        }
        /// <summary>Puts the VR rig in the driver's seat of the car as it is now.</summary>
        void SnapRig()
        {
            if(calibrate)return;var player=game.Player;
            var eye=car.TransformPoint(Seat);var rotation=Quaternion.Euler(0,car.eulerAngles.y-yawCalibration,0);
            player.transform.SetPositionAndRotation(eye-rotation*headCalibration,rotation);
        }
        void AnimateCar()
        {
            if(speedNeedle!=null){speedNeedle.localRotation=Quaternion.Euler(0,0,120-240*Mathf.Clamp01(Mathf.Abs(speed)/BoostSpeed));revNeedle.localRotation=Quaternion.Euler(0,0,120-240*rpm);}
            // Engine: revs follow the gas trigger (press and release on the grid to rev it) and climb with speed.
            float speedFrac=Mathf.Clamp01(Mathf.Abs(speed)/MaxSpeed);float wanted=Mathf.Clamp01(Mathf.Max(speedFrac*.8f+gasInput*.25f,gasInput*(parked?.95f:.55f)));
            rpm=Mathf.MoveTowards(rpm,wanted,(wanted>rpm?2.8f:1.4f)*Time.deltaTime);
            if(engineSource!=null){engineSource.pitch=recordedEngine?.75f+rpm*1.25f:.55f+rpm*1.55f;engineSource.volume=(.1f+.16f*gasInput+.12f*rpm)*(recordedEngine?.75f:1)*game.EffectsVolume;}
            if(crashAt>0&&sfxSource!=null){sfxSource.PlayOneShot(MayhemSynth.Thump(),.8f*game.EffectsVolume);crashAt=0;game.Player.PulseHand(-1,.5f,.1f);}
            wheelSpinAngle+=speed*Time.deltaTime/.36f*Mathf.Rad2Deg;
            if(carModelCache==null||carModelCache.parent!=car)carModelCache=car.Find("Car model");Spin(carModelCache,carWheels,wheelRest,wheelFront,wheelSpinAngle,steer);
        }
        static void Spin(Transform holder,List<Transform> wheels,List<Quaternion> rest,List<bool> front,float spin,float steer)
        {
            if(holder==null)return;
            for(int i=0;i<wheels.Count;i++){var w=wheels[i];if(w==null)continue;var parent=w.parent;var upAxis=parent.InverseTransformDirection(holder.up);var sideAxis=parent.InverseTransformDirection(holder.right);w.localRotation=Quaternion.AngleAxis(front[i]?steer*25:0,upAxis)*Quaternion.AngleAxis(spin,sideAxis)*rest[i];}
        }
        // ------------------------------------------------------------ Other players
        public void Fill(MayhemMultiplayer.PoseFrame pose){if(car==null||game==null||!game.RaceActive)return;pose.car=car.position;pose.carQ=car.rotation;pose.carModel=modelIndex;pose.carSpeed=speed;pose.carSteer=steer;}
        public void ShowRemote(MayhemMultiplayer.PoseFrame pose)
        {
            if(game==null||!game.RaceActive||pose.id==game.LocalId)return;
            if(pose.carModel<0){if(remotes.TryGetValue(pose.id,out var gone)){if(gone.root!=null)Destroy(gone.root.gameObject);remotes.Remove(pose.id);}return;}
            if(!remotes.TryGetValue(pose.id,out var r))
            {
                r=new Remote();var go=new GameObject("Race car "+pose.id);go.layer=2;r.root=go.transform;r.root.SetPositionAndRotation(pose.car,pose.carQ);
                r.body=go.AddComponent<Rigidbody>();r.body.isKinematic=true;r.body.interpolation=RigidbodyInterpolation.None;r.target=pose.car;r.targetQ=pose.carQ;r.changedAt=Time.unscaledTime;
                var box=go.AddComponent<BoxCollider>();box.size=BodySize;box.center=new Vector3(0,.15f,0);box.isTrigger=true;r.box=box;remotes[pose.id]=r;NameTag(r,pose.id);
                r.engine=go.AddComponent<AudioSource>();r.engine.clip=EngineClip;r.engine.loop=true;r.engine.spatialBlend=1;r.engine.dopplerLevel=0;r.engine.rolloffMode=AudioRolloffMode.Logarithmic;r.engine.minDistance=4;r.engine.maxDistance=70;r.engine.spatialize=true;r.engine.time=Random.value*.9f;r.engine.Play();
            }
            if(r.model!=pose.carModel){var old=r.root.Find("Car model");if(old!=null){old.name="Old car model";Destroy(old.gameObject);}r.modelT=null;r.model=pose.carModel;BuildModel(r.root,pose.carModel,CarColour(pose.id),r.wheels,r.rest,r.front);}
            // Positions arrive in steps (network packets, host ticks). Track how fast they move between steps and glide.
            var moved=pose.car-r.target;
            if(moved.sqrMagnitude>1e-6f){float gap=Time.unscaledTime-r.changedAt;if(gap>.004f&&gap<.6f&&moved.magnitude<40)r.velocity=Vector3.Lerp(r.velocity,moved/gap,.5f);else r.velocity=Vector3.zero;r.target=pose.car;r.changedAt=Time.unscaledTime;}
            r.targetQ=pose.carQ;r.speed=pose.carSpeed;r.steer=pose.carSteer;r.seen=Time.unscaledTime;
        }
        /// <summary>The player's lobby name floating above their car.</summary>
        void NameTag(Remote r,ulong id)
        {
            var go=new GameObject("Name tag",typeof(RectTransform),typeof(Canvas));go.layer=2;go.transform.SetParent(r.root,false);go.transform.localPosition=new Vector3(0,2.7f,0);go.transform.localScale=Vector3.one*.01f;
            go.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;go.GetComponent<RectTransform>().sizeDelta=new Vector2(600,110);
            var t=DashText(go.transform,"Name",Vector2.zero,new Vector2(600,110),72,Color.white);t.gameObject.AddComponent<Outline>().effectColor=Color.black;
            var c=CarColour(id);t.color=Color.Lerp(c,Color.white,.45f);t.text=game.Multiplayer.NameOf(id);r.tag=go.transform;r.tagText=t;r.tagRefresh=Time.unscaledTime+2;
        }
        /// <summary>Bot cars have no headset sending poses: draw them from the fighter list, facing along the track.</summary>
        void ShowBots()
        {
            foreach(var f in game.RaceFighters)
            {
                if(!MayhemRaceBots.IsBot(f.id))continue;
                if(f.raceOut&&f.finishTime<0||!f.Alive&&!remotes.ContainsKey(f.id))continue;
                int i=track.Nearest(f.position,f.racePoint,6,12,out _);var dir=track.Point(i+3)-track.Point(i);if(dir.sqrMagnitude<.01f)dir=track.Forward(i);
                float speed=0;if(remotes.TryGetValue(f.id,out var known)&&known.root!=null)speed=Vector3.Distance(known.target,f.position)/Mathf.Max(.02f,Time.unscaledTime-known.seen);
                if(known!=null&&speed>80)speed=known.speed;
                ShowRemote(new MayhemMultiplayer.PoseFrame{id=f.id,car=f.position,carQ=Quaternion.LookRotation(dir),carModel=CarIndex(f.id),carSpeed=game.Match!=null?game.Match.BotSpeed(f.id):Mathf.Lerp(known!=null?known.speed:0,speed,.2f)});
            }
        }
        void UpdateRemotes()
        {
            ShowBots();stale.Clear();
            foreach(var pair in remotes)
            {
                var r=pair.Value;if(r.root==null||Time.unscaledTime-r.seen>3){stale.Add(pair.Key);continue;}
                if(r.engine!=null){r.engine.pitch=(recordedEngine?.75f:.6f)+Mathf.Clamp01(Mathf.Abs(r.speed)/MaxSpeed)*(recordedEngine?1.15f:1.4f);r.engine.volume=.55f*game.EffectsVolume;}
                float lead=Mathf.Min(.25f,Time.unscaledTime-r.changedAt);var predicted=r.target+r.velocity*lead;predicted.y=r.target.y; // no vertical lead: cars must not hover on crests
                float blend=1-Mathf.Exp(-10*Time.deltaTime);var p=Vector3.Distance(r.root.position,predicted)>15?predicted:Vector3.Lerp(r.root.position,predicted,blend);
                r.root.SetPositionAndRotation(p,Quaternion.Slerp(r.root.rotation,r.targetQ,1-Mathf.Exp(-8*Time.deltaTime)));
                r.spin+=r.speed*Time.deltaTime/.36f*Mathf.Rad2Deg;if(r.modelT==null)r.modelT=r.root.Find("Car model");Spin(r.modelT,r.wheels,r.rest,r.front,r.spin,r.steer);
            }
            // Name tags turn to face you and pick up a name that arrives late.
            var eye=game.Player.View;
            foreach(var pair in remotes){var r=pair.Value;if(r.tag==null||r.root==null)continue;if(eye!=null)r.tag.rotation=Quaternion.LookRotation(r.tag.position-eye.position);if(Time.unscaledTime>r.tagRefresh){r.tagRefresh=Time.unscaledTime+2;r.tagText.text=game.Multiplayer.NameOf(pair.Key);}}
            foreach(var id in stale){if(remotes[id].root!=null)Destroy(remotes[id].root.gameObject);remotes.Remove(id);}
        }
        // ------------------------------------------------------------ Boost pads
        void BuildPads()
        {
            // A runtime copy: scrolling the shared asset every frame would change the material asset itself.
            if(track.boostMaterial!=null){padMaterial=new Material(track.boostMaterial);ownPadMaterial=true;}else padMaterial=null;
            if(padMaterial==null){padMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit")){color=new Color(.2f,.9f,1,.45f)};ownPadMaterial=true;}
            var physics=gameObject.scene.GetPhysicsScene();
            foreach(var spot in track.BoostPads)
            {
                var centre=track.Lateral(spot.index,spot.offset);var normal=Vector3.up;
                if(Physics.Raycast(centre+Vector3.up*8,Vector3.down,out var hit,30,Mask,QueryTriggerInteraction.Ignore)){centre=hit.point;normal=hit.normal;}
                var forward=Vector3.ProjectOnPlane(track.Forward(spot.index),normal).normalized;
                var pad=GameObject.CreatePrimitive(PrimitiveType.Quad);pad.name="Boost pad";pad.layer=2;Destroy(pad.GetComponent<Collider>());
                pad.transform.SetPositionAndRotation(centre+normal*.07f,Quaternion.LookRotation(-normal,forward));pad.transform.localScale=new Vector3(4.2f,8.5f,1);
                var renderer=pad.GetComponent<Renderer>();renderer.sharedMaterial=padMaterial;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;pads.Add(pad.transform);
            }
        }
        /// <summary>Big glowing arrow boards on the outside of every sharp bend, so the next turn is visible from
        /// far away even at night. Built at runtime from the track, so every race map gets them.</summary>
        void BuildTurnSigns()
        {
            signsBuilt=true;if(track==null||!track.Valid)return;
            var root=new GameObject("Neon turn signs").transform;turnSigns.Add(root); // world space, like the boost pads
            var physics=gameObject.scene.GetPhysicsScene();int last=-99,signIndex=0;
            for(int i=0;i<track.Count;i++)
            {
                float turn=Vector3.SignedAngle(track.Forward(track.Wrap(i-4)),track.Forward(track.Wrap(i+4)),Vector3.up);
                if(Mathf.Abs(turn)<22f||i-last<12)continue;last=i;
                bool right=turn>0f;float outside=right?-1f:1f;
                var point=track.Lateral(i,outside*(track.roadWidth*.5f+1.3f));
                if(physics.Raycast(point+Vector3.up*7f,Vector3.down,out var hit,25f,Mask,QueryTriggerInteraction.Ignore))point=hit.point;
                var rotation=Quaternion.LookRotation(-track.Forward(i),Vector3.up);
                var board=Shape(root,"Turn sign backing",PrimitiveType.Cube,point+Vector3.up*3.05f,new Vector3(2.9f,1.35f,.1f),new Color(.02f,.03f,.06f));
                board.transform.rotation=rotation;
                var arrow=new GameObject("Turn arrow");arrow.layer=2;
                if(turnArrowMesh==null)turnArrowMesh=TurnArrowMesh();
                arrow.AddComponent<MeshFilter>().sharedMesh=turnArrowMesh;
                var renderer=arrow.AddComponent<MeshRenderer>();renderer.sharedMaterial=Mat(SignColors[signIndex++%SignColors.Length]);renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
                arrow.transform.SetPositionAndRotation(point+Vector3.up*3.05f+rotation*Vector3.forward*.08f,rotation);
                arrow.transform.localScale=new Vector3(right?-1.3f:1.3f,1.3f,1f);
                turnSigns.Add(arrow.transform);
            }
        }
        /// <summary>A chunky arrow pointing +X, drawn double-sided so it reads from the approach.</summary>
        static Mesh TurnArrowMesh()
        {
            var vertices=new List<Vector3>();var triangles=new List<int>();
            void Face(Vector3 a,Vector3 b,Vector3 c)
            {
                int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);
                triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);triangles.Add(i);triangles.Add(i+2);triangles.Add(i+1);
            }
            Face(new Vector3(-1f,-.14f,0),new Vector3(-1f,.14f,0),new Vector3(.1f,.14f,0));
            Face(new Vector3(-1f,-.14f,0),new Vector3(.1f,.14f,0),new Vector3(.1f,-.14f,0));
            Face(new Vector3(.05f,-.52f,0),new Vector3(.05f,.52f,0),new Vector3(1f,0,0));
            var mesh=new Mesh{name="Neon turn arrow"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        void UpdatePads()        {
            if(padMaterial!=null){var offset=new Vector2(0,-Mathf.Repeat(Time.time*1.6f,1));if(padMaterial.HasProperty("_BaseMap"))padMaterial.SetTextureOffset("_BaseMap",offset);else padMaterial.mainTextureOffset=offset;}
            padCooldown-=Time.deltaTime;if(padCooldown>0||!game.RaceGreen)return;
            foreach(var pad in pads)
            {
                var local=pad.InverseTransformPoint(car.position);
                if(Mathf.Abs(local.x)<pad.localScale.x*.45f&&Mathf.Abs(local.y)<pad.localScale.y*.45f&&Mathf.Abs(local.z)<.9f)
                {
                    // Kick along the track, never up it: on a ramp the old car.forward impulse threw the car into the air
                    // and off the map at boost speed.
                    boostUntil=Time.time+2.6f;padCooldown=.45f;var forward=Vector3.ProjectOnPlane(car.forward,Vector3.up).normalized;
                    if(Vector3.Dot(body.linearVelocity,forward)<BoostSpeed-8)body.AddForce(forward*18,ForceMode.VelocityChange);
                    game.RaceSound(true);game.Player.PulseHand(-1,.6f,.3f);Notice("BOOST!",new Color(.3f,1,1),1f);break;
                }
            }
        }
        // ------------------------------------------------------------ Rockets and explosions
        Transform CarOf(ulong id){if(id==game.LocalId)return car;return remotes.TryGetValue(id,out var r)?r.root:null;}
        // Jan's recorded sounds (Resources/RaceAudio, credits there); the generated engine is the fallback.
        static AudioClip engineClip,laserClip;static bool recordedEngine;
        static AudioClip EngineClip{get{if(engineClip==null){engineClip=Resources.Load<AudioClip>("RaceAudio/RaceEngineLoop");recordedEngine=engineClip!=null;if(engineClip==null)engineClip=MayhemSynth.Engine();}return engineClip;}}
        static AudioClip LaserClip=>laserClip!=null?laserClip:laserClip=Resources.Load<AudioClip>("RaceAudio/RaceLaser");
        void UpdateEffects()
        {
            var shots=game.RaceShots;
            if(shots!=null)
            {
                int newest=0;foreach(var s in shots)newest=Mathf.Max(newest,s.serial);if(newest<shotCursor)shotCursor=0;
                foreach(var s in shots)
                {
                    if(s.serial<=shotCursor)continue;
                    if(s.kind==1){Blast(s.end);if(s.target==game.LocalId)game.Player.PulseHand(-1,.9f,.3f);}
                    else
                    {
                        var rocket=Shape(null,"Rocket",PrimitiveType.Capsule,s.start,new Vector3(.25f,.5f,.25f),new Color(1,.5f,.1f)).transform;
                        var trail=rocket.gameObject.AddComponent<LineRenderer>();trail.positionCount=2;trail.widthMultiplier=.25f;trail.sharedMaterial=Mat(new Color(1,.85f,.4f));trail.numCapVertices=2;
                        effects.Add(new Effect{t=rocket,shot=s,start=Time.time,trail=trail});if(LaserClip!=null)AudioSource.PlayClipAtPoint(LaserClip,s.start,.9f*game.EffectsVolume);game.Player.PulseHand(-1,.2f,.05f);
                    }
                }
                shotCursor=Mathf.Max(shotCursor,newest);
            }
            for(int i=effects.Count-1;i>=0;i--)
            {
                var e=effects[i];if(e.t==null){effects.RemoveAt(i);continue;}
                if(e.shot==null){float age=(Time.time-e.start)/.5f;e.t.localScale=Vector3.one*Mathf.Lerp(1,9,age);if(age>=1){Destroy(e.t.gameObject);effects.RemoveAt(i);}continue;}
                float t=Mathf.Clamp01((Time.time-e.start)/Mathf.Max(.1f,e.shot.duration));var target=CarOf(e.shot.target);var end=target!=null?target.position+Vector3.up*.5f:e.shot.end;
                var p=Vector3.Lerp(e.shot.start,end,t)+Vector3.up*Mathf.Sin(t*Mathf.PI)*2;var tail=e.t.position;e.t.position=p;if((p-tail).sqrMagnitude>.0001f)e.t.rotation=Quaternion.LookRotation(p-tail)*Quaternion.Euler(90,0,0);
                e.trail.SetPosition(0,p);e.trail.SetPosition(1,Vector3.Lerp(tail,p,-3));
                if(t>=1){Destroy(e.t.gameObject);effects.RemoveAt(i);}
            }
        }
        void Blast(Vector3 point)
        {
            game.RaceBlast(point);var ball=Shape(null,"Explosion",PrimitiveType.Sphere,point,Vector3.one,new Color(1,.55f,.1f)).transform;effects.Add(new Effect{t=ball,start=Time.time});
        }
        // ------------------------------------------------------------ Dashboard
        Text DashText(Transform parent,string name,Vector2 position,Vector2 size,int font,Color color,TextAnchor anchor=TextAnchor.MiddleCenter)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Text));go.layer=2;go.transform.SetParent(parent,false);var rect=go.GetComponent<RectTransform>();rect.anchoredPosition=position;rect.sizeDelta=size;
            var t=go.GetComponent<Text>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontSize=font;t.color=color;t.alignment=anchor;t.raycastTarget=false;t.fontStyle=FontStyle.Bold;return t;
        }
        Canvas Panel(string name,Vector3 local,Vector2 size,float alpha)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Canvas),typeof(Image));go.layer=2;go.transform.SetParent(car,false);go.transform.localPosition=local;go.transform.localRotation=Quaternion.Euler(18,0,0);go.transform.localScale=Vector3.one*.0012f;
            go.GetComponent<RectTransform>().sizeDelta=size;var image=go.GetComponent<Image>();image.color=new Color(.02f,.03f,.05f,alpha);image.raycastTarget=false;var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.sortingOrder=5;return canvas;
        }
        void BuildDash()
        {
            // One small HUD only, high in the view so the road stays clear: line 1 = place, laps, weapon, shield, life;
            // line 2 = speed and lap times. The "dashboard" is now just an invisible holder for short notices
            // (countdown, GO!, LAP 2, WRONG WAY) that show for a moment and go away.
            dash=Panel("Race notices",Seat+new Vector3(0,-.1f,1.35f),new Vector2(900,170),0);dash.transform.localRotation=Quaternion.identity;dash.transform.localScale=Vector3.one*.0009f;
            dashNotice=DashText(dash.transform,"Notice",Vector2.zero,new Vector2(900,170),80,Color.white);dashNotice.gameObject.AddComponent<Outline>().effectColor=Color.black;
            hud=Panel("Race HUD",Seat+new Vector3(0,.5f,1.6f),new Vector2(760,120),.4f);hud.transform.localRotation=Quaternion.Euler(-14,0,0);hud.transform.localScale=Vector3.one*.0008f;
            hudLine=DashText(hud.transform,"HUD line",new Vector2(0,26),new Vector2(740,64),52,Color.white);hudLine.supportRichText=true;
            dashTimes=DashText(hud.transform,"Speed and lap times",new Vector2(0,-30),new Vector2(740,48),38,new Color(.8f,.95f,1));dashTimes.supportRichText=true;
            // Minimap, upper right: the road ahead turns as you turn (your car points up), other cars as orange dots.
            mini=Panel("Race minimap",Seat+new Vector3(.62f,.18f,1.2f),new Vector2(260,260),.6f);mini.transform.localRotation=Quaternion.Euler(-10,28,0);mini.transform.localScale=Vector3.one*.0007f;
            for(int i=0;i<MiniDots;i++)miniRoad.Add(Dot(mini.transform,"Road",9,new Color(.85f,.85f,.8f,.95f)));
            miniFinish=Dot(mini.transform,"Finish line",16,new Color(1,.85f,.2f));
            for(int i=0;i<MayhemRace.MaxCars;i++)miniCars.Add(Dot(mini.transform,"Car",18,new Color(1,.45f,.1f)));
            miniSelf=Dot(mini.transform,"You",22,new Color(.3f,1,.4f));miniSelf.localRotation=Quaternion.Euler(0,0,45);
            hint=Panel("Controls hint",Seat+new Vector3(0,-.04f,1f),new Vector2(1000,200),.7f);hint.transform.localRotation=Quaternion.Euler(25,0,0);hint.transform.localScale=Vector3.one*.0005f;
            hintText=DashText(hint.transform,"Controls",Vector2.zero,new Vector2(980,190),36,Color.white);
            hintText.text="Hold GRIP on the wheel with both hands and turn it\nRIGHT TRIGGER = gas    LEFT TRIGGER = brake    A = rocket    X = mine    B/Y = back on track";
        }
        const int MiniDots=140;const float MiniMetresPerPixel=1.1f;static readonly Vector2 MiniSelfAt=new Vector2(0,-80);
        RectTransform Dot(Transform parent,string name,float size,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.layer=2;go.transform.SetParent(parent,false);var rect=go.GetComponent<RectTransform>();rect.sizeDelta=Vector2.one*size;
            var image=go.GetComponent<Image>();image.color=color;image.raycastTarget=false;return rect;
        }
        bool MiniPlace(RectTransform dot,Vector3 world,Quaternion inverseYaw)
        {
            var rel=inverseYaw*(world-car.position);var at=MiniSelfAt+new Vector2(rel.x,rel.z)/MiniMetresPerPixel;
            bool inside=Mathf.Abs(at.x)<122&&Mathf.Abs(at.y)<122;dot.gameObject.SetActive(inside);if(inside)dot.anchoredPosition=at;return inside;
        }
        void UpdateMinimap()
        {
            if(mini==null||car==null||!track.Valid)return;
            int here=wrongIndex>=0?wrongIndex:track.Nearest(car.position,out _);var forward=car.forward;forward.y=0;if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
            var inverseYaw=Quaternion.Inverse(Quaternion.LookRotation(forward.normalized));
            for(int i=0;i<MiniDots;i++){float k=-10+i*.5f;int a=Mathf.FloorToInt(k);MiniPlace(miniRoad[i],Vector3.Lerp(track.Point(here+a),track.Point(here+a+1),k-a),inverseYaw);}
            MiniPlace(miniFinish,track.Point(0),inverseYaw);
            int n=0;foreach(var r in remotes.Values){if(n>=miniCars.Count)break;if(r.root!=null)MiniPlace(miniCars[n++],r.root.position,inverseYaw);}
            for(;n<miniCars.Count;n++)miniCars[n].gameObject.SetActive(false);
            miniSelf.anchoredPosition=MiniSelfAt;
        }
        void Notice(string text,Color color,float seconds=2){dashNotice.text=text;dashNotice.color=color;noticeUntil=Time.time+seconds;}
        int wrongIndex=-1;float wrongSince=-1,nextWrongPulse;
        /// <summary>Big red WRONG WAY on the dashboard while the car has been driving against the track for a moment.</summary>
        void WrongWay()
        {
            if(car==null||body==null||!track.Valid){wrongSince=-1;return;}
            // Follow the car along the track; search the whole lap again when the follower has lost it (a new map or
            // a reset leaves the old index pointing somewhere else, which showed WRONG WAY at the start).
            float lost=99;if(wrongIndex>=0&&wrongIndex<track.Count)wrongIndex=track.Nearest(car.position,wrongIndex,12,12,out lost);
            if(lost>20)wrongIndex=track.Nearest(car.position,out _);
            var v=body.linearVelocity;v.y=0;var f=game.LocalFighter;
            bool wrong=game.RaceGreen&&f!=null&&f.finishTime<0&&!f.raceOut&&v.magnitude>5&&Vector3.Dot(v.normalized,track.Forward(wrongIndex))<-.4f&&Vector3.Dot(car.forward,track.Forward(wrongIndex))<-.3f;
            if(!wrong){wrongSince=-1;return;}
            if(wrongSince<0)wrongSince=Time.time;
            if(Time.time-wrongSince<1.2f)return;
            dashNotice.text="WRONG WAY!\nTurn around";dashNotice.color=new Color(1,.2f,.15f);noticeUntil=Time.time+.25f;
            if(Time.time>nextWrongPulse){nextWrongPulse=Time.time+1.2f;game.Player.PulseHand(-1,.35f,.15f);}
        }
        float nextDashText;
        void UpdateDash()
        {
            if(dash==null)return;var f=game.LocalFighter;int laps=game.RaceLapsTarget;float countdown=game.RaceCountdown;
            int cars=0;foreach(var _ in game.RaceFighters)cars++;
            // The dash strings are rebuilt 10 times a second, not every frame (they allocate several strings each).
            bool text=Time.unscaledTime>=nextDashText;if(text)nextDashText=Time.unscaledTime+.1f;
            string kmh=text?"<color=#FFCC40>"+Mathf.RoundToInt(Mathf.Abs(speed)*3.6f)+" km/h</color>    ":null;
            if(f!=null)
            {
                float current=game.RaceGreen&&f.finishTime<0?game.RaceClock-f.lapStart:0;
                if(text)dashTimes.text=kmh+(game.CurrentMission==MayhemMission.CheckpointRush?"TIME LEFT "+f.raceTimer.ToString("0.0")+" s   LAP "+MayhemRace.Time(current):"LAP "+MayhemRace.Time(current)+"   BEST "+MayhemRace.Time(f.bestLap)+(game.RaceTimeLimit>0?"   "+MayhemRace.Time(Mathf.Max(0,game.RaceTimeLimit-game.RaceClock))+" LEFT":""));
                if(shownLap<0)shownLap=f.lap;
                if(f.lap>shownLap){shownLap=f.lap;if(f.finishTime<0&&f.lap>0)Notice((laps>0&&f.lap==laps-1?"FINAL LAP\n":"LAP "+(f.lap+1)+"\n")+MayhemRace.Time(f.lastLap),new Color(1,.85f,.2f),2.5f);game.RaceSound(false);}
                if(f.finishTime>=0&&!shownFinish){shownFinish=true;Notice("FINISHED!\nP"+f.place,new Color(.3f,1,.4f),4);}
                if(f.raceOut&&!shownOut){shownOut=true;Notice("YOU ARE OUT",new Color(1,.3f,.2f),4);}
                if(game.CurrentMission==MayhemMission.CheckpointRush&&f.raceTimer>lastTimer+1&&game.RaceGreen)Notice("+"+Mathf.RoundToInt(f.raceTimer-lastTimer)+" s",new Color(.4f,1,.5f),1.2f);
                lastTimer=f.raceTimer;
                if(text){
                string togo=game.CurrentMission==MayhemMission.CheckpointRush?"<color=#7CFF8A>"+Mathf.CeilToInt(f.raceTimer)+" s LEFT</color>":game.RaceTimeLimit>0?MayhemRace.Time(Mathf.Max(0,game.RaceTimeLimit-game.RaceClock))+" LEFT":f.finishTime>=0?"FINISHED":laps-f.lap<=1?"<color=#FFD54A>FINAL LAP</color>":(laps-f.lap)+" LAPS TO GO";
                string weapon=(f.raceRockets>0?"    <color=#FF77E6>ROCKET x"+f.raceRockets+"</color>":"")+(f.raceMines>0?"    <color=#FFA040>MINE x"+f.raceMines+"</color>":"");
                hudLine.text="P"+f.place+"/"+cars+"    "+togo+weapon+(f.shield>0?"    <color=#66D9FF>SHIELD</color>":"")+(game.CurrentMission==MayhemMission.BattleRace?"    <color=#FF6B5E>LIFE "+f.life+"</color>":"");}
            }
            if(countdown>=0&&countdown<=3){int c=Mathf.CeilToInt(countdown);if(c!=lastBeep&&c>=1){lastBeep=c;sfxSource?.PlayOneShot(MayhemSynth.Beep(false),.7f*game.EffectsVolume);}}
            if(game.RaceGreen&&lastBeep>0){lastBeep=-1;sfxSource?.PlayOneShot(MayhemSynth.Beep(true),.8f*game.EffectsVolume);}
            if(countdown>=0){dashNotice.text=countdown>50?"WAITING FOR PLAYERS":countdown>3?"GET READY":Mathf.CeilToInt(Mathf.Max(.01f,countdown)).ToString();dashNotice.color=countdown>3?Color.white:new Color(1,.3f,.2f);noticeUntil=Time.time+.2f;greenShown=false;}
            else if(game.RaceGreen&&!greenShown){greenShown=true;Notice("GO!",new Color(.3f,1,.35f),1.5f);}
            WrongWay();UpdateMinimap();
            dashNotice.gameObject.SetActive(Time.time<noticeUntil);
            // The controls hint shows on the grid and for the first few seconds after GO, then goes away.
            bool showHint=countdown>=0;
            if(hint.gameObject.activeSelf!=showHint)hint.gameObject.SetActive(showHint);
        }
    }
}
