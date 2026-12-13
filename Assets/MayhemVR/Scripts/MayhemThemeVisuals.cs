using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true,sourceNamespace:"WormsVR",sourceAssembly:"Assembly-CSharp",sourceClassName:"WormZombieBody")]
    public sealed class MayhemZombieBody:MonoBehaviour{}
    public sealed partial class MayhemMissionWorld
    {
        bool BuildThemeProp(Transform root,MayhemPropFrame prop)
        {
            var kind=(MayhemPropKind)prop.kind;var white=new Color(.94f,.95f,.89f);
            if(kind==MayhemPropKind.Ball)
            {
                Color[] colours={new Color(1,.17f,.12f),white,new Color(.08f,.65f,1),white,new Color(1,.85f,.08f),new Color(.2f,1,.45f)};
                for(int panel=0;panel<6;panel++)
                {
                    var vertices=new List<Vector3>();var triangles=new List<int>();const int rows=16,columns=8;
                    for(int y=0;y<=rows;y++)for(int x=0;x<=columns;x++)
                    {
                        float latitude=y*Mathf.PI/rows,longitude=(panel+(float)x/columns)*Mathf.PI/3;
                        vertices.Add(new Vector3(Mathf.Sin(latitude)*Mathf.Cos(longitude),Mathf.Cos(latitude),Mathf.Sin(latitude)*Mathf.Sin(longitude)));
                        if(y<rows&&x<columns){int a=y*(columns+1)+x,b=a+columns+1;triangles.Add(a);triangles.Add(a+1);triangles.Add(b);triangles.Add(a+1);triangles.Add(b+1);triangles.Add(b);}
                    }
                    var mesh=new Mesh{name="Inflated beach ball panel"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();meshes.Add(mesh);
                    var go=new GameObject("Beach ball coloured panel "+panel);go.layer=2;go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=Mat("Beach panel "+panel,colours[panel]);
                }
                Shape(root,"Inflation valve",PrimitiveType.Sphere,Vector3.up*.99f,new Vector3(.13f,.04f,.13f),white);
                root.localScale=Vector3.one*MayhemBeachBallPhysics.BallRadius;
                return true;
            }
            if(kind==MayhemPropKind.Goal)
            {
                if(!SceneFootballGoals)
                {
                for(int side=-1;side<=1;side+=2)Shape(root,"Goal post",PrimitiveType.Cube,new Vector3(side*6,3.5f,0),new Vector3(.25f,7,.25f),white);
                Shape(root,"Goal crossbar",PrimitiveType.Cube,new Vector3(0,7,0),new Vector3(12.25f,.25f,.25f),white);
                Color team=MayhemTeamVisuals.ColorFor(prop.team);
                for(int i=0;i<13;i++)Shape(root,"Goal net vertical",PrimitiveType.Cube,new Vector3(-6+i,3.5f,prop.team==0?-3:3),new Vector3(.035f,7,.035f),team);
                for(int i=0;i<8;i++)Shape(root,"Goal net horizontal",PrimitiveType.Cube,new Vector3(0,i,prop.team==0?-3:3),new Vector3(12,.035f,.035f),team);
                }
                if(prop.team==1&&game!=null&&game.SelectedMode==MayhemRoomMode.Cooperative)
                {
                    Shape(root,"Robot keeper paddle",PrimitiveType.Cube,new Vector3(0,2.2f,-1),new Vector3(4,4,.35f),new Color(1,.3f,.1f));
                    Shape(root,"Robot keeper eyes",PrimitiveType.Cube,new Vector3(0,3,-1.2f),new Vector3(2,.3f,.08f),Color.cyan);
                }
                return true;
            }
            if(kind==MayhemPropKind.Zombie)
            {
                root.gameObject.AddComponent<MayhemZombieBody>();Color skin=new Color(.35f,.7f,.28f),clothes=new Color(.28f,.22f,.33f);
                Shape(root,"Zombie torn coat",PrimitiveType.Capsule,new Vector3(0,1.1f,0),new Vector3(.7f,.55f,.5f),clothes);
                Shape(root,"Zombie head",PrimitiveType.Sphere,new Vector3(0,1.95f,.05f),new Vector3(.55f,.65f,.5f),skin);
                for(int side=-1;side<=1;side+=2)
                {
                    Shape(root,"Zombie eye",PrimitiveType.Sphere,new Vector3(side*.14f,2.04f,.27f),Vector3.one*.13f,Color.yellow);
                    Shape(root,side<0?"Left zombie leg":"Right zombie leg",PrimitiveType.Capsule,new Vector3(side*.2f,.45f,0),new Vector3(.23f,.45f,.27f),clothes);
                    Shape(root,"Zombie outstretched arm",PrimitiveType.Capsule,new Vector3(side*.4f,1.5f,.38f),new Vector3(.19f,.42f,.19f),skin).transform.localRotation=Quaternion.Euler(85,0,side*-15);
                }
                var target=root.gameObject.AddComponent<MayhemHitTarget>();target.game=game;target.index=prop.id;target.team=prop.team;
                var collider=root.gameObject.AddComponent<CapsuleCollider>();collider.height=2.3f;collider.radius=.43f;collider.center=Vector3.up*1.15f;
                MayhemRaiders.Kinematic(root.gameObject); // walkers move every tick; don't rebuild static colliders
                return true;
            }
            if(kind==MayhemPropKind.DefenceBuilding)
            {
                if(prop.team<0&&AuthoredDefenceBuilding!=null)
                {
                    var existing=AuthoredDefenceBuilding.GetComponent<MayhemHitTarget>();if(existing==null)existing=AuthoredDefenceBuilding.AddComponent<MayhemHitTarget>();existing.game=game;existing.index=prop.id;existing.team=prop.team;
                    float height=8;foreach(var renderer in AuthoredDefenceBuilding.GetComponentsInChildren<Renderer>())height=Mathf.Max(height,renderer.bounds.max.y-prop.position.y+2);
                    Shape(root,"Building health background",PrimitiveType.Cube,new Vector3(0,height,0),new Vector3(10,.6f,.3f),Color.black);
                    Shape(root,"Building health",PrimitiveType.Cube,new Vector3(0,height,0),new Vector3(10,.45f,.35f),Color.green);return true;
                }
                Shape(root,"Defence bunker walls",PrimitiveType.Cube,new Vector3(0,3,0),new Vector3(11,6,9),new Color(.32f,.42f,.51f));
                Shape(root,"Defence bunker roof",PrimitiveType.Cube,new Vector3(0,6.1f,0),new Vector3(12,.6f,10),new Color(.14f,.22f,.3f));
                Shape(root,"Bunker entrance",PrimitiveType.Cube,new Vector3(0,1.8f,-4.55f),new Vector3(2.5f,3.6f,.15f),new Color(.06f,.10f,.13f));
                Shape(root,"Building health background",PrimitiveType.Cube,new Vector3(0,7,0),new Vector3(10,.6f,.3f),Color.black);
                Shape(root,"Building health",PrimitiveType.Cube,new Vector3(0,7,0),new Vector3(10,.45f,.35f),Color.green);
                var target=root.gameObject.AddComponent<MayhemHitTarget>();target.game=game;target.index=prop.id;target.team=prop.team;
                var collider=root.gameObject.AddComponent<BoxCollider>();collider.center=Vector3.up*3;collider.size=new Vector3(11,6,9);
                return true;
            }
            if(kind==MayhemPropKind.DefenceRing)
            {
                float radius=prop.radius>0?prop.radius:DefenceRadius;Color colour=prop.team>=0?MayhemTeamVisuals.ColorFor(prop.team):Color.cyan;
                for(int i=0;i<64;i++){float angle=i*Mathf.PI*2/64;var piece=Shape(root,"Defence boundary",PrimitiveType.Cube,new Vector3(Mathf.Sin(angle)*radius,.12f,Mathf.Cos(angle)*radius),new Vector3(.15f,.12f,radius*.099f),colour);piece.transform.localRotation=Quaternion.Euler(0,angle*Mathf.Rad2Deg+90,0);}
                return true;
            }
            return false;
        }
        void AnimateThemeProp(Transform root,MayhemPropFrame prop,VisualParts parts)
        {
            if(prop.kind==(int)MayhemPropKind.Goal&&prop.team==1)
            {
                var keeper=parts.keeper;if(keeper!=null)
                {
                    Transform ball=null;foreach(var visual in visuals.Values)if(visual.name.StartsWith("Ball ",System.StringComparison.Ordinal)){ball=visual;break;}
                    if(ball!=null){var local=root.InverseTransformPoint(ball.position);keeper.localPosition=new Vector3(Mathf.Clamp(local.x,-5,5),Mathf.Clamp(local.y,2,5),-1);var eyes=parts.keeperEyes;if(eyes!=null)eyes.localPosition=keeper.localPosition+new Vector3(0,.8f,-.2f);}
                }
            }
            if(prop.kind==(int)MayhemPropKind.Zombie)
            {
                var left=parts.leftLeg;var right=parts.rightLeg;float stride=Mathf.Sin(Time.time*7+prop.id)*25;
                if(left!=null)left.localRotation=Quaternion.Euler(stride,0,0);if(right!=null)right.localRotation=Quaternion.Euler(-stride,0,0);
            }
            if(prop.kind==(int)MayhemPropKind.DefenceBuilding)
            {var bar=parts.healthBar;if(bar!=null)bar.localScale=new Vector3(10*Mathf.Clamp01(prop.health/100f),.45f,.35f);}
        }
    }
}
