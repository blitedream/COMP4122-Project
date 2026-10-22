using System.Collections.Generic;
using UnityEngine;
namespace KitchenRumble
{
 // Static walk grid is built before chefs spawn, so people never become permanent obstacles.
 public sealed class KitchenNavigation
 {
  const int Width=38,Height=24;const float Step=.5f,MinX=-9.25f,MinZ=-6.25f;
  readonly bool[] clear=new bool[Width*Height];
  public KitchenNavigation()
  {
   Physics.SyncTransforms();
   for(int i=0;i<clear.Length;i++){Vector3 p=Point(i);clear[i]=!Physics.CheckCapsule(p+Vector3.up*.45f,p+Vector3.up*1.4f,.41f,~0,QueryTriggerInteraction.Ignore);}
  }
  Vector3 Point(int i)=>new Vector3(MinX+(i%Width)*Step,0,MinZ+(i/Width)*Step);
  int Nearest(Vector3 p)
  {
   int result=-1;float best=float.MaxValue;
   for(int i=0;i<clear.Length;i++)if(clear[i]){float d=(Point(i)-new Vector3(p.x,0,p.z)).sqrMagnitude;if(d<best){best=d;result=i;}}
   return result;
  }
  public List<Vector3> FindPath(Vector3 from,Vector3 to)
  {
   int start=Nearest(from),goal=Nearest(to);var path=new List<Vector3>();if(start<0||goal<0)return path;
   var open=new List<int>{start};var closed=new bool[clear.Length];var cost=new float[clear.Length];var parent=new int[clear.Length];
   for(int i=0;i<cost.Length;i++){cost[i]=float.MaxValue;parent[i]=-1;}cost[start]=0;
   while(open.Count>0)
   {
    int bestIndex=0;float best=float.MaxValue;
    for(int j=0;j<open.Count;j++){int node=open[j];float f=cost[node]+Mathf.Abs(node%Width-goal%Width)+Mathf.Abs(node/Width-goal/Width);if(f<best){best=f;bestIndex=j;}}
    int current=open[bestIndex];open.RemoveAt(bestIndex);if(current==goal)
    {for(int n=goal;n!=-1;n=parent[n])path.Add(Point(n));path.Reverse();return path;}
    closed[current]=true;int x=current%Width,y=current/Width;
    for(int d=0;d<4;d++)
    {
     int nx=x+(d==0?1:d==1?-1:0),ny=y+(d==2?1:d==3?-1:0);
     if(nx<0||nx>=Width||ny<0||ny>=Height)continue;int next=ny*Width+nx;
     if(!clear[next]||closed[next]||cost[current]+1>=cost[next])continue;
     cost[next]=cost[current]+1;parent[next]=current;if(!open.Contains(next))open.Add(next);
    }
   }
   return path;
  }
  public static bool ClearSegment(Vector3 from,Vector3 to)
  {
   Vector3 direction=to-from;direction.y=0;
   foreach(var hit in Physics.SphereCastAll(from+Vector3.up*.85f,.41f,direction.normalized,direction.magnitude,~0,QueryTriggerInteraction.Ignore))
    if(!(hit.collider is CharacterController))return false;
   return true;
  }
 }
}
