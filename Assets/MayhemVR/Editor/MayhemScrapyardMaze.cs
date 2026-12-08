using System;
using System.Collections.Generic;
using UnityEngine;
namespace MayhemVR.Editor
{
    public static partial class MayhemScrapyardBuilder
    {
        const int MazeColumns=20,MazeRows=14;const float Cell=8;
        static Vector3 CellCenter(int x,int z)=>new Vector3(-76+x*Cell,0,-52+z*Cell);
        static bool Reserved(Vector3 p)=>Mathf.Abs(p.x)>66&&Mathf.Abs(p.z)>34||p.z>18&&p.x<-43||p.z>29&&Mathf.Abs(p.x)<22;
        static long Edge(int a,int b)=>((long)Mathf.Min(a,b)<<32)|(uint)Mathf.Max(a,b);
        static void BuildCarMaze(Transform cars,MayhemStage stage)
        {
            var passages=new HashSet<long>();var visited=new bool[MazeColumns,MazeRows];var directions=new[]{Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};
            for(int startZ=0;startZ<MazeRows;startZ++)for(int startX=0;startX<MazeColumns;startX++)
            {
                if(visited[startX,startZ]||Reserved(CellCenter(startX,startZ)))continue;var pending=new Stack<Vector2Int>();pending.Push(new Vector2Int(startX,startZ));visited[startX,startZ]=true;
                while(pending.Count>0)
                {
                    var cell=pending.Peek();var choices=new List<Vector2Int>();
                    foreach(var direction in directions){var next=cell+direction;if(next.x>=0&&next.x<MazeColumns&&next.y>=0&&next.y<MazeRows&&!visited[next.x,next.y]&&!Reserved(CellCenter(next.x,next.y)))choices.Add(next);}
                    if(choices.Count==0){pending.Pop();continue;}var choice=choices[random.Next(choices.Count)];passages.Add(Edge(cell.y*MazeColumns+cell.x,choice.y*MazeColumns+choice.x));visited[choice.x,choice.y]=true;pending.Push(choice);
                }
            }
            int wallNumber=0;
            for(int z=0;z<MazeRows;z++)for(int x=0;x<MazeColumns;x++)
            {
                var p=CellCenter(x,z);if(Reserved(p))continue;
                if(x<MazeColumns-1&&!Reserved(CellCenter(x+1,z))&&!passages.Contains(Edge(z*MazeColumns+x,z*MazeColumns+x+1))&&random.NextDouble()>.07)CarWall(cars,stage,p+new Vector3(4,0,-4),Vector3.forward,++wallNumber);
                if(z<MazeRows-1&&!Reserved(CellCenter(x,z+1))&&!passages.Contains(Edge(z*MazeColumns+x,(z+1)*MazeColumns+x))&&random.NextDouble()>.07)CarWall(cars,stage,p+new Vector3(-4,0,4),Vector3.right,++wallNumber);
                if((x==0||x==MazeColumns-1)&&Mathf.Abs(p.z)>5)CarWall(cars,stage,p+new Vector3(x==0?-4:4,0,-4),Vector3.forward,++wallNumber);
                if((z==0||z==MazeRows-1)&&Mathf.Abs(Mathf.Abs(p.x)-40)>7)CarWall(cars,stage,p+new Vector3(-4,0,z==0?-4:4),Vector3.right,++wallNumber);
            }
        }
        static void CarWall(Transform parent,MayhemStage stage,Vector3 start,Vector3 direction,int wall)
        {
            var row=Group(parent,"Maze wall "+wall);float yaw=direction==Vector3.right?90:0;
            for(int column=0;column<2;column++)
            {
                var p=start+direction*(2+column*4);var stack=Group(row,"High car stack");float top=0;int count=4+(wall+column)%3;
                for(int layer=0;layer<count;layer++)
                {
                    int colour=1+(wall+column+layer)%3;string model=wall%9==0?"Vehicle_SUV_color0":wall%9==1?"Vehicle_Pick up Truck_color0":"Vehicle_Car_color0";
                    var car=Asset(stack,City+"Vehicles/Vehicle with Separated Wheels/"+model+colour+"_separate.prefab",p+Vector3.up*top,2.3f,yaw+R(-1,1),"Stacked salvage car "+layer,1+(wall+layer)%3,true,new Vector3(R(-1,1),0,R(-1,1)));
                    foreach(var wheel in car.GetComponentsInChildren<Transform>())if(wheel.name.StartsWith("Wheel_",StringComparison.Ordinal)&&(layer>0||wall%5!=0))wheel.gameObject.SetActive(false);
                    car.localScale=new Vector3(1,.72f,1);var bounds=BoundsOf(car.gameObject);car.position+=Vector3.up*(top-bounds.min.y);top=BoundsOf(car.gameObject).max.y-.10f;
                }
            }
            if(wall%2==0)
            {
                var marker=Group(stage.transform,"Hidden gun in maze",start+direction*4+Vector3.Cross(Vector3.up,direction)*2.1f+Vector3.up*.85f);hiding.Add(marker);
            }
        }
    }
}
