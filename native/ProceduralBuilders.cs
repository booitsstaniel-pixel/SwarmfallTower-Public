using System;
using System.Collections.Generic;

namespace Swarmfall
{
    sealed partial class Terrain
    {
        void BuildMineIce()
        {
            var rng=new SeededRandom(Seed^0x91ac3u);
            for(int i=1;i<Rooms.Count;i++)
            {
                LayoutRoom room=Rooms[i];float a=rng.Next()*M.Tau,d=room.R*0.3f;
                Ice.Add(new GroundPatch { X=room.X+M.Cos(a)*d,Z=room.Z+M.Sin(a)*d,Radius=4+rng.Next()*2 });
            }
            foreach(GroundPatch p in Ice)
            {
                float level=HeightAt(p.X,p.Z)-0.12f;
                for(int z=0;z<GridSize;z++)for(int x=0;x<GridSize;x++)
                {
                    float d=M.Hypot(x*Step-Half-p.X,z*Step-Half-p.Z);
                    int at=z*GridSize+x;Heights[at]=M.Lerp(Heights[at],level,1-M.Smoothstep(p.Radius*0.85f,p.Radius*1.35f,d));
                }
            }
        }
        void BuildMineWalls()
        {
            Colliders.Clear();var rng=new SeededRandom(Seed^0xb42au);
            for(int z=-96;z<=96;z+=5)for(int x=-96;x<=96;x+=5)
            {
                float clear=LayoutClearance(x,z);
                if(clear>-3 || clear<-9)continue;
                float y=HeightAt(x,z);
                Colliders.Add(new Collider { X=x,Z=z,R=3,Base=y-3,Top=y+9+rng.Next()*8,Tall=true });
            }
            SealMineWalls();
            Props.RemoveAll(p=>LayoutClearance(p.X,p.Z)<2);
            foreach(Prop p in Props)p.Glow=false;
        }
        void BuildJungle(SeededRandom rng)
        {
            Colliders.Clear();
            // Connected clearings remain open; trees and breached masonry define their edges.
            for(int i=0;i<900;i++)
            {
                float a=rng.Next()*M.Tau,d=18+M.Sqrt(rng.Next())*79,x=M.Cos(a)*d,z=M.Sin(a)*d;
                if(LayoutClearance(x,z)>-4 || Colliders.Exists(c=>M.Hypot(c.X-x,c.Z-z)<c.R+5))continue;
                float y=HeightAt(x,z);
                Colliders.Add(new Collider { X=x,Z=z,R=2.5f+rng.Next(),Base=y,Top=y+15+rng.Next()*9,Tall=true });
            }
            for(int n=1;n<Rooms.Count;n++)
            {
                LayoutRoom r=Rooms[n];
                for(int i=0;i<10;i++)
                {
                    float a=layoutAngle+i*M.Tau/10,x=r.X+M.Cos(a)*(r.R-2),z=r.Z+M.Sin(a)*(r.R-2);
                    if(RoadClearance(x,z)>-4 || rng.Next()<0.28f)continue;
                    float y=HeightAt(x,z);
                    Colliders.Add(new Collider { X=x,Z=z,R=2.2f,Base=y,Top=y+2+rng.Next()*5,Tall=false });
                }
                for(int i=0;i<35;i++)
                {
                    float a=rng.Next()*M.Tau,x=r.X+M.Cos(a)*r.R*0.55f,z=r.Z+M.Sin(a)*r.R*0.55f;
                    if(RoadClearance(x,z)>1 || !ValidPlacement(x,z,6))continue;
                    Sand.Add(new Quicksand { X=x,Z=z,Radius=3.5f+rng.Next() });break;
                }
            }
            for(int i=0;i<900;i++)
            {
                float a=rng.Next()*M.Tau,d=22+M.Sqrt(rng.Next())*75,x=M.Cos(a)*d,z=M.Sin(a)*d;
                if(RoadClearance(x,z)>2)continue;
                Props.Add(new Prop { X=x,Z=z,Y=HeightAt(x,z),S=0.25f+rng.Next()*0.4f });
            }
            foreach(Prop p in Props)p.Glow=false;
        }
        void BuildCityBlocks()
        {
            Colliders.Clear();var rng=new SeededRandom(Seed^0x79ba2u);
            foreach(Aqueduct a in Aqueducts)foreach(float u in new[]{-16f,-9f,9f,16f})
            {
                float x=a.X+M.Cos(a.Angle)*u,z=a.Z+M.Sin(a.Angle)*u,y=HeightAt(x,z);
                Colliders.Add(new Collider { X=x,Z=z,R=1.4f,Base=y,Top=a.Height,Tall=true });
            }
            foreach(LayoutRoom room in Rooms)
            {
                for(int i=0;i<8;i++)
                {
                    if(M.Hypot(room.X,room.Z)<20 || i%2==0 || rng.Next()<0.38f)continue;
                    float a=layoutAngle+i*M.Tau/8,x=room.X+M.Cos(a)*room.R,z=room.Z+M.Sin(a)*room.R;
                    if(RoadClearance(x,z)>-3 || M.Hypot(x,z)<15 || CanalDepth(x,z)>0.8f)continue;
                    float y=HeightAt(x,z);
                    Colliders.Add(new Collider { X=x,Z=z,R=2.2f,Base=y,Top=y+2+rng.Next()*5,Tall=false });
                }
            }
            Props.RemoveAll(p=>M.Hypot(p.X,p.Z)<12 || RoadClearance(p.X,p.Z)>1);
            foreach(Prop p in Props){p.Y=HeightAt(p.X,p.Z);p.Glow=false;}
        }
        // Two columns that only touch corner to corner leave a gap a hair narrower than the player, and a hard push
        // squeezes through it and out of the cave. A slim column fills each of those gaps.
        void SealMineWalls()
        {
            int walls=Colliders.Count;
            for(int i=0;i<walls;i++)for(int k=i+1;k<walls;k++)
            {
                Collider a=Colliders[i],b=Colliders[k];
                if(Math.Abs(Math.Abs(a.X-b.X)-5)>0.1f || Math.Abs(Math.Abs(a.Z-b.Z)-5)>0.1f)continue;
                if(Colliders.FindIndex(0,walls,c=>(Math.Abs(c.X-a.X)<0.1f && Math.Abs(c.Z-b.Z)<0.1f) || (Math.Abs(c.X-b.X)<0.1f && Math.Abs(c.Z-a.Z)<0.1f))>=0)continue;
                Colliders.Add(new Collider { X=(a.X+b.X)*0.5f,Z=(a.Z+b.Z)*0.5f,R=1.2f,Base=M.Min(a.Base,b.Base),Top=M.Min(a.Top,b.Top),Tall=true });
            }
        }
        public void ProjectToLayout(ref float x,ref float z,float margin)
        {
            float ox=x,oz=z,best=float.MaxValue,bx=0,bz=0;
            foreach(LayoutRoom r in Rooms)MesaCandidate(ox,oz,r.X,r.Z,M.Max(1,r.R-margin),ref best,ref bx,ref bz);
            foreach(LayoutPath p in Paths)
            {
                float dx=p.Bx-p.Ax,dz=p.Bz-p.Az,u=M.Clamp(((ox-p.Ax)*dx+(oz-p.Az)*dz)/M.Max(0.001f,dx*dx+dz*dz),0,1);
                MesaCandidate(ox,oz,M.Lerp(p.Ax,p.Bx,u),M.Lerp(p.Az,p.Bz,u),M.Max(1,p.Width-margin),ref best,ref bx,ref bz);
            }
            x=bx;z=bz;
        }
        List<Collider>[] navigationSolids;
        bool NavigationClear(float x,float z,float margin=3)
        {
            if(IsMesa && MesaClearance(x,z)<M.Max(margin,LayoutVersion>0?(margin>=3?6.3f:6f):3.8f))return false;
            if(IsValley && DeepWaterNear(x,z,margin>=3?1.8f:1))return false;
            if(IsCrystal && LayoutVersion>0 && LayoutClearance(x,z)<margin)return false;
            if(!IsMesa && M.Hypot(x,z)>BoundaryStart-4)return false;
            if(navigationSolids==null)
            {
                navigationSolids=new List<Collider>[24*24];
                foreach(Collider c in Colliders)
                {
                    if(c.Scenery)continue;
                    int minX=(int)Math.Floor((c.X-c.R-1.8f+144)/12),maxX=(int)Math.Floor((c.X+c.R+1.8f+144)/12);
                    int minZ=(int)Math.Floor((c.Z-c.R-1.8f+144)/12),maxZ=(int)Math.Floor((c.Z+c.R+1.8f+144)/12);
                    for(int j=Math.Max(0,minZ);j<=Math.Min(23,maxZ);j++)for(int i=Math.Max(0,minX);i<=Math.Min(23,maxX);i++)
                    {
                        int at=j*24+i;if(navigationSolids[at]==null)navigationSolids[at]=new List<Collider>();navigationSolids[at].Add(c);
                    }
                }
            }
            int gx=(int)Math.Floor((x+144)/12),gz=(int)Math.Floor((z+144)/12);
            if(gx<0||gz<0||gx>=24||gz>=24)return false;
            List<Collider> bucket=navigationSolids[gz*24+gx];
            if(bucket!=null)foreach(Collider c in bucket)
            {
                float dx=c.X-x,dz=c.Z-z,r=c.R+(margin>=3?1.8f:0.8f);if(dx*dx+dz*dz<r*r)return false;
            }
            return true;
        }
    }
}
