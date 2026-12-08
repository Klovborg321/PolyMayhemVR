using UnityEngine;
using UnityEngine.XR;
namespace MayhemVR
{
    /// <summary>
    /// Mittens instead of guns: while driving and while walking round the lobby (not at the practice range) both hands
    /// are a pair of red wool mittens that close into a fist when you press GRIP and half close with the trigger.
    /// </summary>
    public sealed partial class MayhemPlayer
    {
        bool drivingMittens,mittensShown;
        Transform leftMitten,rightMitten,leftFingers,rightFingers,leftThumb,rightThumb;
        float leftCurl,rightCurl;
        Material mittenWool,mittenCuff;
        /// <summary>Called every frame by the game; lobby says whether the lobby wants bare hands right now.</summary>
        public void TickMittens(bool lobby)
        {
            if(left==null||right==null)return;
            bool want=drivingMittens||lobby;
            if(want)
            {
                if(leftMitten==null)leftMitten=BuildMitten(left,-1,out leftFingers,out leftThumb);
                if(rightMitten==null)rightMitten=BuildMitten(right,1,out rightFingers,out rightThumb);
                ShowMitten(left,leftMitten,true);ShowMitten(right,rightMitten,true);
                Curl(true,leftFingers,leftThumb,-1,ref leftCurl);Curl(false,rightFingers,rightThumb,1,ref rightCurl);
            }
            else if(mittensShown){ShowMitten(left,leftMitten,false);ShowMitten(right,rightMitten,false);}
            mittensShown=want;
        }
        void ShowMitten(Hand hand,Transform mitten,bool on)
        {
            if(mitten!=null&&mitten.gameObject.activeSelf!=on)mitten.gameObject.SetActive(on);
            foreach(Transform child in hand.Root)
            {
                if(child==mitten||child.GetComponent<LineRenderer>()!=null)continue;
                bool show=child==hand.Model?!on&&(hand!=right||!SelectorMode):!on&&!paddleMode;
                if(child.gameObject.activeSelf!=show)child.gameObject.SetActive(show);
            }
        }
        Transform BuildMitten(Hand hand,int side,out Transform fingers,out Transform thumb)
        {
            mittenWool??=MakeMaterial("Mitten wool",new Color(.78f,.13f,.1f),false);mittenCuff??=MakeMaterial("Mitten cuff",new Color(.93f,.92f,.88f),false);
            // Controller grip frame: z forward, y up; the palm faces the other hand (-x on the right hand).
            var root=new GameObject("Mitten").transform;root.SetParent(hand.Root,false);
            Round(root,"Cuff",new Vector3(side*.008f,-.02f,-.1f),new Vector3(.075f,.1f,.075f),mittenCuff);
            Round(root,"Palm",new Vector3(side*.008f,-.02f,-.01f),new Vector3(.055f,.095f,.12f),mittenWool);
            fingers=new GameObject("Fingers").transform;fingers.SetParent(root,false);fingers.localPosition=new Vector3(side*.008f,-.022f,.04f);
            Round(fingers,"Mitten top",new Vector3(0,0,.045f),new Vector3(.05f,.088f,.1f),mittenWool);
            thumb=new GameObject("Thumb").transform;thumb.SetParent(root,false);thumb.localPosition=new Vector3(-side*.006f,.025f,0);
            Round(thumb,"Thumb",new Vector3(0,0,.035f),new Vector3(.034f,.034f,.075f),mittenWool);
            foreach(var c in root.GetComponentsInChildren<Collider>())Destroy(c);
            root.gameObject.SetActive(false);return root;
        }
        void Curl(bool isLeft,Transform fingers,Transform thumb,int side,ref float curl)
        {
            var node=isLeft?XRNode.LeftHand:XRNode.RightHand;var d=InputDevices.GetDeviceAtXRNode(node);
            float grip=0,trigger=0;if(d.isValid){d.TryGetFeatureValue(CommonUsages.grip,out grip);d.TryGetFeatureValue(CommonUsages.trigger,out trigger);}
            float target=Mathf.Max(grip*100,trigger*45)+8;curl=Mathf.MoveTowards(curl,target,600*Time.deltaTime);
            if(fingers!=null)fingers.localRotation=Quaternion.Euler(0,-side*curl,0);
            if(thumb!=null)thumb.localRotation=Quaternion.Euler(-12,-side*(18+curl*.35f),0);
        }
    }
}
