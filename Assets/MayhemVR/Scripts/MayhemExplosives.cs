using System;using System.Linq;using System.Collections.Generic;using UnityEngine;
namespace MayhemVR {
 [Serializable]public sealed class MayhemExplosiveFrame {public int id,weapon;public ulong owner;public Vector3 position,velocity;public float age;public bool settled,exploded;}
 // Only the host advances gameplay physics. Clients draw snapshots, never calculate damage.
 [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormExplosives")]
    public sealed class MayhemExplosives:MonoBehaviour {
  sealed class Item {public MayhemExplosiveFrame state;public Transform model;public LineRenderer ring;public bool notified;}
  readonly List<Item> items=new List<Item>(24);readonly List<int> remove=new List<int>();readonly RaycastHit[] hits=new RaycastHit[64];MayhemGame game;Material shell,trim,light,blast;int serial;bool replica;float receivedAt;
  public int Count=>items.Count(i=>!i.state.exploded);
  public void Initialize(MayhemGame target){game=target;shell=Mat("Explosive armour",new Color(.25f,.34f,.23f));trim=Mat("Explosive metal",new Color(.52f,.59f,.61f));light=Mat("Explosive warning",new Color(1,.32f,.08f));blast=Mat("Explosion ring",new Color(1,.64f,.08f));}
  static Material Mat(string name,Color colour){var mat=new Material(Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Color")){name=name,color=colour};return mat;}
  static GameObject Part(Transform root,string name,PrimitiveType type,Vector3 position,Vector3 scale,Material material){var go=GameObject.CreatePrimitive(type);go.name=name;go.layer=2;go.transform.SetParent(root,false);go.transform.localPosition=position;go.transform.localScale=scale;var c=go.GetComponent<Collider>();c.enabled=false;MayhemSwarm.DestroyOwned(c);var r=go.GetComponent<Renderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;return go;}
  Item Create(MayhemExplosiveFrame state){var root=new GameObject(state.weapon==(int)WeaponKind.Mine?"Armed proximity mine":"Thrown hand grenade").transform;root.SetParent(transform,false);var item=new Item{state=state,model=root};bool mine=state.weapon==(int)WeaponKind.Mine;
   Part(root,mine?"Mine casing":"Grenade body",mine?PrimitiveType.Cylinder:PrimitiveType.Sphere,Vector3.zero,mine?new Vector3(.65f,.09f,.65f):new Vector3(.26f,.34f,.26f),shell);
   Part(root,"Safety band",PrimitiveType.Cylinder,new Vector3(0,mine?.08f:.11f,0),mine?new Vector3(.57f,.025f,.57f):new Vector3(.27f,.025f,.27f),trim);
   Part(root,"Warning light",PrimitiveType.Sphere,new Vector3(0,mine?.13f:.19f,0),Vector3.one*.08f,light);
   var ring=new GameObject("Blast wave").AddComponent<LineRenderer>();ring.transform.SetParent(root,false);ring.gameObject.layer=2;ring.useWorldSpace=false;ring.sharedMaterial=blast;ring.positionCount=33;ring.loop=false;ring.widthMultiplier=.12f;ring.enabled=false;item.ring=ring;items.Add(item);return item;
  }
  public bool Deploy(ulong owner,WeaponKind kind,Vector3 origin,Vector3 velocity){if(!MayhemRules.Throwable(kind)||Count>=24)return false;if(kind==WeaponKind.Mine){Item oldest=null;int owned=0;foreach(var i in items)if(!i.state.exploded&&i.state.owner==owner&&i.state.weapon==(int)kind){owned++;if(oldest==null)oldest=i;}if(owned>=4){/* the oldest mine goes off (visibly) instead of vanishing */var o=oldest.state;game.ExplosiveDamage(o.owner,kind,o.position,7);o.exploded=true;o.age=0;oldest.notified=true;game.ExplosiveFeedback(o.position);}}var state=new MayhemExplosiveFrame{id=++serial,weapon=(int)kind,owner=owner,position=origin,velocity=Vector3.ClampMagnitude(velocity,24)};var item=Create(state);item.model.position=origin;return true;}
  void Remove(Item item){items.Remove(item);if(item.model!=null)MayhemSwarm.DestroyOwned(item.model.gameObject);}
  public void Clear(){foreach(var i in items)if(i.model!=null)MayhemSwarm.DestroyOwned(i.model.gameObject);items.Clear();}
  public MayhemExplosiveFrame[] Capture()=>items.Select(i=>i.state).ToArray();
  public void Apply(MayhemExplosiveFrame[] frames){replica=true;receivedAt=Time.unscaledTime;if(frames==null){Clear();return;}if(frames.Length>24)return;var live=new HashSet<int>();foreach(var state in frames){live.Add(state.id);var item=items.Find(i=>i.state.id==state.id);if(item==null){item=Create(state);item.model.position=state.position;}item.state=state;if(state.exploded&&!item.notified){game.ExplosiveFeedback(state.position);item.notified=true;}Draw(item);}foreach(var old in items.ToArray())if(!live.Contains(old.state.id))Remove(old);}
  public void Tick(float dt){replica=false;dt=Mathf.Clamp(dt,0,.1f);var physics=game.gameObject.scene.GetPhysicsScene();for(int index=items.Count-1;index>=0;index--){if(index>=items.Count)continue;var item=items[index];var s=item.state;s.age+=dt;if(s.exploded){if(s.age>.55f)Remove(item);else Draw(item);continue;}bool mine=s.weapon==(int)WeaponKind.Mine;
   if(!s.settled){int steps=Mathf.Clamp(Mathf.CeilToInt(dt/.016f),1,7);float step=dt/steps;for(int sub=0;sub<steps;sub++){s.velocity+=Vector3.down*9.81f*step;var delta=s.velocity*step;int n=physics.SphereCast(s.position,.14f,delta.normalized,hits,delta.magnitude,~4,QueryTriggerInteraction.Ignore);float best=float.MaxValue;RaycastHit hit=default;for(int h=0;h<n;h++){var c=hits[h].collider;if(c.GetComponentInParent<MayhemRaider>()!=null||c.GetComponentInParent<MayhemHitTarget>() is MayhemHitTarget t&&t.isPlayer)continue;if(hits[h].distance<best){best=hits[h].distance;hit=hits[h];}}if(best<float.MaxValue){s.position+=delta.normalized*Mathf.Max(0,best-.015f);s.velocity=Vector3.Reflect(s.velocity,hit.normal)*.42f;if(hit.normal.y>.65f){s.velocity.x*=.7f;s.velocity.z*=.7f;if(mine||s.velocity.sqrMagnitude<1.2f){s.velocity=Vector3.zero;s.settled=true;break;}}}else s.position+=delta;}}
   bool detonate=!mine&&s.age>=2.5f||mine&&s.settled&&s.age>=1f&&(game.ExplosiveEnemyNear(s.owner,s.position,3.8f)||game.ExplosiveOwnerNear(s.owner,s.position,1.4f));
   if(detonate){game.ExplosiveDamage(s.owner,(WeaponKind)s.weapon,s.position,mine?7:8);s.exploded=true;s.age=0;item.notified=true;game.ExplosiveFeedback(s.position);}else if(s.age>(mine?90:8)){Remove(item);continue;}
   item.model.position=s.position;Draw(item);
  }}
  void LateUpdate(){if(!replica)return;float age=Mathf.Clamp(Time.unscaledTime-receivedAt,0,.18f),blend=1-Mathf.Exp(-20*Time.deltaTime);foreach(var item in items){var s=item.state;var predicted=s.position;if(!s.settled&&!s.exploded)predicted+=s.velocity*age+Vector3.down*(4.905f*age*age);item.model.position=Vector3.Lerp(item.model.position,predicted,blend);}}
  void Draw(Item item){var s=item.state;item.ring.enabled=s.exploded;for(int i=0;i<item.model.childCount;i++){var child=item.model.GetChild(i);if(child==item.ring.transform)continue;child.gameObject.SetActive(!s.exploded);}if(s.exploded){float radius=Mathf.Lerp(.3f,8,Mathf.Clamp01(s.age/.55f));for(int i=0;i<33;i++){float angle=i*Mathf.PI/16;item.ring.SetPosition(i,new Vector3(Mathf.Cos(angle)*radius,.12f,Mathf.Sin(angle)*radius));}}else if(s.weapon==(int)WeaponKind.Grenade)item.model.Rotate(new Vector3(97,151,63)*Time.deltaTime);}
  void OnDestroy(){Clear();foreach(var m in new[]{shell,trim,light,blast})if(m!=null)MayhemSwarm.DestroyOwned(m);}
 }
 public sealed partial class MayhemGame {
  MayhemExplosives explosives;
  public MayhemExplosives Explosives=>explosives;
  void CreateExplosives(){explosives=Child("Grenades and mines").AddComponent<MayhemExplosives>();explosives.Initialize(this);player.ExplosiveReleased+=(origin,velocity,kind)=>multiplayer.RequestExplosive(origin,velocity,kind);}
  public void DeployExplosive(ulong owner,WeaponKind kind,Vector3 origin,Vector3 velocity){if(IsFighting&&IsAuthority||LobbyPractice)explosives.Deploy(owner,kind,origin,velocity);}
  public void ExplosiveFeedback(Vector3 point){Burst(point);PlayAt(downClip,point,1);if(Vector3.Distance(point,player.BodyPosition)<12)player.PulseHand(-1,.35f,.1f);}
  // Mines also go off under the one who laid them (stepping right onto it, so dropping one at your feet is safe until you come back).
  public bool ExplosiveOwnerNear(ulong owner,Vector3 point,float radius)=>Match!=null&&Match.Fighters.TryGetValue(owner,out var me)&&me.Alive&&Vector3.Distance(point,me.position)<radius;
  public bool ExplosiveEnemyNear(ulong owner,Vector3 point,float radius){
   // Plain loops: this runs for every armed mine every frame, so no LINQ closures.
   float r2=radius*radius;
   if(LobbyPractice){foreach(var t in MayhemPracticeTarget.Active)if((point-t.transform.position).sqrMagnitude<r2)return true;return false;}
   if(Match==null)return false;foreach(var a in raiders.Actors())if((point-a.transform.position).sqrMagnitude<r2)return true;
   foreach(var p in Match.Props)if(p.active&&p.health>0&&p.kind==(int)MayhemPropKind.Zombie&&(point-p.position).sqrMagnitude<r2)return true;
   if(Match.Pvp)foreach(var f in Match.Fighters.Values)if(f.Alive&&!Match.Friendly(owner,f.id)&&(point-f.position).sqrMagnitude<r2)return true;
   return false;
  }
  public void ExplosiveDamage(ulong owner,WeaponKind kind,Vector3 point,float radius){var scene=gameObject.scene.GetPhysicsScene();if(LobbyPractice){foreach(var t in MayhemPracticeTarget.Active.ToArray())if(Vector3.Distance(point,t.transform.position)<radius&&MayhemGeometry.ClearSight(scene,point,t.transform.position))t.Hit(10);return;}if(!IsAuthority||Match==null||!Match.CanSimulate)return;
   foreach(var alien in raiders.Actors().ToArray())if(Vector3.Distance(point,alien.transform.position)<radius&&MayhemGeometry.ClearSight(scene,point,alien.transform.position))alien.TakeHit(10,owner);
   Match.Explode(owner,kind,point,radius);
  }
 }
 public sealed partial class MayhemMatch {
  public void Explode(ulong owner,WeaponKind kind,Vector3 point,float radius){var scene=game.gameObject.scene.GetPhysicsScene();foreach(var fighter in Fighters.Values.ToArray())if(fighter.Alive&&(kind==WeaponKind.Mine&&fighter.id==owner||Pvp&&fighter.id!=owner&&!Friendly(owner,fighter.id))&&Vector3.Distance(point,fighter.position)<radius&&MayhemGeometry.ClearSight(scene,point,fighter.position))DamagePlayer(fighter.id,owner,MayhemRules.Damage(kind,false),kind);
   foreach(var prop in Props.ToArray())if(prop.active&&prop.health>0&&(prop.kind==(int)MayhemPropKind.Zombie||prop.kind==(int)MayhemPropKind.Generator)&&Vector3.Distance(point,prop.position)<radius&&MayhemGeometry.ClearSight(scene,point,prop.position)){var target=MayhemHitTarget.Find(false,0,prop.id);if(target!=null)Hit(target,owner,kind);}
  }
 }
 public sealed partial class MayhemMultiplayer {
  public void RequestExplosive(Vector3 origin,Vector3 velocity,WeaponKind kind){if(game.LobbyPractice||!Connected||IsHost){game.DeployExplosive(LocalId,kind,origin,velocity);return;}Send(0,new Message{kind="shot",start=origin,direction=velocity.sqrMagnitude>.01f?velocity.normalized:Vector3.forward,end=velocity,weapon=(int)kind,hand=Vector3.Distance(origin,game.Player.LeftAim.position)<Vector3.Distance(origin,game.Player.RightAim.position)?0:1});}
 }
}
