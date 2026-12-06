using System;
using System.Collections.Generic;
namespace WormsVR
{
    public static class WormCourseRotation
    {
        public static int Next(IReadOnlyList<int> compatible,int current,bool advance)
        {
            if(compatible.Count==0)return 0;
            int best=int.MaxValue,first=int.MaxValue;
            foreach(int course in compatible){first=Math.Min(first,course);if(course>(advance?current:current-1))best=Math.Min(best,course);}
            return best==int.MaxValue?first:best;
        }
    }
}
