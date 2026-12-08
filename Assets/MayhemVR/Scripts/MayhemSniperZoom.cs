using UnityEngine;

namespace MayhemVR
{
    public sealed class MayhemSniperZoom
    {
        int index; bool held;
        public int Magnification => 2 << index;
        public bool ReadButton(bool pressed,bool allowed)
        {
            bool cycle=pressed&&!held&&allowed;held=pressed;
            if(cycle)index=(index+1)%3;
            return cycle;
        }
        public float FieldOfView(float baseFov) => 2*Mathf.Atan(Mathf.Tan(Mathf.Clamp(baseFov,20,160)*Mathf.Deg2Rad*.5f)/Magnification)*Mathf.Rad2Deg;
    }
}
