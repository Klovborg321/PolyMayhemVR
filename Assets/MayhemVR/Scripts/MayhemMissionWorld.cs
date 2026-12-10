using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
namespace MayhemVR
{
    public enum MayhemPropKind {Weapon,Medicine,Flag,Generator,Truck,Base,Ball,Goal,Zombie,DefenceBuilding,DefenceRing,RaceItem,RaceShield,RaceLife,RaceMine}
    [Serializable]public sealed class MayhemPropFrame
    {
        public int id,kind,weapon,team=-1,health=20,alienCarrier=-1;public bool active=true;public ulong carrier=ulong.MaxValue;
        public float radius,availableAfter;public Vector3 position,home;public Quaternion rotation=Quaternion.identity;
    }
    public static class MayhemGeometry
    {
        static readonly RaycastHit[] hits=new RaycastHit[256];static readonly Collider[] overlaps=new Collider[128];
        static bool Scenery(Collider c)
        {
            if(c==null||c.GetComponentInParent<MayhemPracticeTarget>()!=null||c.GetComponentInParent<MayhemRaider>()!=null||c.GetComponentInParent<MayhemSegment>()!=null||c.GetComponentInParent<MayhemZombieBody>()!=null)return false;
            var target=c.GetComponentInParent<MayhemHitTarget>();return target==null||!target.isPlayer;
        }
        public static bool ClearSight(PhysicsScene world,Vector3 start,Vector3 end,float radius=.025f,bool fenceBlocks=false)
        {
            var delta=end-start;if(delta.sqrMagnitude<.001f)return true;
            int n=world.SphereCast(start,radius,delta.normalized,hits,delta.magnitude,~4,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)if(Scenery(hits[i].collider)){if(!fenceBlocks&&hits[i].collider.GetComponentInParent<MayhemFencePanel>()!=null)continue;var target=hits[i].collider.GetComponentInParent<MayhemHitTarget>();if(target!=null&&hits[i].collider.bounds.Contains(end))continue;return false;}return true;
        }
        public static bool Empty(PhysicsScene world,Vector3 center,float radius)
        {int n=world.OverlapSphere(center,radius,overlaps,~4,QueryTriggerInteraction.Ignore);for(int i=0;i<n;i++)if(Scenery(overlaps[i]))return false;return true;}
        public static bool Ground(PhysicsScene world,Bounds bounds,Vector3 candidate,out Vector3 position)
        {
            var start=new Vector3(candidate.x,bounds.max.y+50,candidate.z);int n=world.Raycast(start,Vector3.down,hits,bounds.size.y+120,~4,QueryTriggerInteraction.Ignore);float best=float.MaxValue;position=default;bool found=false;
            for(int i=0;i<n;i++)if(Scenery(hits[i].collider)&&hits[i].distance<best){best=hits[i].distance;position=hits[i].point;found=hits[i].normal.y>.75f;}
            return found;
        }
        public static bool Concealed(PhysicsScene world,Vector3 point,IReadOnlyList<Vector3> spawns)
        {
            foreach(var spawn in spawns)for(int eye=0;eye<5;eye++)
            {
                var origin=spawn+Vector3.up*1.65f+(eye==1?Vector3.right*.45f:eye==2?Vector3.left*.45f:eye==3?Vector3.forward*.45f:eye==4?Vector3.back*.45f:Vector3.zero);
                for(int target=0;target<3;target++)if(ClearSight(world,origin,point+Vector3.up*(target*.8f)))return false;
            }
            return true;
        }
        public static bool TruckClear(PhysicsScene world,Vector3 ground,float yaw)
        {
            int n=world.OverlapBox(ground+Vector3.up*1.9f,new Vector3(1.65f,1.6f,7.8f),overlaps,Quaternion.Euler(0,yaw,0),~4,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)if(Scenery(overlaps[i]))return false;return true;
        }
    }
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormMissionWorld")]
    public sealed partial class MayhemMissionWorld:MonoBehaviour
    {
        public readonly List<Vector3> HidingSpots=new List<Vector3>(),OuterSpots=new List<Vector3>(),Route=new List<Vector3>();
        public readonly List<Vector3> SpawnPoints=new List<Vector3>();
        public Bounds CourseBounds;public Vector3 FootballCenter,DefenceCenter;public Quaternion FootballRotation=Quaternion.identity;public float DefenceRadius=12;
        public Vector2 FootballHalfSize=new Vector2(30,45);public readonly List<Vector3> FootballSpawns=new List<Vector3>();
        public readonly List<List<Vector3>> ZombieRoutes=new List<List<Vector3>>();
        public float CourseArea;public Vector3 BaseA,BaseB;public bool Ready {get;private set;}
        readonly Dictionary<int,Transform> visuals=new Dictionary<int,Transform>();readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
        MayhemWeaponPickupModels pickupModels;readonly List<Mesh> meshes=new List<Mesh>();MayhemGame game;bool replica;MayhemFootballCourt footballCourt;
        public void Initialize(MayhemGame owner){game=owner;}
        public IEnumerator Prepare(Bounds bounds,MayhemStage stage,Vector3 spawn,int seed,bool needRoute,bool pvp=false)
        {
            Clear();ReadDefenceLayout(stage);CourseBounds=bounds;FootballCenter=stage!=null&&stage.footballCenter!=null?stage.footballCenter.position:new Vector3(bounds.center.x,spawn.y-.65f,bounds.center.z);
            FootballHalfSize=stage!=null?new Vector2(Mathf.Max(18,stage.footballHalfSize.x),Mathf.Max(30,stage.footballHalfSize.y)):new Vector2(30,45);FootballSpawns.Clear();
            if(stage!=null&&stage.footballSpawns!=null)foreach(var marker in stage.footballSpawns)if(marker!=null)FootballSpawns.Add(marker.position);
            FootballRotation=stage!=null&&stage.footballCenter!=null?stage.footballCenter.rotation:Quaternion.identity;
            DefenceCenter=stage!=null&&stage.defenceCenter!=null?stage.defenceCenter.position:new Vector3(spawn.x+22,spawn.y-.65f,spawn.z+22);
            DefenceRadius=stage!=null?Mathf.Max(8,stage.defenceRadius):12;
            CourseArea=bounds.size.x*bounds.size.z;Ready=false;ReadPvpSpawns(stage,pvp);BaseA=HasPvpSpawns?stage.pvpSpawnA.position:spawn;BaseB=HasPvpSpawns?stage.pvpSpawnB.position:spawn;var world=gameObject.scene.GetPhysicsScene();var random=new System.Random(seed);
            float farthest=0;
            for(int i=0;!HasPvpSpawns&&i<180;i++)
            {
                var p=new Vector3(Mathf.Lerp(bounds.min.x+4,bounds.max.x-4,(float)random.NextDouble()),0,Mathf.Lerp(bounds.min.z+4,bounds.max.z-4,(float)random.NextDouble()));
                if(MayhemGeometry.Ground(world,bounds,p,out var floor)&&MayhemGeometry.Empty(world,floor+Vector3.up*1.2f,.65f))
                {float distance=Vector3.Distance(floor,spawn);if(distance>farthest){farthest=distance;BaseB=floor+Vector3.up*.65f;}}
                if(i%30==0)yield return null;
            }
            SpawnPoints.Add(BaseA);SpawnPoints.Add(BaseB);
            if(HasPvpSpawns)BuildPvpSpawnSlots();
            for(int index=2;!HasPvpSpawns&&index<MayhemSessionSettings.MaxPlayers;index++)
            {
                var origin=index%2==0?BaseA:BaseB;Vector3 choice=origin+Vector3.up*3;
                for(int attempt=0;attempt<24;attempt++)
                {
                    var p=origin+Quaternion.Euler(0,(attempt+index*2)*45,0)*Vector3.forward*(4+index/2*2+attempt/8*3);
                    if(MayhemGeometry.Ground(world,bounds,p,out var floor)&&Mathf.Abs(floor.y+.65f-origin.y)<2&&MayhemGeometry.Empty(world,floor+Vector3.up*1.1f,.6f)){choice=floor+Vector3.up*.65f;break;}
                }
                SpawnPoints.Add(choice);
            }
            var spawns=SpawnPoints.ToArray();
            if(stage!=null&&stage.hidingSpots!=null)foreach(var marker in stage.hidingSpots)if(marker!=null)AddSpot(marker.position,bounds,world,spawns);
            int desired=Mathf.Clamp(MayhemRules.PickupCopies(bounds.size.x*bounds.size.z,game!=null&&game.Multiplayer!=null?game.Multiplayer.ConnectedIds.Count:1)*5+16,76,96);
            for(int i=0;i<2400;i++)
            {
                var p=new Vector3(Mathf.Lerp(bounds.min.x+4,bounds.max.x-4,(float)random.NextDouble()),0,Mathf.Lerp(bounds.min.z+4,bounds.max.z-4,(float)random.NextDouble()));
                if(MayhemGeometry.Ground(world,bounds,p,out var ground))AddSpot(ground+Vector3.up*.85f,bounds,world,spawns);
                if(i%32==0)yield return null;
                if(HidingSpots.Count>=desired&&OuterSpots.Count>=8)break;
            }
            if(stage!=null&&stage.convoyRoute!=null&&stage.convoyRoute.Length>=2)
            {
                bool valid=true;foreach(var marker in stage.convoyRoute)if(marker==null)valid=false;
                if(valid)foreach(var marker in stage.convoyRoute)Route.Add(marker.position);
                for(int i=1;i<Route.Count;i++)if(!MayhemGeometry.ClearSight(world,Route[i-1]+Vector3.up*1.8f,Route[i]+Vector3.up*1.8f,1.5f)){Route.Clear();break;}
            }
            if(needRoute&&Route.Count<2)yield return BuildRoute(bounds,world,spawn);
            if(needRoute)yield return CloseConvoyRoute(world);
            Ready=true;
        }
        public IEnumerator PrepareZombieRoutes()
        {
            ZombieRoutes.Clear();if(HasDefenceFence&&DefenceGates.Count>0){yield return PrepareFenceApproaches();yield break;}var physics=gameObject.scene.GetPhysicsScene();
            for(int i=0;i<40&&ZombieRoutes.Count<20;i++)
            {
                float angle=i*Mathf.PI*2/20;float radius=Mathf.Min(110,Mathf.Max(55,Mathf.Min(CourseBounds.size.x,CourseBounds.size.z)*.36f));
                var desired=DefenceCenter+new Vector3(Mathf.Sin(angle)*radius,0,Mathf.Cos(angle)*radius);
                if(MayhemGeometry.Ground(physics,CourseBounds,desired,out var start)&&Mathf.Abs(start.y-DefenceCenter.y)<4&&MayhemGeometry.Empty(physics,start+Vector3.up,.6f))
                {var route=MayhemGroundPaths.Find(physics,CourseBounds,start,DefenceCenter,DefenceRadius-1);if(route!=null&&route.Count>2)ZombieRoutes.Add(route);}
                yield return null;
            }
        }
        public Vector3 PerimeterPoint(int index,float fraction,float minimumY)
        {
            float angle=(index%8+fraction*.7f)*Mathf.PI*2/8;var direction=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
            float distance=Mathf.Min(CourseBounds.extents.x/Mathf.Max(.001f,Mathf.Abs(direction.x)),CourseBounds.extents.z/Mathf.Max(.001f,Mathf.Abs(direction.z)))*.94f;
            var point=CourseBounds.center+direction*distance;point.y=Mathf.Max(CourseBounds.max.y+5,minimumY);return point;
        }
        void AddSpot(Vector3 point,Bounds bounds,PhysicsScene world,Vector3[] spawns)
        {
            if(!ReachablePickupHeight(point))return;
            if(!MayhemGeometry.Empty(world,point,.7f)||!MayhemGeometry.Empty(world,point+Vector3.up*1.6f,.55f)||!MayhemGeometry.Concealed(world,point,spawns))return;
            bool approach=false;for(int side=0;side<4;side++){var direction=Quaternion.Euler(0,side*90,0)*Vector3.forward;if(MayhemGeometry.ClearSight(world,point+direction*4,point,.45f)){approach=true;break;}}
            if(!approach)return;foreach(var other in HidingSpots)if(Vector3.Distance(other,point)<6)return;
            HidingSpots.Add(point);float x=Mathf.Abs(point.x-bounds.center.x)/Mathf.Max(1,bounds.extents.x),z=Mathf.Abs(point.z-bounds.center.z)/Mathf.Max(1,bounds.extents.z);
            if(Mathf.Max(x,z)>=.65f)OuterSpots.Add(point);
        }
        IEnumerator BuildRoute(Bounds bounds,PhysicsScene world,Vector3 spawn)
        {
            Vector3 start=spawn;if(!MayhemGeometry.Ground(world,bounds,start,out start))yield break;
            // Find a street-wide start before searching a road network for a long truck.
            bool clear=false;for(int radius=0;radius<6&&!clear;radius++)for(int side=0;side<8&&!clear;side++)
            {var p=spawn+Quaternion.Euler(0,side*45,0)*Vector3.forward*(radius*4);if(MayhemGeometry.Ground(world,bounds,p,out var floor)&&MayhemGeometry.TruckClear(world,floor,0)){start=floor;clear=true;}}
            if(!clear)yield break;
            var queue=new Queue<Vector3Int>();var positions=new Dictionary<Vector3Int,Vector3>();var parents=new Dictionary<Vector3Int,Vector3Int>();var first=new Vector3Int(0,0,0);queue.Enqueue(first);positions[first]=start;var best=first;float greatest=0;
            Vector2Int[] directions={Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};int expanded=0;
            while(queue.Count>0&&expanded<2400)
            {
                var cell=queue.Dequeue();expanded++;var p=positions[cell];float distance=Vector3.Distance(p,start);if(distance>greatest){greatest=distance;best=cell;}if(greatest>110)break;
                for(int d=0;d<4;d++)
                {
                    var next=new Vector3Int(cell.x+directions[d].x,cell.y+directions[d].y,d);if(positions.ContainsKey(next))continue;
                    var desired=start+new Vector3(next.x*4,0,next.y*4);if(desired.x<bounds.min.x+5||desired.x>bounds.max.x-5||desired.z<bounds.min.z+5||desired.z>bounds.max.z-5)continue;
                    if(!MayhemGeometry.Ground(world,bounds,desired,out var floor)||Mathf.Abs(floor.y-p.y)>1.1f||!MayhemGeometry.TruckClear(world,floor,d*90))continue;
                    if(!MayhemGeometry.ClearSight(world,p+Vector3.up*1.9f,floor+Vector3.up*1.9f,1.5f))continue;
                    bool turnClear=true;float angle=Mathf.DeltaAngle(cell.z*90,d*90);for(int step=1;step<=6;step++)if(!MayhemGeometry.TruckClear(world,p,cell.z*90+angle*step/6)){turnClear=false;break;}
                    if(!turnClear)continue;positions[next]=floor;parents[next]=cell;queue.Enqueue(next);
                }
                if(expanded%24==0)yield return null;
            }
            if(greatest<40)yield break;
            var route=new List<Vector3>();for(var cell=best;cell!=first;cell=parents[cell])route.Add(positions[cell]);route.Add(start);route.Reverse();
            Route.Add(route[0]);for(int i=1;i<route.Count-1;i++)if(Vector3.Angle(route[i]-route[i-1],route[i+1]-route[i])>5)Route.Add(route[i]);Route.Add(route[route.Count-1]);
        }
        readonly HashSet<int> liveProps=new HashSet<int>();readonly List<int> removedProps=new List<int>();
        public void Synchronize(IReadOnlyList<MayhemPropFrame> props,bool isReplica)
        {
            replica=isReplica;var live=liveProps;live.Clear();
            for(int propIndex=0;propIndex<props.Count;propIndex++)
            {
                var prop=props[propIndex];live.Add(prop.id);bool created=false;if(!visuals.TryGetValue(prop.id,out var visual)){visual=BuildProp(prop);visuals[prop.id]=visual;created=true;}
                float travel;
                if(isReplica)
                {
                    // Clients get props 8 times a second: remember the target and glide there in Update instead of jumping.
                    var previous=replicaTargets.TryGetValue(prop.id,out var old)?old.Position:visual.position;travel=Vector3.Distance(previous,prop.position);
                    replicaTargets[prop.id]=new ReplicaTarget{Position=prop.position,Rotation=prop.rotation,Received=Time.unscaledTime,Prop=prop};
                    if(created||travel>SnapDistance){visual.position=prop.position;visual.rotation=prop.rotation;}
                }
                else{travel=Vector3.Distance(visual.position,prop.position);visual.position=prop.position;visual.rotation=prop.rotation;}
                if(prop.kind==(int)MayhemPropKind.Truck&&travel<3)foreach(Transform child in visual)if(child.name=="Wheel")child.Rotate(Vector3.up,travel*90,Space.Self);
                var parts=PartsOf(visual);var label=parts.label;if(label!=null&&game!=null&&game.Player!=null){label.gameObject.SetActive(Vector3.Distance(game.Player.BodyPosition,prop.position)<7);label.transform.rotation=Quaternion.LookRotation(label.transform.position-game.Player.View.position);}
                if(prop.kind==(int)MayhemPropKind.Flag){var cloth=parts.cloth;if(cloth!=null)cloth.localRotation=Quaternion.Euler(0,Mathf.Sin(Time.time*3)*8,0);var beam=parts.beam;if(beam!=null){bool carried=prop.carrier!=ulong.MaxValue||prop.alienCarrier>=0;if(beam.gameObject.activeSelf!=carried)beam.gameObject.SetActive(carried);if(carried){beam.rotation=Quaternion.identity;beam.localPosition=Quaternion.Inverse(visual.rotation)*Vector3.up*BeamHeight*.5f;}}}
                AnimateThemeProp(visual,prop,parts);AnimateRaceProp(visual,prop,parts);
                bool near=(MayhemPropKind)prop.kind!=MayhemPropKind.Weapon||(game!=null&&game.Player!=null&&Vector3.Distance(game.Player.BodyPosition,prop.position)<24);
                visual.gameObject.SetActive(prop.active&&near);
                var target=parts.target;if(target!=null){target.index=prop.id;target.team=prop.team;}
            }
            removedProps.Clear();foreach(var pair in visuals)if(!live.Contains(pair.Key))removedProps.Add(pair.Key);
            foreach(var id in removedProps){parts.Remove(visuals[id]);MayhemSwarm.DestroyOwned(visuals[id].gameObject);visuals.Remove(id);replicaTargets.Remove(id);}
            if(!isReplica)replicaTargets.Clear();
        }
        struct ReplicaTarget{public Vector3 Position;public Quaternion Rotation;public float Received;public MayhemPropFrame Prop;}
        const float SnapDistance=6;
        readonly Dictionary<int,ReplicaTarget> replicaTargets=new Dictionary<int,ReplicaTarget>();
        Vector3 replicaBallVelocity;
        /// <summary>Client only: the ball's velocity from the latest snapshot, used to predict it between snapshots.</summary>
        public void SetReplicaBallVelocity(Vector3 velocity){replicaBallVelocity=velocity;}
        void Update()
        {
            if(!replica||replicaTargets.Count==0)return;
            float now=Time.unscaledTime,blend=1-Mathf.Exp(-14*Time.deltaTime),ballBlend=1-Mathf.Exp(-30*Time.deltaTime);
            foreach(var pair in replicaTargets)
            {
                if(!visuals.TryGetValue(pair.Key,out var visual)||visual==null)continue;var target=pair.Value;
                if(target.Prop.kind==(int)MayhemPropKind.Ball)
                {
                    // Extrapolate the ball along its last known flight (up to 0.25 s) so football is playable as a client.
                    float age=Mathf.Min(.25f,now-target.Received);
                    var predicted=target.Position+replicaBallVelocity*age+Vector3.down*(.5f*MayhemBeachBallPhysics.Gravity*age*age);
                    visual.position=Vector3.Lerp(visual.position,predicted,ballBlend);
                }
                else visual.position=Vector3.Lerp(visual.position,target.Position,blend);
                visual.rotation=Quaternion.Slerp(visual.rotation,target.Rotation,blend);
                if(visual.gameObject.activeSelf){var parts=PartsOf(visual);AnimateThemeProp(visual,target.Prop,parts);AnimateRaceProp(visual,target.Prop,parts);}
            }
        }
        const string CarriedFlagBeam="Carried flag beam";const float BeamHeight=80;
        Material Mat(string key,Color color)
        {
            if(materials.TryGetValue(key,out var result))return result;
            result=new Material(Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Color")){name=key,color=color,enableInstancing=true};materials[key]=result;return result;
        }
        GameObject Shape(Transform parent,string name,PrimitiveType type,Vector3 position,Vector3 scale,Color color)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.layer=2;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;
            var collider=go.GetComponent<Collider>();collider.enabled=false;MayhemSwarm.DestroyOwned(collider);var renderer=go.GetComponent<Renderer>();renderer.sharedMaterial=Mat(color.ToString(),color);renderer.shadowCastingMode=ShadowCastingMode.Off;return go;
        }
        Transform BuildProp(MayhemPropFrame prop)
        {
            var root=new GameObject(((MayhemPropKind)prop.kind)+" "+prop.id).transform;root.SetParent(transform,false);
            var kind=(MayhemPropKind)prop.kind;Color team=prop.team>=0?MayhemTeamVisuals.ColorFor(prop.team):new Color(1,.8f,.12f);
            if(BuildRaceProp(root,prop))return root;
            if(BuildThemeProp(root,prop))return root;
            if(kind==MayhemPropKind.Weapon)
            {
                var color=prop.weapon==(int)WeaponKind.Paint?Color.magenta:prop.weapon==(int)WeaponKind.Rail?new Color(.7f,.3f,1):prop.weapon==(int)WeaponKind.Sniper?Color.white:new Color(1,.6f,.1f);
                var caption=new GameObject("Nearby weapon name");caption.layer=2;caption.transform.SetParent(root,false);caption.transform.localPosition=new Vector3(0,.7f,0);var text=caption.AddComponent<TextMesh>();text.text=MayhemRules.WeaponName((WeaponKind)prop.weapon);text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;text.fontSize=32;text.characterSize=.075f;text.color=Color.white;
                Shape(root,"Nearby pickup glint",PrimitiveType.Sphere,new Vector3(0,1.05f,0),Vector3.one*.15f,color);
                Shape(root,"Pickup pedestal",PrimitiveType.Cylinder,new Vector3(0,-.55f,0),new Vector3(.9f,.12f,.9f),new Color(.10f,.14f,.2f));
                if(pickupModels==null)pickupModels=new MayhemWeaponPickupModels();
                pickupModels.Build(root,(WeaponKind)prop.weapon);
            }
            else if(kind==MayhemPropKind.Medicine)
            {Shape(root,"Medical case",PrimitiveType.Cube,Vector3.zero,new Vector3(.7f,.45f,.45f),Color.white);Shape(root,"Medical cross",PrimitiveType.Cube,new Vector3(0,0,-.24f),new Vector3(.32f,.08f,.02f),Color.red);Shape(root,"Medical cross",PrimitiveType.Cube,new Vector3(0,0,-.25f),new Vector3(.08f,.3f,.02f),Color.red);}
            else if(kind==MayhemPropKind.Flag)
            {
                Shape(root,"Flag pole",PrimitiveType.Cylinder,new Vector3(0,.45f,0),new Vector3(.055f,1.15f,.055f),Color.white);
                var cloth=new GameObject("Rippling flag");cloth.layer=2;cloth.transform.SetParent(root,false);cloth.transform.localPosition=new Vector3(.65f,1.25f,0);
                var mesh=new Mesh{name="Flag cloth"};var vertices=new Vector3[18];var triangles=new int[48];for(int i=0;i<9;i++){vertices[i*2]=new Vector3(i*.15f-.6f,.34f,Mathf.Sin(i*.8f)*.10f);vertices[i*2+1]=vertices[i*2]+Vector3.down*.68f;if(i<8){int t=i*6;triangles[t]=i*2;triangles[t+1]=i*2+2;triangles[t+2]=i*2+1;triangles[t+3]=i*2+1;triangles[t+4]=i*2+2;triangles[t+5]=i*2+3;}}
                mesh.vertices=vertices;mesh.triangles=triangles;mesh.RecalculateNormals();meshes.Add(mesh);cloth.AddComponent<MeshFilter>().sharedMesh=mesh;cloth.AddComponent<MeshRenderer>().sharedMaterial=Mat("flag"+prop.team,team);
                var flagMaterial=cloth.GetComponent<MeshRenderer>().sharedMaterial;if(flagMaterial.HasProperty("_Cull"))flagMaterial.SetFloat("_Cull",0);
                // Team-coloured beam straight up from a carried flag, so everyone can see where it is going.
                Shape(root,CarriedFlagBeam,PrimitiveType.Cylinder,new Vector3(0,BeamHeight*.5f,0),new Vector3(.18f,BeamHeight*.5f,.18f),team).SetActive(false);

            }
            else if(kind==MayhemPropKind.Generator)
            {
                Shape(root,"Generator plinth",PrimitiveType.Cylinder,new Vector3(0,-.4f,0),new Vector3(2,.3f,2),new Color(.12f,.18f,.24f));
                Shape(root,"Alien power core",PrimitiveType.Capsule,new Vector3(0,.4f,0),new Vector3(1.2f,1.2f,1.2f),team);
                for(int i=0;i<4;i++){float angle=i*Mathf.PI/2;Shape(root,"Armoured generator support",PrimitiveType.Cube,new Vector3(Mathf.Cos(angle)*.8f,.3f,Mathf.Sin(angle)*.8f),new Vector3(.18f,2.4f,.18f),new Color(.2f,.3f,.38f));}
            }
            else if(kind==MayhemPropKind.Truck)
            {
                Color chassis=new Color(.13f,.19f,.24f),body=new Color(.07f,.45f,.70f),white=new Color(.85f,.91f,.94f);
                Shape(root,"Long trailer chassis",PrimitiveType.Cube,new Vector3(0,.8f,-1.7f),new Vector3(2.4f,.4f,10.8f),chassis);
                Shape(root,"Long rounded cargo trailer",PrimitiveType.Cube,new Vector3(0,2.1f,-1.6f),new Vector3(2.65f,2.5f,10.5f),white);
                for(int stripe=0;stripe<8;stripe++)Shape(root,"Trailer side ribs",PrimitiveType.Cube,new Vector3(0,2.15f,-6+stripe*1.25f),new Vector3(2.71f,2.35f,.07f),body);
                Shape(root,"Detailed truck cab",PrimitiveType.Cube,new Vector3(0,1.8f,5.25f),new Vector3(2.6f,2.55f,3.8f),body);
                Shape(root,"Sloped hood",PrimitiveType.Sphere,new Vector3(0,1.65f,6.65f),new Vector3(2.5f,1.5f,2.0f),body);
                Shape(root,"Cab windshield",PrimitiveType.Cube,new Vector3(0,2.65f,6.35f),new Vector3(2.1f,.8f,.12f),new Color(.07f,.15f,.21f));
                Shape(root,"Chrome grille",PrimitiveType.Cube,new Vector3(0,1.20f,7.45f),new Vector3(1.5f,.7f,.1f),white);
                for(int side=-1;side<=1;side+=2)
                {
                    Shape(root,"Wing mirror",PrimitiveType.Cube,new Vector3(side*1.5f,2.4f,5.65f),new Vector3(.2f,.5f,.3f),white);
                    Shape(root,"Exhaust stack",PrimitiveType.Cylinder,new Vector3(side*1.1f,2.6f,3.5f),new Vector3(.15f,1.6f,.15f),chassis);
                    Shape(root,"Headlight",PrimitiveType.Sphere,new Vector3(side*.9f,1.3f,7.48f),new Vector3(.35f,.22f,.12f),Color.yellow);
                    Shape(root,"Rear brake light",PrimitiveType.Cube,new Vector3(side*.9f,1.0f,-6.9f),new Vector3(.35f,.15f,.06f),Color.red);
                    for(int axle=0;axle<6;axle++){float z=axle==0?6.0f:axle==1?3.9f:axle==2?2.8f:-4.3f-(axle-3)*1.0f;var wheel=Shape(root,"Wheel",PrimitiveType.Cylinder,new Vector3(side*1.3f,.65f,z),new Vector3(1.25f,.2f,1.25f),new Color(.035f,.04f,.05f));wheel.transform.localRotation=Quaternion.Euler(0,0,90);Shape(root,"Wheel hub",PrimitiveType.Sphere,new Vector3(side*1.52f,.65f,z),new Vector3(.08f,.5f,.5f),white);}
                }
            }
            else
            {
                float floor=-.60f;var world=gameObject.scene.GetPhysicsScene();var hits=new RaycastHit[32];int count=world.Raycast(prop.position+Vector3.up*.4f,Vector3.down,hits,8,~4,QueryTriggerInteraction.Ignore);float nearest=float.MaxValue;
                for(int i=0;i<count;i++)if(hits[i].collider.GetComponentInParent<MayhemHitTarget>()==null&&hits[i].collider.GetComponentInParent<MayhemRaider>()==null&&hits[i].normal.y>.65f&&hits[i].distance<nearest){nearest=hits[i].distance;floor=hits[i].point.y-prop.position.y+.10f;}
                // Bright concentric rings and a raised beacon remain visible above uneven paving.
                for(int i=0;i<16;i++){float angle=i*Mathf.PI/8;var ring=Shape(root,"Team spawn ring",PrimitiveType.Cube,new Vector3(Mathf.Sin(angle)*2.1f,floor,Mathf.Cos(angle)*2.1f),new Vector3(.12f,.08f,.82f),team);ring.transform.localRotation=Quaternion.Euler(0,angle*Mathf.Rad2Deg+90,0);}
                Shape(root,"Spawn beacon",PrimitiveType.Sphere,new Vector3(2.6f,1.25f,0),Vector3.one*.32f,team);
                Shape(root,"Beacon post",PrimitiveType.Cylinder,new Vector3(2.6f,.2f,0),new Vector3(.10f,1.0f,.10f),team);
                var caption=new GameObject("Team spawn label");caption.layer=2;caption.transform.SetParent(root,false);caption.transform.localPosition=new Vector3(0,.35f,0);var text=caption.AddComponent<TextMesh>();text.text="TEAM "+(prop.team+1)+" SPAWN";text.fontSize=32;text.characterSize=.13f;text.anchor=TextAnchor.MiddleCenter;text.color=team;
            }
            if(kind==MayhemPropKind.Generator||kind==MayhemPropKind.Truck)
            {
                var target=root.gameObject.AddComponent<MayhemHitTarget>();target.game=game;target.index=prop.id;target.team=prop.team;target.isPlayer=false;
                var collider=root.gameObject.AddComponent<BoxCollider>();collider.size=kind==MayhemPropKind.Truck?new Vector3(2.8f,3.6f,15.2f):new Vector3(2,2.6f,2);collider.center=kind==MayhemPropKind.Truck?new Vector3(0,1.8f,0):new Vector3(0,.5f,0);
                if(kind==MayhemPropKind.Truck)MayhemRaiders.Kinematic(root.gameObject);
            }
            return root;
        }
        public void BuildFootballCourt(MayhemStage stage)
        {
            if(footballCourt!=null){footballCourt.Restore();MayhemSwarm.DestroyOwned(footballCourt.gameObject);}
            var go=new GameObject("Open football playfield collision");go.transform.SetParent(transform,false);footballCourt=go.AddComponent<MayhemFootballCourt>();footballCourt.Build(stage,FootballCenter,FootballRotation,FootballHalfSize,FootballGoalHalfWidth,FootballGoalHeight);
        }
        // Per-visual parts looked up once instead of Find / GetComponent for every prop every frame (Quest CPU).
        sealed class VisualParts{public TextMesh label;public Transform cloth,beam,spin,mineLight,keeper,keeperEyes,leftLeg,rightLeg,healthBar;public MayhemHitTarget target;public TextMesh[] faceLabels;}
        readonly Dictionary<Transform,VisualParts> parts=new Dictionary<Transform,VisualParts>();
        VisualParts PartsOf(Transform visual)
        {
            if(parts.TryGetValue(visual,out var p))return p;
            var faces=new List<TextMesh>();foreach(var t in visual.GetComponentsInChildren<TextMesh>(true))if(t.transform.parent==visual)faces.Add(t);
            p=new VisualParts{label=visual.GetComponentInChildren<TextMesh>(true),cloth=visual.Find("Rippling flag"),beam=visual.Find(CarriedFlagBeam),spin=visual.Find("Race spin"),mineLight=visual.Find("Mine light"),keeper=visual.Find("Robot keeper paddle"),keeperEyes=visual.Find("Robot keeper eyes"),leftLeg=visual.Find("Left zombie leg"),rightLeg=visual.Find("Right zombie leg"),healthBar=visual.Find("Building health"),target=visual.GetComponent<MayhemHitTarget>(),faceLabels=faces.ToArray()};
            parts[visual]=p;return p;
        }
        public void Clear(){parts.Clear();if(footballCourt!=null){footballCourt.Restore();MayhemSwarm.DestroyOwned(footballCourt.gameObject);footballCourt=null;}foreach(var visual in visuals.Values)if(visual!=null)MayhemSwarm.DestroyOwned(visual.gameObject);visuals.Clear();foreach(var mesh in meshes)MayhemSwarm.DestroyOwned(mesh);meshes.Clear();replicaTargets.Clear();HidingSpots.Clear();OuterSpots.Clear();Route.Clear();SpawnPoints.Clear();ZombieRoutes.Clear();}
        void OnDestroy(){Clear();pickupModels?.Dispose();foreach(var material in materials.Values)MayhemSwarm.DestroyOwned(material);foreach(var mesh in meshes)MayhemSwarm.DestroyOwned(mesh);}
    }
}
