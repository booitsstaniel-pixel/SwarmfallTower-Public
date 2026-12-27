using System;
using System.Collections.Generic;

namespace Swarmfall
{
    sealed class LayoutRoom { public float X,Z,R; public bool Dry; }
    sealed class LayoutPath { public float Ax,Az,Bx,Bz,Width; }
    sealed class LayoutMark { public int Kind;public float X,Z,W,H; }

    sealed partial class Terrain
    {
        public readonly uint Seed;
        public readonly int LayoutVersion;
        public readonly List<LayoutRoom> Rooms=new List<LayoutRoom>();
        public readonly List<LayoutPath> Paths=new List<LayoutPath>();
        public readonly List<LayoutMark> Marks=new List<LayoutMark>();
        public string LayoutMood="";
        float layoutAngle,wetDepth=0.65f;

        void PlanLayout(uint seed)
        {
            var rng=new SeededRandom(seed^0x7a31e9u);layoutAngle=rng.Next()*M.Tau;
            if(LayoutVersion==0)return;
            int flavor=(int)(rng.Next()*3);
            if (Compact)
            {
                PlanArena();
                return;
            }
            if(IsValley)
            {
                PlanWaterCity(rng,flavor);return;
            }
            int count=IsMesa?4+(int)(rng.Next()*4):IsCrystal?6+(int)(rng.Next()*4):5+(int)(rng.Next()*3);
            Rooms.Add(new LayoutRoom { R=IsMesa?30+rng.Next()*6:IsCrystal?17:22 });
            LayoutMood=IsMesa?new[]{"Wide mesa chain","Narrow crossings","Looped causeways"}[flavor]:IsCrystal?new[]{"Branching galleries","Frozen chambers","Looping mine passages"}[flavor]:new[]{"Broad jungle clearings","Dense ruin groves","Reclaimed temple glades"}[flavor];
            for(int i=0;i<count;i++)
            {
                float a=layoutAngle+i*M.Tau/count+(rng.Next()-0.5f)*(IsMesa?0.15f:0.35f);
                float d=IsMesa?63+rng.Next()*11:38+rng.Next()*34;
                float radius=IsMesa?20+rng.Next()*6:IsCrystal?12+rng.Next()*7:17+rng.Next()*(flavor==0?10:5);
                Rooms.Add(new LayoutRoom { X=M.Cos(a)*d,Z=M.Sin(a)*d,R=radius });
            }
            for(int i=1;i<Rooms.Count;i++)
            {
                int parent=0;float best=float.MaxValue;
                if(!IsMesa || flavor!=0)for(int j=0;j<i;j++)
                {
                    float distance=M.Hypot(Rooms[i].X-Rooms[j].X,Rooms[i].Z-Rooms[j].Z);
                    if(distance<best){best=distance;parent=j;}
                }
                if(IsMesa && flavor==1 && i>1)parent=i-1;
                if(IsMesa && flavor==2 && i>1)parent=i%3==0?0:i-1;
                if(IsCrystal && (i==1 || i==1+count/3 || i==1+count*2/3))parent=0;
                Link(Rooms[parent],Rooms[i],IsMesa?9.5f+rng.Next()*2:IsCrystal?7+rng.Next()*2:9+rng.Next()*4);
            }
            int loops=IsCrystal?3:flavor==2?3:1;
            for(int i=0;i<loops;i++)
            {
                int a=1+Math.Min(count-1,(int)(rng.Next()*count)),b=a%count+1;
                Link(Rooms[a],Rooms[b],IsMesa?9.5f+rng.Next()*2:IsCrystal?7.5f:10);
            }
            if(IsCrystal)for(int a=1;a<=count && Paths.Count<Rooms.Count+1;a++)Link(Rooms[a],Rooms[1+(a+1)%count],7.5f);
            if(IsMesa)
            {
                foreach(LayoutRoom room in Rooms)
                {
                    if(room.X==0 && room.Z==0)continue;
                    for(int tries=0;tries<70;tries++)
                    {
                        float a=rng.Next()*M.Tau,d=room.R*(0.45f+rng.Next()*0.22f),x=room.X+M.Cos(a)*d,z=room.Z+M.Sin(a)*d,r=2.7f+rng.Next()*0.8f;
                        if(room.R-d<r+2.8f || Paths.Exists(p=>PathClearance(p,x,z)>-r-0.5f))continue;
                        plannedPits.Add(new GroundPatch { X=x,Z=z,Radius=r });break;
                    }
                }
                if(plannedPits.Count==0)foreach(LayoutRoom room in Rooms)
                {
                    if(room.X==0 && room.Z==0)continue;
                    float a=(float)Math.Atan2(room.Z,room.X),d=room.R-6,x=room.X+M.Cos(a)*d,z=room.Z+M.Sin(a)*d;
                    if(!Paths.Exists(p=>PathClearance(p,x,z)>-3.2f)){plannedPits.Add(new GroundPatch { X=x,Z=z,Radius=2.7f });break;}
                }
                LayoutRoom far=Rooms[Rooms.Count-1];Mark(4,far.X,far.Z-5,13,11);
            }
            else if(IsCrystal)
            {
                foreach(LayoutPath p in Paths)
                {
                    float x=M.Lerp(p.Ax,p.Bx,0.65f),z=M.Lerp(p.Az,p.Bz,0.65f);
                    if(M.Hypot(x,z)>18){Mark(3,x,z,10,9);Mark(4,x+3,z+2,4,4);}
                }
            }
        }
        readonly List<GroundPatch> plannedPits=new List<GroundPatch>();
        void Link(LayoutRoom a,LayoutRoom b,float width){if(Paths.Exists(p=>(p.Ax==a.X && p.Az==a.Z && p.Bx==b.X && p.Bz==b.Z)||(p.Ax==b.X && p.Az==b.Z && p.Bx==a.X && p.Bz==a.Z)))return;Paths.Add(new LayoutPath { Ax=a.X,Az=a.Z,Bx=b.X,Bz=b.Z,Width=width });}
        void Mark(int kind,float x,float z,float w,float h){Marks.Add(new LayoutMark { Kind=kind,X=x,Z=z,W=w,H=h });}
        void FromTown(float x,float z,out float wx,out float wz){wx=x*M.Cos(layoutAngle)-z*M.Sin(layoutAngle);wz=x*M.Sin(layoutAngle)+z*M.Cos(layoutAngle);}

