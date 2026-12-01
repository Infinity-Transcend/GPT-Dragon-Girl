using System;
using System.Collections.Generic;

namespace Lunaria
{
    internal sealed class CanalBoard
    {
        internal const int North=1, East=2, South=4, West=8;
        static readonly int[] dir={North,East,South,West}, opposite={South,West,North,East};
        static readonly int[] dx={0,1,0,-1}, dy={-1,0,1,0};
        internal readonly int Size;
        internal readonly int[] Ports;
        internal readonly bool[] Wet;
        readonly int[] solution;
        readonly List<int> route=new List<int>();
        internal int Turns, Hints;
        internal bool Complete {get;private set;}
        internal int Score {get { return Math.Max(12,Size*Size*8 + route.Count*2 - Turns - Hints*5); } }
        internal CanalBoard(int size,Random rng)
        {
            Size=size; Ports=new int[size*size]; Wet=new bool[Ports.Length]; solution=new int[Ports.Length];
            // A randomized simple path always reaches the flower. Extra branches
            // can produce an equally valid shortcut, accepted by the flood test.
            BuildRoute(0,new bool[Ports.Length],rng);
            for(int i=0;i<route.Count;i++) {
                int cell=route[i];
                int from=i==0 ? West : Direction(cell,route[i-1]);
                int to=i==route.Count-1 ? East : Direction(cell,route[i+1]);
                solution[cell]=from|to;
            }
            for(int i=0;i<Ports.Length;i++){
                int ports=solution[i]==0 ? (rng.Next(2)==0 ? East|West : North|East) : solution[i];
                int turns=rng.Next(4);
                for(int j=0;j<turns;j++) ports=Clockwise(ports);
                Ports[i]=ports;
            }
            while((Ports[0]&West)!=0) Ports[0]=Clockwise(Ports[0]);
            Fill();
        }
        bool BuildRoute(int cell,bool[] visited,Random rng)
        {
            visited[cell]=true;route.Add(cell);
            if(cell==Ports.Length-1)return true;
            int[] order={0,1,2,3};
            for(int j=3;j>0;j--){int k=rng.Next(j+1);int t=order[j];order[j]=order[k];order[k]=t;}
            foreach(int d in order){
                int next=Neighbor(cell,d);
                if(next>=0 && !visited[next] && BuildRoute(next,visited,rng))return true;
            }
            route.RemoveAt(route.Count-1);return false;
        }
        int Direction(int cell,int next)
        {
            for(int d=0;d<4;d++)if(Neighbor(cell,d)==next)return dir[d];
            throw new InvalidOperationException("水路中存在不相邻的石板。");
        }
        int Neighbor(int i,int d)
        {
            int x=i%Size+dx[d], y=i/Size+dy[d];
            return x<0||x>=Size||y<0||y>=Size ? -1 : y*Size+x;
        }
        static int Clockwise(int mask) { return ((mask<<1)&15)|(mask>>3); }
        internal void Rotate(int cell) {
            if(Complete||cell<0||cell>=Ports.Length)return;
            Ports[cell]=Clockwise(Ports[cell]);Turns++;Fill();
        }
        internal int Hint()
        {
            if(Complete)return -1;
            foreach(int i in route) if(Ports[i]!=solution[i]){
                Hints++;Turns++;
                Ports[i]=solution[i];Fill();return i;
            }
            return -1;
        }
        void Fill()
        {
            Array.Clear(Wet,0,Wet.Length);
            if((Ports[0]&West)==0) {Complete=false;return;}
            var queue=new Queue<int>();queue.Enqueue(0);Wet[0]=true;
            while(queue.Count>0){
                int i=queue.Dequeue();
                for(int d=0;d<4;d++) {
                    if((Ports[i]&dir[d])==0) continue;
                    int next=Neighbor(i,d);
                    if(next>=0&&!Wet[next]&&(Ports[next]&opposite[d])!=0){Wet[next]=true;queue.Enqueue(next);}
                }
            }
            Complete=Wet[Wet.Length-1]&&(Ports[Ports.Length-1]&East)!=0;
        }
    }
}
