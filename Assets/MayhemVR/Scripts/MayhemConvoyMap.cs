using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace MayhemVR
{
    public struct MayhemMapContact
    {
        public long id;public Vector3 position;public float heading;public int kind;
        public MayhemMapContact(long id,Vector3 position,float heading,int kind){this.id=id;this.position=position;this.heading=heading;this.kind=kind;}
    }
    public static class MayhemConvoyMapRules
    {
        public const float Radius=100f,SpottingRange=65f;
        public static Vector2 Project(Vector3 point,Vector3 center,float size=300)
        {return new Vector2(point.x-center.x,point.z-center.z)*(size/(Radius*2));}
        public static bool Spotted(MayhemFighter enemy,MayhemFighter viewer,IReadOnlyList<MayhemFighter> fighters,PhysicsScene world)
        {
            if(enemy==null||viewer==null||!viewer.Alive||!enemy.Alive||enemy.team==viewer.team)return false;
            foreach(var ally in fighters)
                if(ally.Alive&&ally.team==viewer.team&&(ally.position-enemy.position).sqrMagnitude<=SpottingRange*SpottingRange&&MayhemGeometry.ClearSight(world,ally.position+Vector3.up*.4f,enemy.position+Vector3.up*.4f))return true;
            return false;
        }
        // Segment clipping keeps roads, trails and off-screen route vertices inside the panel.
        public static bool Clip(ref Vector2 a,ref Vector2 b,float half)
        {
            Vector2 d=b-a;float from=0,to=1;
            if(!Edge(-d.x,a.x+half,ref from,ref to)||!Edge(d.x,half-a.x,ref from,ref to)||!Edge(-d.y,a.y+half,ref from,ref to)||!Edge(d.y,half-a.y,ref from,ref to))return false;
            var start=a;a=start+d*from;b=start+d*to;return true;
        }
        static bool Edge(float p,float q,ref float from,ref float to)
        {if(Mathf.Abs(p)<.00001f)return q>=0;float r=q/p;if(p<0){if(r>to)return false;from=Mathf.Max(from,r);}else{if(r<from)return false;to=Mathf.Min(to,r);}return true;}
    }
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormConvoyMap")]
    public sealed class MayhemConvoyMap:MonoBehaviour
    {
        MayhemGame game;Canvas canvas;MayhemConvoyMapGraphic graphic;Text distanceText;
        readonly List<MayhemMapContact> contacts=new List<MayhemMapContact>();readonly List<Bounds> buildings=new List<Bounds>();
        int shownDistance=-1,shownHull=-1;
        string scenePath="";float nextSample;MayhemMission currentMission;
        public void Initialize(MayhemGame owner)
        {
            game=owner;
            var root=new GameObject("Convoy tactical map",typeof(RectTransform),typeof(Canvas));root.transform.SetParent(game.Player.View,false);
            canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=game.Player.View.GetComponent<Camera>();canvas.sortingOrder=5;
            var rect=root.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(330,370);rect.localScale=Vector3.one*.002f;rect.localPosition=new Vector3(.94f,-.64f,2.4f);
            var panel=new GameObject("Map",typeof(RectTransform),typeof(CanvasRenderer),typeof(MayhemConvoyMapGraphic));panel.transform.SetParent(root.transform,false);
            panel.GetComponent<RectTransform>().sizeDelta=new Vector2(300,300);graphic=panel.GetComponent<MayhemConvoyMapGraphic>();graphic.raycastTarget=false;
            Label(root.transform,"CONVOY / NORTH UP",new Vector2(0,166),new Vector2(320,26),20);
            Label(root.transform,"<color=#4BFFBA>YOU</color>  <color=#46B9FF>ALLY</color>  <color=#FF6268>ENEMY</color>  <color=#FFC34B>TRUCK</color>",new Vector2(0,-164),new Vector2(330,26),14);
            distanceText=Label(root.transform,"200 m view",new Vector2(0,-188),new Vector2(330,24),15);
            // HUD layer (5) like the rest of the VR HUD, so the sniper scope camera doesn't render the map.
            foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=5;
            root.SetActive(false);
        }
        static Text Label(Transform parent,string label,Vector2 position,Vector2 size,int fontSize)
        {
            var go=new GameObject(label,typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);var rect=go.GetComponent<RectTransform>();rect.anchoredPosition=position;rect.sizeDelta=size;
            var text=go.GetComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=fontSize;text.text=label;text.color=Color.white;text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;text.supportRichText=true;return text;
        }
        void Update()
        {
            if(game==null||canvas==null)return;
            bool enabled=game.IsConvoyMission&&game.IsFighting&&!game.ResultsActive&&game.LocalFighter!=null&&game.LocalFighter.Alive;
            canvas.gameObject.SetActive(enabled&&game.Player.IsVR);
            if(!enabled){graphic.ResetHistory();nextSample=0;return;}
            if(Time.unscaledTime<nextSample)return;nextSample=Time.unscaledTime+.1f;
            var state=game.ConvoyMapState;if(state==null)return;currentMission=(MayhemMission)state.mission;
            if(scenePath!=game.ActiveScenePath){scenePath=game.ActiveScenePath;ScanBuildings();graphic.ResetHistory();}
            var local=game.LocalFighter;var truck=Array.Find(state.props,p=>p.active&&p.kind==(int)MayhemPropKind.Truck);
            if(truck==null){canvas.gameObject.SetActive(false);graphic.ResetHistory();return;}
            contacts.Clear();bool pvp=state.mode==(int)MayhemRoomMode.PlayerVersusPlayer;
            foreach(var fighter in state.fighters)
            {
                if(!fighter.Alive||fighter.id==game.LocalId)continue;
                bool friendly=!pvp||fighter.team==local.team;
                if(!friendly&&!MayhemConvoyMapRules.Spotted(fighter,local,state.fighters,gameObject.scene.GetPhysicsScene()))continue;
                contacts.Add(new MayhemMapContact((long)fighter.id,fighter.position,0,friendly?1:2));
            }
            // Your symbol follows the headset rather than delayed network snapshots.
            contacts.Add(new MayhemMapContact((long)game.LocalId,game.Player.BodyPosition,game.Player.View.eulerAngles.y,0));
            if(!pvp)
            {
                var enemies=game.ConvoyMapEnemies;
                if(enemies?.pilots!=null)foreach(var alien in enemies.pilots)if(alien.hp>0)contacts.Add(new MayhemMapContact(-1L-alien.id,alien.position,alien.rotation.eulerAngles.y,2));
            }
            graphic.SetMap(truck.position,truck.rotation.eulerAngles.y,state.route,buildings,contacts,Time.unscaledTime);
            int distance=Mathf.RoundToInt(new Vector2(game.Player.BodyPosition.x-truck.position.x,game.Player.BodyPosition.z-truck.position.z).magnitude);
            int hull=Mathf.RoundToInt(truck.health);if(distance!=shownDistance||hull!=shownHull){shownDistance=distance;shownHull=hull;distanceText.text="200 m view / Truck "+distance+" m  /  Hull "+hull+"%";}
        }
        void ScanBuildings()
        {
            buildings.Clear();foreach(var renderer in FindObjectsByType<MeshRenderer>())
            {
                if(renderer.transform.IsChildOf(game.transform))continue;
                var bounds=renderer.bounds;
                if(bounds.size.y<4||bounds.size.x<3||bounds.size.z<3||bounds.size.x>130||bounds.size.z>130)continue;
                buildings.Add(bounds);if(buildings.Count>=256)break;
            }
        }
        public void DrawDesktop(float width,float height)
        {
            if(game==null||graphic==null||!game.IsConvoyMission||currentMission!=MayhemMission.Convoy||!game.IsFighting||game.LocalFighter==null||!game.LocalFighter.Alive)return;
            var outer=new Rect(width-259,height-298,239,278);GUI.color=Color.white;
            GUI.DrawTexture(new Rect(outer.x,outer.y+27,239,239),graphic.DesktopTexture(),ScaleMode.StretchToFill,false);
            GUI.Label(new Rect(outer.x,outer.y,239,25),"CONVOY RADAR / NORTH");GUI.Label(new Rect(outer.x,outer.y+266,245,28),distanceText.text);
        }
        void OnDestroy(){if(canvas!=null)MayhemSwarm.DestroyOwned(canvas.gameObject);}
    }
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormConvoyMapGraphic")]
    public sealed class MayhemConvoyMapGraphic:MaskableGraphic
    {
        public static readonly Color32 You=new Color32(75,255,186,255),Ally=new Color32(70,185,255,255),Enemy=new Color32(255,98,104,255),Truck=new Color32(255,195,75,255);
        struct TrackPoint{public Vector3 position;public float time;public TrackPoint(Vector3 p,float t){position=p;time=t;}}
        readonly Dictionary<long,List<TrackPoint>> trails=new Dictionary<long,List<TrackPoint>>();readonly List<MayhemMapContact> contacts=new List<MayhemMapContact>();readonly List<Bounds> buildings=new List<Bounds>();
        Vector3 center;Vector3[] route=Array.Empty<Vector3>();float heading,now;Texture2D desktop;Color32[] pixels;bool desktopDirty=true;
        public void ResetHistory(){if(trails.Count>0){trails.Clear();SetVerticesDirty();desktopDirty=true;}}
        public void SetMap(Vector3 truck,float truckHeading,Vector3[] path,IReadOnlyList<Bounds> scenery,IReadOnlyList<MayhemMapContact> blips,float time)
        {
            center=truck;heading=truckHeading;route=path??Array.Empty<Vector3>();now=time;buildings.Clear();for(int i=0;i<scenery.Count;i++)buildings.Add(scenery[i]);contacts.Clear();var visible=new HashSet<long>();
            for(int i=0;i<blips.Count;i++)
            {
                var blip=blips[i];visible.Add(blip.id);
                if(!trails.TryGetValue(blip.id,out var trail)){trail=new List<TrackPoint>();trails[blip.id]=trail;}
                if(trail.Count>0&&blip.kind!=0)
                {var delta=blip.position-trail[trail.Count-1].position;if(delta.x*delta.x+delta.z*delta.z>.04f)blip.heading=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;}
                contacts.Add(blip);
                if(trail.Count==0||(blip.position-trail[trail.Count-1].position).sqrMagnitude>.16f)trail.Add(new TrackPoint(blip.position,time));
                while(trail.Count>0&&(time-trail[0].time>1.5f||trail.Count>12))trail.RemoveAt(0);
            }
            foreach(var id in new List<long>(trails.Keys))if(!visible.Contains(id))trails.Remove(id);
            SetVerticesDirty();desktopDirty=true;
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();float size=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height);float half=size*.5f;
            Quad(mesh,new Rect(-half,-half,size,size),new Color32(8,19,29,235));
            for(int i=-2;i<=2;i++){float x=i*size*.25f;Line(mesh,new Vector2(x,-half),new Vector2(x,half),new Color32(45,76,92,100),.8f,half);Line(mesh,new Vector2(-half,x),new Vector2(half,x),new Color32(45,76,92,100),.8f,half);}
            foreach(var building in buildings)
            {
                var a=MayhemConvoyMapRules.Project(building.min,center,size);var b=MayhemConvoyMapRules.Project(building.max,center,size);float left=Mathf.Max(-half,a.x),right=Mathf.Min(half,b.x),bottom=Mathf.Max(-half,a.y),top=Mathf.Min(half,b.y);
                if(left<right&&bottom<top)Quad(mesh,Rect.MinMaxRect(left,bottom,right,top),new Color32(37,56,68,215));
            }
            for(int i=1;i<route.Length;i++)Line(mesh,MayhemConvoyMapRules.Project(route[i-1],center,size),MayhemConvoyMapRules.Project(route[i],center,size),new Color32(255,195,75,150),2.3f,half-2);
            if(route.Length>0){var destination=MayhemConvoyMapRules.Project(route[route.Length-1],center,size);if(Mathf.Abs(destination.x)<half-5&&Mathf.Abs(destination.y)<half-5)Diamond(mesh,destination,5,Truck);}
            Arrow(mesh,Vector2.zero,heading,8,Truck);
            foreach(var contact in contacts)
            {
                var color=contact.kind==0?You:contact.kind==1?Ally:Enemy;
                if(trails.TryGetValue(contact.id,out var trail))for(int i=1;i<trail.Count;i++)
                {var fade=color;fade.a=(byte)(Mathf.Clamp01(1-(now-trail[i].time)/1.5f)*110);Line(mesh,MayhemConvoyMapRules.Project(trail[i-1].position,center,size),MayhemConvoyMapRules.Project(trail[i].position,center,size),fade,1.3f,half-5);}
                var point=MayhemConvoyMapRules.Project(contact.position,center,size);bool outside=Mathf.Abs(point.x)>half-8||Mathf.Abs(point.y)>half-8;
                if(outside){float scale=(half-8)/Mathf.Max(Mathf.Abs(point.x),Mathf.Abs(point.y));point*=scale;Arrow(mesh,point,Mathf.Atan2(point.x,point.y)*Mathf.Rad2Deg,4,color);}
                else Arrow(mesh,point,contact.heading,contact.kind==0?6:4.5f,color);
            }
            var border=new Color32(105,158,181,255);Line(mesh,new Vector2(-half+1,-half+1),new Vector2(half-1,-half+1),border,2,half);Line(mesh,new Vector2(half-1,-half+1),new Vector2(half-1,half-1),border,2,half);Line(mesh,new Vector2(half-1,half-1),new Vector2(-half+1,half-1),border,2,half);Line(mesh,new Vector2(-half+1,half-1),new Vector2(-half+1,-half+1),border,2,half);
        }
        static void Quad(VertexHelper mesh,Rect rect,Color32 color)
        {int index=mesh.currentVertCount;mesh.AddVert(new Vector3(rect.xMin,rect.yMin),color,Vector2.zero);mesh.AddVert(new Vector3(rect.xMax,rect.yMin),color,Vector2.zero);mesh.AddVert(new Vector3(rect.xMax,rect.yMax),color,Vector2.zero);mesh.AddVert(new Vector3(rect.xMin,rect.yMax),color,Vector2.zero);mesh.AddTriangle(index,index+1,index+2);mesh.AddTriangle(index,index+2,index+3);}
        static void Line(VertexHelper mesh,Vector2 a,Vector2 b,Color32 color,float width,float half)
        {
            if(!MayhemConvoyMapRules.Clip(ref a,ref b,half)||(b-a).sqrMagnitude<.001f)return;var side=new Vector2(-(b-a).y,(b-a).x).normalized*width*.5f;int index=mesh.currentVertCount;
            mesh.AddVert(a-side,color,Vector2.zero);mesh.AddVert(b-side,color,Vector2.zero);mesh.AddVert(b+side,color,Vector2.zero);mesh.AddVert(a+side,color,Vector2.zero);mesh.AddTriangle(index,index+1,index+2);mesh.AddTriangle(index,index+2,index+3);
        }
        static void Arrow(VertexHelper mesh,Vector2 point,float yaw,float radius,Color32 color)
        {
            float angle=-yaw*Mathf.Deg2Rad;Vector2 forward=new Vector2(-Mathf.Sin(angle),Mathf.Cos(angle)),side=new Vector2(forward.y,-forward.x);int index=mesh.currentVertCount;
            mesh.AddVert(point+forward*radius,color,Vector2.zero);mesh.AddVert(point-forward*radius*.7f+side*radius*.65f,color,Vector2.zero);mesh.AddVert(point-forward*radius*.7f-side*radius*.65f,color,Vector2.zero);mesh.AddTriangle(index,index+1,index+2);
        }
        static void Diamond(VertexHelper mesh,Vector2 p,float size,Color32 color)
        {int i=mesh.currentVertCount;mesh.AddVert(p+Vector2.up*size,color,Vector2.zero);mesh.AddVert(p+Vector2.right*size,color,Vector2.zero);mesh.AddVert(p+Vector2.down*size,color,Vector2.zero);mesh.AddVert(p+Vector2.left*size,color,Vector2.zero);mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);}
        public Texture2D DesktopTexture()
        {
            if(desktop==null){desktop=new Texture2D(240,240,TextureFormat.RGBA32,false){name="Convoy map desktop preview",filterMode=FilterMode.Bilinear};pixels=new Color32[240*240];}
            if(!desktopDirty)return desktop;desktopDirty=false;
            using(var helper=new VertexHelper())
            {
                OnPopulateMesh(helper);var mesh=new Mesh();helper.FillMesh(mesh);var vertices=mesh.vertices;var colors=mesh.colors32;var triangles=mesh.triangles;for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(8,19,29,235);
                float size=Mathf.Max(1,rectTransform.rect.width);
                for(int t=0;t<triangles.Length;t+=3)
                {
                    var a=(Vector2)vertices[triangles[t]]/size*240+Vector2.one*120;var b=(Vector2)vertices[triangles[t+1]]/size*240+Vector2.one*120;var c=(Vector2)vertices[triangles[t+2]]/size*240+Vector2.one*120;var color=colors[triangles[t]];
                    int left=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x))),0,239),right=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x))),0,239),bottom=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y,Mathf.Min(b.y,c.y))),0,239),top=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.y,Mathf.Max(b.y,c.y))),0,239);
                    float area=Cross(b-a,c-a);if(Mathf.Abs(area)<.001f)continue;
                    for(int y=bottom;y<=top;y++)for(int x=left;x<=right;x++){var point=new Vector2(x+.5f,y+.5f);float u=Cross(b-point,c-point)/area,v=Cross(c-point,a-point)/area,w=1-u-v;if(u>=0&&v>=0&&w>=0)pixels[y*240+x]=color;}
                }
                MayhemSwarm.DestroyOwned(mesh);
            }
            desktop.SetPixels32(pixels);desktop.Apply();return desktop;
        }
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        protected override void OnDestroy(){if(desktop!=null)MayhemSwarm.DestroyOwned(desktop);base.OnDestroy();}
    }
}
