using System;
using System.Collections.Generic;
using UnityEngine;

namespace MayhemVR
{
    // Shared meshes/materials: pickups never create scope cameras or render textures.
    public sealed class MayhemWeaponPickupModels : IDisposable
    {
        readonly List<Material> materials=new List<Material>();readonly List<Mesh> displayMeshes=new List<Mesh>();
        readonly Mesh tube=MayhemPlayer.CreateBarrelMesh();
        readonly Material metal,rubber,trim;
        readonly Material[] colours=new Material[MayhemRules.WeaponCount];
        public MayhemWeaponPickupModels()
        {
            metal=Material("Brushed pickup metal",new Color(.38f,.46f,.55f),false);
            rubber=Material("Pickup rubber",new Color(.035f,.055f,.08f),false);
            trim=Material("Pickup silver edges",new Color(.72f,.81f,.89f),false);
            Color[] palette={Color.cyan,new Color(1,.55f,.08f),new Color(.7f,.25f,1),new Color(.25f,1,.6f),Color.magenta,new Color(1,.2f,.08f),new Color(.5f,.85f,.2f),new Color(1,.8f,.1f)};
            for(int i=0;i<MayhemRules.WeaponCount;i++)colours[i]=Material("Pickup energy "+i,palette[i],true);
        }
        Material Material(string name,Color colour,bool glow)
        {
            var shader=Shader.Find(glow?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit")??Shader.Find("Standard");
            var mat=new Material(shader){name=name,color=colour,enableInstancing=true};
            if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",colour);
            if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",glow?0:.65f);
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.55f);
            materials.Add(mat);return mat;
        }
        GameObject Part(Transform parent,string name,Vector3 position,Vector3 scale,Material material,bool barrel=false,bool box=false)
        {
            var go=barrel?new GameObject(name):GameObject.CreatePrimitive(box?PrimitiveType.Cube:PrimitiveType.Sphere);
            go.name=name;go.layer=2;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;
            if(barrel){go.AddComponent<MeshFilter>().sharedMesh=tube;go.AddComponent<MeshRenderer>();}
            else{var c=go.GetComponent<Collider>();c.enabled=false;MayhemSwarm.DestroyOwned(c);}
            var renderer=go.GetComponent<Renderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
            return go;
        }
        public Transform Build(Transform parent,WeaponKind weapon)
        {
            var model=new GameObject("Detailed "+weapon+" pickup").transform;model.SetParent(parent,false);
            model.localPosition=new Vector3(0,.04f,-.2f);model.localRotation=Quaternion.Euler(0,45,65);
            // A side-on display reveals the grip, stock and barrel instead of a muzzle dot.
            var accent=colours[(int)weapon];
            if(MayhemRules.Throwable(weapon)){bool mine=weapon==WeaponKind.Mine;model.localRotation=Quaternion.Euler(0,25,0);Part(model,mine?"Mine disc":"Grenade body",Vector3.zero,mine?new Vector3(.5f,.12f,.5f):new Vector3(.23f,.32f,.23f),metal);Part(model,"Safety band",new Vector3(0,mine?.08f:.13f,0),mine?new Vector3(.42f,.04f,.42f):new Vector3(.25f,.035f,.25f),accent);Part(model,"Arming cap",new Vector3(0,mine?.13f:.21f,0),Vector3.one*.075f,rubber);if(!mine)Part(model,"Safety spoon",new Vector3(.12f,.08f,0),new Vector3(.035f,.3f,.045f),trim);return model;}
            Part(model,"Angled pistol grip",new Vector3(0,-.17f,-.05f),new Vector3(.11f,.29f,.14f),rubber).transform.localRotation=Quaternion.Euler(-20,0,0);
            Part(model,"Grip end cap",new Vector3(0,-.30f,-.10f),new Vector3(.13f,.04f,.16f),trim);
            Part(model,"Trigger guard",new Vector3(0,-.1f,.08f),new Vector3(.08f,.13f,.19f),metal,true);
            Part(model,"Receiver",new Vector3(0,.02f,.08f),new Vector3(.20f,.20f,.40f),metal);
            if(weapon!=WeaponKind.Pulse)
            {
                Part(model,"Shoulder stock",new Vector3(0,-.01f,-.28f),new Vector3(.15f,.23f,.30f),rubber);
                Part(model,"Stock butt plate",new Vector3(0,-.01f,-.43f),new Vector3(.19f,.27f,.055f),trim);
            }
            for(int side=-1;side<=1;side+=2)
            {
                Part(model,"Luminous receiver stripe",new Vector3(side*.1f,.045f,.06f),new Vector3(.025f,.055f,.27f),accent);
                for(int i=0;i<3;i++)Part(model,"Receiver vent",new Vector3(side*.105f,.04f,.12f+i*.05f),new Vector3(.018f,.08f,.017f),rubber,true);
            }
            if(weapon==WeaponKind.Scatter)
            {
                for(int side=-1;side<=1;side+=2){Part(model,"Twin shotgun barrel",new Vector3(side*.065f,.035f,.40f),new Vector3(.12f,.12f,.55f),rubber,true);Part(model,"Shotgun muzzle ring",new Vector3(side*.065f,.035f,.67f),new Vector3(.14f,.14f,.035f),accent,true);}
                Part(model,"Pump foregrip",new Vector3(0,-.07f,.38f),new Vector3(.24f,.13f,.23f),rubber);
                for(int i=0;i<4;i++)Part(model,"Spare shell",new Vector3(.13f,-.015f,-.13f+i*.07f),new Vector3(.06f,.06f,.055f),accent,true);
            }
            else if(weapon==WeaponKind.Rail)
            {
                Part(model,"Laser core barrel",new Vector3(0,.035f,.46f),new Vector3(.09f,.09f,.65f),rubber,true);
                for(int i=0;i<5;i++)Part(model,"Energy focusing coil",new Vector3(0,.035f,.25f+i*.115f),new Vector3(.19f,.19f,.04f),accent,true);
                Part(model,"Power pack",new Vector3(0,-.13f,.2f),new Vector3(.18f,.24f,.22f),metal);
            }
            else if(weapon==WeaponKind.Sniper)
            {
                Part(model,"Long precision barrel",new Vector3(0,.035f,.57f),new Vector3(.075f,.075f,.68f),rubber,true);
                Part(model,"Vented muzzle brake",new Vector3(0,.035f,.92f),new Vector3(.13f,.13f,.12f),trim,true);
                Part(model,"Square scope housing",new Vector3(0,.27f,.03f),new Vector3(.27f,.27f,.08f),rubber,false,true);
                Part(model,"Scope monitor glass",new Vector3(0,.27f,-.013f),new Vector3(.22f,.22f,.007f),accent,false,true);
                Part(model,"Scope mount",new Vector3(0,.14f,.03f),new Vector3(.08f,.13f,.1f),trim);
            }
            else if(weapon==WeaponKind.Paint)
            {
                Part(model,"Large paint pressure tank",new Vector3(0,-.02f,.15f),new Vector3(.40f,.48f,.43f),accent);
                Part(model,"Tank steel band",new Vector3(0,-.02f,.15f),new Vector3(.43f,.50f,.055f),metal,true);
                Part(model,"Spray nozzle",new Vector3(0,.07f,.48f),new Vector3(.20f,.20f,.34f),rubber,true);
                Part(model,"Nozzle rim",new Vector3(0,.07f,.65f),new Vector3(.23f,.23f,.035f),trim,true);
                Part(model,"Feed hose",new Vector3(.20f,-.11f,.27f),new Vector3(.085f,.28f,.29f),rubber);
            }
            else if(weapon==WeaponKind.Rocket)
            {
                Part(model,"Shoulder launch tube",new Vector3(0,.08f,.17f),new Vector3(.34f,.34f,1.05f),metal,true);
                Part(model,"Front safety rim",new Vector3(0,.08f,.70f),new Vector3(.40f,.40f,.06f),accent,true);
                Part(model,"Rear exhaust rim",new Vector3(0,.08f,-.36f),new Vector3(.38f,.38f,.06f),rubber,true);
                Part(model,"Launcher sight",new Vector3(.22f,.22f,.15f),new Vector3(.06f,.18f,.23f),accent);
            }
            else
            {
                Part(model,"Pistol barrel",new Vector3(0,.025f,.36f),new Vector3(.11f,.11f,.25f),rubber,true);
                Part(model,"Energy muzzle ring",new Vector3(0,.025f,.49f),new Vector3(.14f,.14f,.035f),accent,true);
            }
            // Two supports place every model on an obvious display cradle.
            for(int side=-1;side<=1;side+=2)Part(parent,"Pickup cradle",new Vector3(side*.23f,-.34f,0),new Vector3(.08f,.27f,.44f),metal);
            Part(parent,"Cradle light strip",new Vector3(0,-.47f,-.31f),new Vector3(.50f,.025f,.025f),accent,false,true);
            return model;
        }
        public void BakeDisplay(Transform root){var filters=root.GetComponentsInChildren<MeshFilter>();var grouped=new Dictionary<Material,List<CombineInstance>>();foreach(var filter in filters){var renderer=filter.GetComponent<MeshRenderer>();if(renderer==null)continue;var material=renderer.sharedMaterial;if(!grouped.TryGetValue(material,out var pieces)){pieces=new List<CombineInstance>();grouped[material]=pieces;}pieces.Add(new CombineInstance{mesh=filter.sharedMesh,transform=root.worldToLocalMatrix*filter.transform.localToWorldMatrix});}foreach(var group in grouped){var mesh=new Mesh{name="Combined vendor weapon",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.CombineMeshes(group.Value.ToArray(),true,true);displayMeshes.Add(mesh);var go=new GameObject("Batched vendor display");go.layer=2;go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=group.Key;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}foreach(var filter in filters)MayhemSwarm.DestroyOwned(filter.gameObject);}
        public void Dispose(){foreach(var mesh in displayMeshes)MayhemSwarm.DestroyOwned(mesh);foreach(var material in materials)MayhemSwarm.DestroyOwned(material);MayhemSwarm.DestroyOwned(tube);}
    }
}
