using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace WormsVR
{
    // Pursuing pilots fire slow, visible shots at a locked aim point. No homing.
    public sealed class WormRaiders : MonoBehaviour
    {
        [Serializable] public sealed class RaiderFrame
        { public int id,hp;public Vector3 position;public Quaternion rotation;public float charge,paint; }
        [Serializable] public sealed class BulletFrame
        { public int id;public Vector3 position,velocity;public float life; }
        [Serializable] public sealed class Frame
        { public RaiderFrame[] pilots;public BulletFrame[] bullets; }
        sealed class Pilot
        {
            public WormRaider Actor;public float Cooldown,Charge,OrbitAngle,OrbitTime;public bool OrbitStarted;public Vector3 Home,LastSeen;public float Memory,BurnUntil,NextBurn;public ulong PaintOwner;
            public bool HasOrder,CachedVisible;public float NextSight,CachedNearest;public Vector3 CachedTarget;public Vector3 Order;public Vector3 Aim,TargetPosition;public Quaternion TargetRotation;
        }
        sealed class Bullet
        { public int Id;public Transform Visual;public Vector3 Position,Velocity;public float Life; }
        readonly Dictionary<int,Pilot> pilots=new Dictionary<int,Pilot>();
        readonly Dictionary<int,Bullet> bullets=new Dictionary<int,Bullet>();
        readonly List<Pilot> simulationPilots=new List<Pilot>(MaxActiveShips);readonly List<Bullet> simulationBullets=new List<Bullet>(128);readonly List<WormRaider> actorList=new List<WormRaider>(MaxActiveShips);
        static readonly float[] AvoidanceAngles={45,-45,90,-90};
        readonly List<Material> materials=new List<Material>();
        readonly RaycastHit[] sceneryHits=new RaycastHit[24];
        WormGame game;Mesh hoop;Material shell,suit,skin,white,black,hair,glow,red;
        bool replica;int nextPilot=1,nextBullet=1;float simulationClock;
        public const int MaxActiveShips=10;
        public int Count=>pilots.Count;
        public int RemainingHealth { get { int total=0;foreach(var pilot in pilots.Values)total+=pilot.Actor.Health;return total; } }
        public event Action<int> PlayerHit;
        public event Action<Vector3,int> BodyHit;
        public event Action<WormRaider> ShipDestroyed;
        public event Action<Vector3> PilotDestroyed;
        public void Initialize(WormGame owner)
        {
            game=owner;
            if(hoop!=null)return;
            shell=Mat("Ball cage",new Color(.30f,.49f,.65f));suit=Mat("Pilot purple",new Color(.65f,.2f,.85f));
            skin=Mat("Pilot face",new Color(1,.64f,.35f));white=Mat("Eyes",Color.white);black=Mat("Pupils",new Color(.015f,.02f,.03f));
            hair=Mat("Wild pink hair",new Color(1,.17f,.5f));glow=Mat("Ball glow",new Color(1,.79f,.08f),true);red=Mat("Enemy shots",new Color(1,.18f,.035f),true);
            hoop=CreateHoop();
        }
        Material Mat(string name,Color color,bool unlit=false)
        {
            var material=new Material(Shader.Find(unlit?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit")){name=name,color=color};
            if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",color);
            materials.Add(material);return material;
        }
        GameObject Shape(Transform parent,string name,PrimitiveType type,Vector3 position,Vector3 scale,Material material)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.layer=2;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;
            var collider=go.GetComponent<Collider>();collider.enabled=false;WormSwarm.DestroyOwned(collider);
            var renderer=go.GetComponent<Renderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;return go;
        }
        Pilot CreatePilot(int id,Vector3 position)
        {
            var root=new GameObject("Professor Wobble spaceship");root.transform.SetParent(transform,false);root.transform.position=position;
            root.transform.localScale=Vector3.one*1.35f;
            root.AddComponent<SphereCollider>().radius=.95f;
            var actor=root.AddComponent<WormRaider>();actor.Initialize(this,id);
            Shape(root.transform,"Silver flying saucer hull",PrimitiveType.Sphere,new Vector3(0,-.20f,0),new Vector3(2.15f,.42f,1.65f),shell);
            Shape(root.transform,"Gold saucer rim",PrimitiveType.Sphere,new Vector3(0,-.12f,0),new Vector3(2.20f,.12f,1.72f),glow);
            Shape(root.transform,"Raised open cockpit",PrimitiveType.Sphere,new Vector3(0,.02f,-.08f),new Vector3(1.05f,.32f,.92f),suit);
            for(int side=-1;side<=1;side+=2)
            {
                var wing=Shape(root.transform,"Swept side fin",PrimitiveType.Sphere,new Vector3(side*.96f,-.06f,-.26f),new Vector3(.65f,.14f,1.20f),shell);
                wing.transform.localRotation=Quaternion.Euler(0,side*-28,0);
                Shape(root.transform,"Engine pod",PrimitiveType.Sphere,new Vector3(side*.65f,-.16f,-.70f),new Vector3(.34f,.34f,.60f),shell);
                Shape(root.transform,"Bright engine exhaust",PrimitiveType.Sphere,new Vector3(side*.65f,-.16f,-1.02f),new Vector3(.24f,.24f,.16f),glow);
                Shape(root.transform,"Front running light",PrimitiveType.Sphere,new Vector3(side*.76f,-.10f,.57f),Vector3.one*.13f,white);
            }
            Shape(root.transform,"Round purple suit",PrimitiveType.Sphere,new Vector3(0,.20f,0),new Vector3(.65f,.72f,.55f),suit);
            Shape(root.transform,"Oversized head",PrimitiveType.Sphere,new Vector3(0,.73f,.04f),new Vector3(.62f,.60f,.57f),skin);
            Shape(root.transform,"Ridiculous nose",PrimitiveType.Sphere,new Vector3(0,.69f,.40f),new Vector3(.22f,.19f,.25f),skin);
            for(int side=-1;side<=1;side+=2)
            {
                Shape(root.transform,"Googly eye",PrimitiveType.Sphere,new Vector3(side*.17f,.83f,.29f),Vector3.one*.25f,white);
                Shape(root.transform,"Pupil",PrimitiveType.Sphere,new Vector3(side*.17f,.83f,.405f),Vector3.one*.11f,black);
                var arm=Shape(root.transform,"Waving arm",PrimitiveType.Sphere,new Vector3(side*.43f,.33f,.04f),new Vector3(.20f,.52f,.22f),suit);
                arm.transform.localRotation=Quaternion.Euler(0,0,side*55);
                Shape(root.transform,"Boot",PrimitiveType.Sphere,new Vector3(side*.21f,-.27f,.15f),new Vector3(.27f,.26f,.4f),shell);
            }
            for(int i=-1;i<=1;i++)Shape(root.transform,"Pink hair puff",PrimitiveType.Sphere,new Vector3(i*.22f,1.06f,.03f),Vector3.one*.29f,hair);
            Shape(root.transform,"Silly grin",PrimitiveType.Sphere,new Vector3(0,.56f,.315f),new Vector3(.24f,.08f,.05f),black);
            actor.Muzzle=Shape(root.transform,"Warning muzzle",PrimitiveType.Sphere,new Vector3(0,-.15f,.99f),Vector3.one*.18f,red).transform;
            actor.HealthBar=Shape(root.transform,"Ten-hit health bar",PrimitiveType.Cube,new Vector3(0,1.50f,0),new Vector3(1.5f,.09f,.09f),glow).transform;
            return new Pilot{Actor=actor,Cooldown=1.0f,TargetPosition=position,TargetRotation=Quaternion.identity,Home=position,LastSeen=position};
        }
        public bool TryGet(int id,out WormRaider actor){if(pilots.TryGetValue(id,out var pilot)&&pilot.Actor.Health>0){actor=pilot.Actor;return true;}actor=null;return false;}
        public List<WormRaider> Actors(){var list=actorList;list.Clear();foreach(var pilot in pilots.Values)list.Add(pilot.Actor);return list;}
        public void Order(int id,Vector3 position){if(pilots.TryGetValue(id,out var pilot)){pilot.HasOrder=true;pilot.Order=position;}}
        public WormRaider TrySpawn(Vector3 position,bool atSplit=false)=>TrySpawn(position,position);
        public WormRaider TrySpawn(Vector3 position,Vector3 rally)
        {
            if(replica||pilots.Count>=MaxActiveShips)return null;
            var pilot=CreatePilot(nextPilot++,position);pilot.Home=rally+Vector3.up*8;pilot.LastSeen=rally;pilot.Memory=15;
            pilots.Add(pilot.Actor.Id,pilot);return pilot.Actor;
        }
        internal bool Damage(WormRaider actor,int amount=1,ulong shooter=0)
        {
            if(replica||actor==null||!pilots.ContainsKey(actor.Id)||actor.Health<=0)return false;
            game?.Match?.Cue(WormFeedbackKind.Hit,actor.transform.position,shooter);actor.LastDamager=shooter;actor.SetHealth(actor.Health-Mathf.Clamp(amount,1,10));
            if(actor.Health==0)
            {
                pilots.Remove(actor.Id);ShipDestroyed?.Invoke(actor);var point=actor.transform.position;actor.gameObject.SetActive(false);WormSwarm.DestroyOwned(actor.gameObject);PilotDestroyed?.Invoke(point);
            }
            return true;
        }
        void Update()
        {
            if(game==null)return;
            if(replica)
            {
                float blend=1-Mathf.Exp(-18*Time.deltaTime);
                foreach(var pilot in pilots.Values)
                {
                    pilot.Actor.transform.position=Vector3.Lerp(pilot.Actor.transform.position,pilot.TargetPosition,blend);
                    pilot.Actor.transform.rotation=Quaternion.Slerp(pilot.Actor.transform.rotation,pilot.TargetRotation,blend);
                }
                foreach(var bullet in bullets.Values){bullet.Position+=bullet.Velocity*Time.deltaTime;bullet.Visual.position=bullet.Position;}
                return;
            }
            if(game.IsFighting)AdvanceSimulation(Time.deltaTime,game.CombatTargets());
        }
        public void AdvanceSimulation(float seconds,IReadOnlyList<Vector3> targets)
        {
            if(replica||targets==null||targets.Count==0)return;simulationClock+=seconds;
            simulationPilots.Clear();simulationPilots.AddRange(pilots.Values);
            foreach(var pilot in simulationPilots)
            {
                var actor=pilot.Actor;
                if(pilot.BurnUntil>simulationClock&&simulationClock>=pilot.NextBurn){pilot.NextBurn=simulationClock+.3f;if(Damage(actor,1,pilot.PaintOwner)&&actor.Health<=0)continue;}
                Vector3 position=actor.transform.position;
                if(simulationClock>=pilot.NextSight)
                {
                    pilot.NextSight=simulationClock+.14f+(actor.Id%4)*.009f;pilot.CachedVisible=false;pilot.CachedNearest=float.MaxValue;
                    foreach(var candidate in targets)
                    {
                        float distance=(candidate-position).sqrMagnitude;
                        if(distance<pilot.CachedNearest&&distance<65*65&&WormGeometry.ClearSight(gameObject.scene.GetPhysicsScene(),position,candidate))
                        {pilot.CachedNearest=distance;pilot.CachedTarget=candidate;pilot.CachedVisible=true;}
                    }
                }
                Vector3 target=pilot.CachedVisible?pilot.CachedTarget:pilot.LastSeen;float nearest=pilot.CachedNearest;bool visible=pilot.CachedVisible;
                if(visible){pilot.LastSeen=target;pilot.Memory=3;}else{pilot.Memory=Mathf.Max(0,pilot.Memory-seconds);pilot.Charge=0;target=pilot.Memory>0?pilot.LastSeen:pilot.Home;}

                Vector3 away=position-target;away.y=0;if(away.sqrMagnitude<.01f)away=Vector3.back;away.Normalize();
                // Continuously circle the nearest player; the orbit follows their flight.
                if(!pilot.OrbitStarted){pilot.OrbitAngle=Mathf.Atan2(away.z,away.x);pilot.OrbitStarted=true;}
                pilot.OrbitTime+=seconds;pilot.OrbitAngle+=seconds*1.35f*(actor.Id%2==0?1:-1);
                float radius=5.5f+Mathf.Sin(pilot.OrbitTime*1.1f+actor.Id)*1.5f;
                if(!visible&&pilot.Memory<=0)radius=12;
                Vector3 desired=target+new Vector3(Mathf.Cos(pilot.OrbitAngle)*radius,(visible?2.5f:0)+Mathf.Sin(pilot.OrbitTime*1.7f+actor.Id)*1.3f,Mathf.Sin(pilot.OrbitAngle)*radius);
                if(pilot.HasOrder)desired=pilot.Order;
                Vector3 nextPosition=Vector3.MoveTowards(position,desired,13.5f*(game.Match?.EnemySpeed??1)*seconds);
                if(SceneryBlocked(position,nextPosition,1.3f))
                {
                    var delta=nextPosition-position;bool bypass=false;
                    foreach(float angle in AvoidanceAngles){var side=position+Quaternion.Euler(0,angle,0)*delta;if(!SceneryBlocked(position,side,1.3f)){nextPosition=side;bypass=true;break;}}
                    if(!bypass)nextPosition=position+Vector3.up*13.5f*(game.Match?.EnemySpeed??1)*seconds;
                }
                actor.transform.position=nextPosition;
                var facing=target-actor.transform.position;facing.y=0;
                if(facing.sqrMagnitude>.01f)actor.transform.rotation=Quaternion.LookRotation(facing);
                pilot.Cooldown-=seconds;
                if(pilot.Charge>0)
                {
                    pilot.Charge=Mathf.Max(0,pilot.Charge-seconds);
                    actor.Muzzle.localScale=Vector3.one*(.18f+(1-pilot.Charge/.35f)*.2f);
                    if(pilot.Charge==0)
                    {
                        if(visible&&WormGeometry.ClearSight(gameObject.scene.GetPhysicsScene(),actor.Muzzle.position,pilot.Aim))SpawnProjectile(actor.Muzzle.position,pilot.Aim);
                        pilot.Cooldown=(1.1f+(actor.Id%3)*.15f)*(game.Match?.EnemyFireInterval??1);actor.Muzzle.localScale=Vector3.one*.18f;
                    }
                }
                else if(visible&&pilot.Cooldown<=0&&nearest<45*45)
                {pilot.Aim=target;pilot.Charge=.35f;}
            }
            simulationBullets.Clear();simulationBullets.AddRange(bullets.Values);
            foreach(var bullet in simulationBullets)
            {
                bullet.Life-=seconds;Vector3 next=bullet.Position+bullet.Velocity*seconds;
                float distance=Vector3.Distance(bullet.Position,next);bool blocked=false;
                blocked=SceneryBlocked(bullet.Position,next,.12f);
                bool hit=false;Vector3 body=default;
                if(!blocked)foreach(var target in targets)if(DistanceToSegmentSquared(target,bullet.Position,next)<.42f*.42f){hit=true;body=target;break;}
                if(hit){PlayerHit?.Invoke(1);BodyHit?.Invoke(body,1);}
                if(hit||blocked||bullet.Life<=0)RemoveBullet(bullet.Id);
                else{bullet.Position=next;bullet.Visual.position=next;}
            }
        }
        public void Investigate(Vector3 point){foreach(var pilot in pilots.Values)if(Vector3.Distance(pilot.Actor.transform.position,point)<55){pilot.LastSeen=point;pilot.Memory=3;}}
        internal void Coat(WormRaider actor,ulong shooter)
        {
            if(!pilots.TryGetValue(actor.Id,out var pilot))return;pilot.BurnUntil=simulationClock+1.6f;pilot.NextBurn=simulationClock+.3f;pilot.PaintOwner=shooter;
            TintPaint(actor);
        }
        static void TintPaint(WormRaider actor)
        {
            foreach(var renderer in actor.GetComponentsInChildren<Renderer>())if(renderer.name.Contains("hull")||renderer.name.Contains("fin")){var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",Color.magenta);block.SetColor("_Color",Color.magenta);renderer.SetPropertyBlock(block);}
        }
        public void SpawnProjectile(Vector3 start,Vector3 aim)
        {
            if(replica||bullets.Count>=48||(aim-start).sqrMagnitude<.01f)return;
            var go=Shape(transform,"Dodgeable enemy shot",PrimitiveType.Sphere,Vector3.zero,Vector3.one*.24f,red);
            var velocity=(aim-start).normalized*(17f*(game.Match?.EnemySpeed??1));go.transform.SetPositionAndRotation(start,Quaternion.LookRotation(velocity));
            int id=nextBullet++;bullets[id]=new Bullet{Id=id,Visual=go.transform,Position=start,Velocity=velocity,Life=5};
        }
        bool SceneryBlocked(Vector3 start,Vector3 end,float radius)
        {
            return !WormGeometry.ClearSight(gameObject.scene.GetPhysicsScene(),start,end,radius);
        }

        static float DistanceToSegmentSquared(Vector3 point,Vector3 start,Vector3 end)
        {var segment=end-start;float t=segment.sqrMagnitude<.00001f?0:Mathf.Clamp01(Vector3.Dot(point-start,segment)/segment.sqrMagnitude);return(point-(start+segment*t)).sqrMagnitude;}
        void RemoveBullet(int id){if(bullets.TryGetValue(id,out var bullet)){bullet.Visual.gameObject.SetActive(false);WormSwarm.DestroyOwned(bullet.Visual.gameObject);bullets.Remove(id);}}
        public Frame CaptureNetworkFrame()
        {
            var enemies=new List<RaiderFrame>();foreach(var pilot in pilots.Values)enemies.Add(new RaiderFrame{id=pilot.Actor.Id,hp=pilot.Actor.Health,position=pilot.Actor.transform.position,rotation=pilot.Actor.transform.rotation,charge=pilot.Charge,paint=Mathf.Max(0,pilot.BurnUntil-simulationClock)});
            var shots=new List<BulletFrame>();foreach(var bullet in bullets.Values)shots.Add(new BulletFrame{id=bullet.Id,position=bullet.Position,velocity=bullet.Velocity,life=bullet.Life});
            return new Frame{pilots=enemies.ToArray(),bullets=shots.ToArray()};
        }
        public void ApplyNetworkFrame(Frame frame)
        {
            if(frame==null||frame.pilots==null||frame.bullets==null||frame.pilots.Length>MaxActiveShips||frame.bullets.Length>48)return;
            replica=true;var live=new HashSet<int>();
            foreach(var item in frame.pilots)
            {
                live.Add(item.id);
                if(!pilots.TryGetValue(item.id,out var pilot)){pilot=CreatePilot(item.id,item.position);pilots.Add(item.id,pilot);}
                if(item.paint>0)TintPaint(pilot.Actor);
                pilot.TargetPosition=item.position;pilot.TargetRotation=item.rotation;pilot.Actor.SetHealth(item.hp);
                pilot.Actor.Muzzle.localScale=Vector3.one*(.18f+(item.charge>0?1-item.charge/.35f:0)*.2f);
            }
            foreach(var id in new List<int>(pilots.Keys))if(!live.Contains(id)){pilots[id].Actor.gameObject.SetActive(false);WormSwarm.DestroyOwned(pilots[id].Actor.gameObject);pilots.Remove(id);}
            live.Clear();
            foreach(var item in frame.bullets)
            {
                live.Add(item.id);
                if(!bullets.TryGetValue(item.id,out var bullet))
                {var go=Shape(transform,"Network enemy shot",PrimitiveType.Sphere,Vector3.zero,Vector3.one*.24f,red);bullet=new Bullet{Id=item.id,Visual=go.transform};bullets.Add(item.id,bullet);}
                bullet.Position=item.position;bullet.Velocity=item.velocity;bullet.Life=item.life;bullet.Visual.position=item.position;
            }
            foreach(var id in new List<int>(bullets.Keys))if(!live.Contains(id))RemoveBullet(id);
        }
        public void Clear()
        {
            foreach(var pilot in pilots.Values)if(pilot.Actor!=null){pilot.Actor.gameObject.SetActive(false);WormSwarm.DestroyOwned(pilot.Actor.gameObject);}
            simulationClock=0;pilots.Clear();foreach(var id in new List<int>(bullets.Keys))RemoveBullet(id);replica=false;
        }
        static Mesh CreateHoop()
        {
            const int around=32,tube=6;var vertices=new Vector3[around*tube];var triangles=new int[around*tube*6];int t=0;
            for(int i=0;i<around;i++)for(int j=0;j<tube;j++)
            {
                float a=i*Mathf.PI*2/around,b=j*Mathf.PI*2/tube,r=.9f+Mathf.Cos(b)*.065f;
                vertices[i*tube+j]=new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,Mathf.Sin(b)*.065f);
                int v=i*tube+j,n=((i+1)%around)*tube+j,k=i*tube+(j+1)%tube,l=((i+1)%around)*tube+(j+1)%tube;
                triangles[t++]=v;triangles[t++]=n;triangles[t++]=k;triangles[t++]=k;triangles[t++]=n;triangles[t++]=l;
            }
            var mesh=new Mesh{name="Open flying ball hoop"};mesh.vertices=vertices;mesh.triangles=triangles;mesh.RecalculateNormals();return mesh;
        }
        void OnDestroy(){Clear();foreach(var material in materials)if(material!=null)WormSwarm.DestroyOwned(material);if(hoop!=null)WormSwarm.DestroyOwned(hoop);}
    }
    public sealed class WormRaider:MonoBehaviour
    {
        WormRaiders owner;
        public int Id{get;private set;}
        public int Health{get;private set;}=10;
        public Transform Muzzle,HealthBar;
        internal void Initialize(WormRaiders value,int id){owner=value;Id=id;Health=10;}
        internal void SetHealth(int value){Health=Mathf.Clamp(value,0,10);if(HealthBar!=null)HealthBar.localScale=new Vector3(1.5f*Health/10f,.09f,.09f);}
        public ulong LastDamager;
        public bool TakeHit(int damage=1,ulong shooter=0){return owner!=null&&owner.Damage(this,damage,shooter);}
        public void Coat(ulong shooter){if(owner!=null)owner.Coat(this,shooter);}
    }
}