        static float PathClearance(LayoutPath p,float x,float z)
        {
            float dx=p.Bx-p.Ax,dz=p.Bz-p.Az,len=dx*dx+dz*dz;
            float u=M.Clamp(((x-p.Ax)*dx+(z-p.Az)*dz)/M.Max(0.001f,len),0,1);
            return p.Width-M.Hypot(x-M.Lerp(p.Ax,p.Bx,u),z-M.Lerp(p.Az,p.Bz,u));
        }
        public float LayoutClearance(float x,float z)
        {
            float best=-10000;
            foreach(LayoutRoom room in Rooms)best=M.Max(best,room.R-M.Hypot(x-room.X,z-room.Z));
            foreach(LayoutPath path in Paths)best=M.Max(best,PathClearance(path,x,z));
            return best;
        }
        public float RoadClearance(float x,float z)
        {
            float best=-10000;foreach(LayoutPath p in Paths)best=M.Max(best,PathClearance(p,x,z));return best;
        }
        public bool ValidPlacement(float x,float z,float margin)
        {
            if(Compact && M.Hypot(x,z) > RushRadius-margin)return false;
            if(IsMesa && MesaClearance(x,z)<=margin)return false;
            if(IsValley && DeepWaterNear(x,z,margin))return false;
            if(IsCrystal && LayoutVersion>0 && LayoutClearance(x,z)<margin)return false;
            if(!IsMesa && M.Hypot(x,z)>BoundaryStart-4)return false;
            foreach(Collider c in Colliders)if(M.Hypot(c.X-x,c.Z-z)<c.R+margin)return false;
            return true;
        }
    }
}
