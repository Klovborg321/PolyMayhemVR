using System;
using System.Collections.Generic;
namespace MayhemVR
{
    public static class MayhemCourseRotation
    {
        public static int Next(IReadOnlyList<int> compatible,int current,bool advance)
        {
            if(compatible.Count==0)return 0;
            if(advance)for(int i=0;i<compatible.Count;i++)if(compatible[i]==current)return compatible[(i+1)%compatible.Count];
            return compatible[0];
        }
    }
}
