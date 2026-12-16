using System;
using System.Collections.Generic;

namespace Swarmfall
{
    sealed class Watercourse { public LayoutPath Path;public float Depth,Current; }
    sealed class Aqueduct { public float X,Z,Angle,Height; }
    sealed partial class Terrain
    {
        public readonly List<Watercourse> Waterways=new List<Watercourse>();
        public readonly List<GroundPatch> FloodPools=new List<GroundPatch>();
        public readonly List<LayoutPath> Crossings=new List<LayoutPath>();
        public readonly List<Aqueduct> Aqueducts=new List<Aqueduct>();
        void PlanWaterCity(SeededRandom rng,int flavor)
        {
            LayoutMood=new[]{"Broken waterways","Sunken districts","Aqueduct remains"}[flavor];
            wetDepth=0.45f+rng.Next()*0.25f;
            Rooms.Add(new LayoutRoom { R=16,Dry=true });
            int count=8+(int)(rng.Next()*4);
            for(int i=0;i<count;i++)
            {
                float a=layoutAngle+i*M.Tau/count+(rng.Next()-0.5f)*0.55f,d=30+rng.Next()*45;
                var room=new LayoutRoom { X=M.Cos(a)*d,Z=M.Sin(a)*d,R=7+rng.Next()*5,Dry=rng.Next()>0.24f };
                if(Rooms.Exists(r=>M.Hypot(room.X-r.X,room.Z-r.Z)<room.R+r.R+3))continue;
                Rooms.Add(room);
                if(!room.Dry)FloodPools.Add(new GroundPatch { X=room.X,Z=room.Z,Radius=room.R+2 });
                int parent=0;float best=float.MaxValue;
                for(int j=0;j<Rooms.Count-1;j++)
                {
                    float dist=M.Hypot(room.X-Rooms[j].X,room.Z-Rooms[j].Z);
                    if(dist<best){parent=j;best=dist;}
                }
                LayoutRoom from=Rooms[parent];float mx=(from.X+room.X)*0.5f+(rng.Next()-0.5f)*10,mz=(from.Z+room.Z)*0.5f+(rng.Next()-0.5f)*10;
                Paths.Add(new LayoutPath { Ax=from.X,Az=from.Z,Bx=mx,Bz=mz,Width=4+rng.Next()*2 });
                Paths.Add(new LayoutPath { Ax=mx,Az=mz,Bx=room.X,Bz=room.Z,Width=4+rng.Next()*2 });
                if(rng.Next()<0.55f)Mark(5,room.X+room.R*0.6f,room.Z,9,8);
            }
            float offset=23+rng.Next()*8,phase=rng.Next()*M.Tau,ax,az;
            FromTown(offset+M.Sin(phase-2.5f)*9,-86,out ax,out az);
            for(int i=0;i<6;i++)
            {
                float z=-86+(i+1)*28.5f,bx,bz;FromTown(offset+M.Sin(phase+z*0.035f)*9,z,out bx,out bz);
                var path=new LayoutPath { Ax=ax,Az=az,Bx=bx,Bz=bz,Width=4.5f+rng.Next()*1.5f };
                Waterways.Add(new Watercourse { Path=path,Depth=3.2f+rng.Next()*0.5f,Current=2.3f });
                float mx=(ax+bx)*0.5f,mz=(az+bz)*0.5f,dx=bx-ax,dz=bz-az,len=M.Hypot(dx,dz),nx=-dz/len,nz=dx/len;
                if(i%2==0)Crossings.Add(new LayoutPath { Ax=mx-nx*18,Az=mz-nz*18,Bx=mx+nx*18,Bz=mz+nz*18,Width=6 });
                if(i==1||i==4)Aqueducts.Add(new Aqueduct { X=mx,Z=mz,Angle=(float)Math.Atan2(nz,nx),Height=8+rng.Next()*3 });
                if(i==1||i==3)
                {
                    float ex,ez;FromTown(-65+(rng.Next()-0.5f)*20,z+16,out ex,out ez);
                    Waterways.Add(new Watercourse { Path=new LayoutPath { Ax=mx,Az=mz,Bx=ex,Bz=ez,Width=3+rng.Next()*2 },Depth=0.5f+rng.Next()*0.3f,Current=0 });
                }
                ax=bx;az=bz;
            }
            for(int i=0;i<3;i++)
            {
                float a=rng.Next()*M.Tau,d=38+rng.Next()*36;
                FloodPools.Add(new GroundPatch { X=M.Cos(a)*d,Z=M.Sin(a)*d,Radius=8+rng.Next()*6 });
            }
            foreach(LayoutRoom r in Rooms)if(r.Dry && M.Hypot(r.X,r.Z)>20 && rng.Next()<0.4f)Mark(0,r.X,r.Z,10,8);
            Mark(4,8,-8,5,5);
        }
        public float CanalDepth(float x,float z)
        {
            if(!IsValley || LayoutVersion==0 || M.Hypot(x,z)<16)return 0;
            float depth=0;
            foreach(Watercourse w in Waterways)depth=M.Max(depth,w.Depth*(1-M.Smoothstep(0,2,-PathClearance(w.Path,x,z))));
            foreach(LayoutPath p in Crossings)depth*=M.Smoothstep(0,2,-PathClearance(p,x,z));
            return depth*M.Smoothstep(16,22,M.Hypot(x,z));
        }
        float WaterCityFloor(float x,float z)
        {
            float r=M.Hypot(x,z),flood=0;
            foreach(GroundPatch pool in FloodPools)flood=M.Max(flood,1-M.Smoothstep(pool.Radius-2,pool.Radius+3,M.Hypot(x-pool.X,z-pool.Z)));
            float floor=0.35f+0.10f*M.Sin(x*0.07f)*M.Cos(z*0.06f)-flood*(wetDepth+0.35f);
            float depth=CanalDepth(x,z);floor=M.Min(floor,0.35f-depth);
            foreach(LayoutPath crossing in Crossings)floor=M.Lerp(floor,0.35f,1-M.Smoothstep(0,2,-PathClearance(crossing,x,z)));
            floor=M.Lerp(0.35f,floor,M.Smoothstep(14,19,r));
            return floor+M.Smoothstep(79,112,r)*(9+3*M.Sin(x*0.045f)+2*M.Cos(z*0.06f));
        }
        public bool DeepWaterNear(float x,float z,float radius)
        {
            return CanalDepth(x,z)>0.65f || CanalDepth(x-radius,z)>0.65f || CanalDepth(x+radius,z)>0.65f || CanalDepth(x,z-radius)>0.65f || CanalDepth(x,z+radius)>0.65f;
        }
        void PlaceOnBank(ref float x,ref float z,float radius)
        {
            if(!DeepWaterNear(x,z,radius+1.5f))return;
            float ox=x,oz=z;
            for(int ring=2;ring<=30;ring+=2)for(int i=0;i<32;i++)
            {
                float a=i*M.Tau/32,px=ox+M.Cos(a)*ring,pz=oz+M.Sin(a)*ring;
                if(!DeepWaterNear(px,pz,radius+1.5f) && ValidPlacement(px,pz,radius+1)){x=px;z=pz;return;}
            }
            x=z=0;
        }
        public void CanalCurrent(float x,float z,out float vx,out float vz)
        {
            vx=vz=0;if(CanalDepth(x,z)<1.4f)return;
            foreach(Watercourse w in Waterways)
            {
                if(w.Current==0 || PathClearance(w.Path,x,z)<-1)continue;
                float dx=w.Path.Bx-w.Path.Ax,dz=w.Path.Bz-w.Path.Az,len=M.Max(1,M.Hypot(dx,dz));
                vx=dx/len*w.Current;vz=dz/len*w.Current;return;
            }
        }
    }
}
