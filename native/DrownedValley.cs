using System;

namespace Swarmfall
{
    sealed partial class Renderer
    {
        uint valleyWall,valleyWater,valleyWaterList,valleyMountainList;
        readonly uint[] valleyArt=new uint[6];
        readonly Batch[] valleyProps={new Batch(16),new Batch(200),new Batch(900),new Batch(900),new Batch(32),new Batch(64)};
        void LoadValleyTextures()
        {
            valleyWall=LoadWorldTexture("valleyWall");valleyWater=LoadWorldTexture("valleyWater");
            string[] names={"valleyGate","valleyColumn","valleyRubble","valleyReeds","valleyStatue","valleyCorner"};
            for(int i=0;i<6;i++)valleyArt[i]=LoadPropTexture(names[i],false,true);
        }
        void ReleaseValleyTextures()
        {
            if(valleyWall!=0)Gl.DeleteTextures(1,ref valleyWall);if(valleyWater!=0)Gl.DeleteTextures(1,ref valleyWater);
            if(valleyWaterList!=0)Gl.DeleteLists(valleyWaterList,1);
            if(valleyMountainList!=0)Gl.DeleteLists(valleyMountainList,1);
            valleyWall=valleyWater=valleyWaterList=0;
            valleyMountainList=0;
            for(int i=0;i<6;i++){if(valleyArt[i]!=0)Gl.DeleteTextures(1,ref valleyArt[i]);valleyArt[i]=0;}
        }
        void ValleySolids(Terrain t)
        {
            foreach(Aqueduct a in t.Aqueducts)
            {
                AqueductBox(a,-11,6,a.Height-0.4f,1.3f,1.8f);
                AqueductBox(a,12,5,a.Height-0.4f,1.3f,1.8f);
                foreach(float u in new[]{-15f,-10f,11f,16f})AqueductBox(a,u,0.8f,a.Height+0.8f,0.65f,2.0f);
            }
            foreach(Collider c in t.Colliders)
            {
                float r=c.R*0.7f;
                MossBox(c.X,c.Base-0.15f,c.Z,r,c.Top-c.Base+0.15f,r,0.82f);
                MossBox(c.X,c.Top-0.23f,c.Z,r*1.01f,0.23f,r*1.01f,0.9f);
            }
        }
        static void AqueductBox(Aqueduct a,float u,float rx,float y,float h,float rz)
        {
            for(int side=0;side<4;side++)
            {
                float ax=side==0||side==3?-rx:rx,az=side<2?-rz:rz;
                float bx=side<2?rx:-rx,bz=side==0||side==3?-rz:rz;
                SetColor(new Col(0.66f,0.72f,0.75f));
                AquaQuad(a,u+ax,y,az,u+bx,y,bz,u+bx,y+h,bz,u+ax,y+h,az,rx*0.4f,h*0.3f);
            }
            SetColor(new Col(0.75f,0.8f,0.83f));AquaQuad(a,u-rx,y+h,-rz,u+rx,y+h,-rz,u+rx,y+h,rz,u-rx,y+h,rz,2,1);
        }
        static void AquaQuad(Aqueduct a,float ax,float ay,float az,float bx,float by,float bz,float cx,float cy,float cz,float dx,float dy,float dz,float u,float v)
        {
            float c=M.Cos(a.Angle),s=M.Sin(a.Angle);
            MossQuad(a.X+ax*c-az*s,ay,a.Z+ax*s+az*c,a.X+bx*c-bz*s,by,a.Z+bx*s+bz*c,a.X+cx*c-cz*s,cy,a.Z+cx*s+cz*c,a.X+dx*c-dz*s,dy,a.Z+dx*s+dz*c,u,v);
        }
        void BuildValleyMountains()
        {
            valleyMountainList=Gl.GenLists(1);Gl.NewList(valleyMountainList,Gl.COMPILE);Gl.Begin(Gl.TRIANGLES);
            // Soft distant silhouettes keep the valley's mountains distinct from the city's masonry.
            for(int i=0;i<12;i++)
            {
                float a=i*M.Tau/12+0.3f,x=M.Cos(a)*170,z=M.Sin(a)*170;
                ValleyMountain(x,z,37+(i%3)*9,21+(i%4)*8,0.66f);
            }
            for(int i=0;i<16;i++)
            {
                float a=i*M.Tau/16+0.12f,x=M.Cos(a)*218,z=M.Sin(a)*218;
                ValleyMountain(x,z,48+(i%4)*9,56+(i%5)*11,0.58f);
            }
            Gl.End();Gl.EndList();
        }
        static void ValleyMountain(float x,float z,float radius,float height,float shade)
        {
            for(int row=0;row<12;row++)for(int col=0;col<12;col++)
            {
                float ax=-1+col/6f,az=-1+row/6f,bx=ax+1/6f,bz=az+1/6f;
                ValleyHillVertex(x,z,radius,height,shade,ax,az);ValleyHillVertex(x,z,radius,height,shade,bx,az);ValleyHillVertex(x,z,radius,height,shade,bx,bz);
                ValleyHillVertex(x,z,radius,height,shade,ax,az);ValleyHillVertex(x,z,radius,height,shade,bx,bz);ValleyHillVertex(x,z,radius,height,shade,ax,bz);
            }
        }
        static void ValleyHillVertex(float x,float z,float radius,float height,float shade,float nx,float nz)
        {
            float envelope=M.Max(0,1-nx*nx-nz*nz);
            float h=height*envelope*envelope*(0.72f+0.17f*M.Sin(nx*5+x)+0.11f*M.Cos(nz*6-z));
            float light=shade*(0.9f+0.12f*envelope+0.04f*nx);
            SetColor(new Col(light*0.87f,light*0.95f,light));Gl.Vertex(x+nx*radius,h-1,z+nz*radius);
        }

        struct FloodPoint
        {
            public float X,Z,H;
            public FloodPoint(float x,float z,float h){X=x;Z=z;H=h;}
        }
        readonly FloodPoint[] floodClip=new FloodPoint[5];
        void BuildValleyWater(Terrain t)
        {
            valleyWaterList=Gl.GenLists(1);Gl.NewList(valleyWaterList,Gl.COMPILE);Gl.Begin(Gl.TRIANGLES);
            Gl.Color4(0.8f,0.89f,1,0.64f);
            int n=Terrain.GridSize;
            for(int z=0;z<n-1;z++)for(int x=0;x<n-1;x++)
            {
                FloodPoint a=FloodGrid(t,x,z),b=FloodGrid(t,x,z+1),c=FloodGrid(t,x+1,z),d=FloodGrid(t,x+1,z+1);
                FloodTriangle(a,b,c);FloodTriangle(c,b,d);
            }
            Gl.End();Gl.EndList();
        }
        static FloodPoint FloodGrid(Terrain t,int x,int z)
        {
            return new FloodPoint(x*Terrain.Step-Terrain.Half,z*Terrain.Step-Terrain.Half,t.Heights[z*Terrain.GridSize+x]);
        }
        void FloodTriangle(FloodPoint a,FloodPoint b,FloodPoint c)
        {
            int count=0;FloodPoint prev=c;
            for(int i=0;i<3;i++)
            {
                FloodPoint cur=i==0?a:i==1?b:c;
                bool pi=prev.H<0,ci=cur.H<0;
                if(pi!=ci)
                {
                    float mix=prev.H/(prev.H-cur.H);
                    floodClip[count++]=new FloodPoint(M.Lerp(prev.X,cur.X,mix),M.Lerp(prev.Z,cur.Z,mix),0);
                }
                if(ci)floodClip[count++]=cur;prev=cur;
            }
            for(int i=1;i<count-1;i++){FloodVertex(floodClip[0]);FloodVertex(floodClip[i]);FloodVertex(floodClip[i+1]);}
        }
        void FloodVertex(FloodPoint p)
        {
            bool deep=run.Terrain.CanalDepth(p.X,p.Z)>1.4f;
            if(deep)Gl.Color4(0.28f,0.48f,0.67f,0.88f);else Gl.Color4(0.8f,0.89f,1,0.64f);
            Gl.TexCoord(p.X/13,p.Z/13);Gl.Vertex(p.X,0.015f,p.Z);
        }
        void DrawValleyWater()
        {
            if(!run.Terrain.IsValley || valleyWaterList==0)return;
            Gl.Disable(Gl.ALPHA_TEST);Gl.Enable(Gl.BLEND);Gl.BlendFunc(Gl.SRC_ALPHA,Gl.ONE_MINUS_SRC_ALPHA);Gl.DepthMask(0);
            Gl.BindTexture(Gl.TEXTURE_2D,valleyWater);
            Gl.CallList(valleyWaterList);
            Gl.Begin(Gl.TRIANGLES);
            foreach(Aqueduct a in run.Terrain.Aqueducts)
            {
                foreach(float u in new[]{-5f,7f})
                {
                    float x=a.X+M.Cos(a.Angle)*u,z=a.Z+M.Sin(a.Angle)*u;
                    float nx=-M.Sin(a.Angle)*1.25f,nz=M.Cos(a.Angle)*1.25f,top=a.Height+0.95f,shift=-run.Time*0.8f;
                    Gl.Color4(0.68f,0.85f,0.97f,0.62f);
                    Gl.TexCoord(0,shift);Gl.Vertex(x-nx,top,z-nz);Gl.TexCoord(1,shift);Gl.Vertex(x+nx,top,z+nz);Gl.TexCoord(1,shift+3);Gl.Vertex(x+nx,0.06f,z+nz);
                    Gl.TexCoord(0,shift);Gl.Vertex(x-nx,top,z-nz);Gl.TexCoord(1,shift+3);Gl.Vertex(x+nx,0.06f,z+nz);Gl.TexCoord(0,shift+3);Gl.Vertex(x-nx,0.06f,z-nz);
                    Gl.Color4(0.85f,0.93f,1,0.65f);float spread=2.3f+M.Sin(run.Time*3)*0.25f;
                    MossQuad(x-spread,0.055f,z-spread,x+spread,0.055f,z-spread,x+spread,0.055f,z+spread,x-spread,0.055f,z+spread,1,1);
                    Gl.Color4(0.62f,0.82f,0.94f,0.7f);
                    AquaQuad(a,u<0?-17:7,top,-1.2f,u<0?-5:17,top,-1.2f,u<0?-5:17,top,1.2f,u<0?-17:7,top,1.2f,3,1);
                }
            }
            Gl.End();
            Gl.Disable(Gl.BLEND);Gl.DepthMask(1);Gl.Enable(Gl.ALPHA_TEST);Gl.AlphaFunc(Gl.GREATER,0.5f);
        }

        void ValleySprite(int type,float x,float z,float w,float h)
        {
            float y=run.Terrain.HeightAt(x,z)-0.05f;
            Billboard(valleyProps[type],x,y,z,w,h,-1,0,0,false,0.9f,0.95f,1,1);
        }
        void DrawValleyProps()
        {
            Terrain t=run.Terrain;if(!t.IsValley)return;
            float px,pz;ScenePoint(out px,out pz);
            foreach(Batch b in valleyProps)b.Reset();int n=0;
            foreach(Prop p in t.Props)
            {
                int i=n++;if(M.Hypot(p.X-px,p.Z-pz)>65 || M.Hypot(p.X-px,p.Z-pz)<3)continue;
                if(i%3!=0)continue;
                int type=t.InValleyWater(p.X,p.Z)?3:2;
                float size=2+p.S*2.5f;ValleySprite(type,p.X,p.Z,size,size);
            }
            n=0;
            foreach(Collider c in t.Colliders)
            {
                if(n++%5==0 && !BlocksView(c.X,c.Z,c.R*2))ValleySprite(1,c.X,c.Z,c.R*2,c.Top-c.Base+2);
            }
            if(t.LayoutVersion>0)foreach(LayoutMark mark in t.Marks)if(!BlocksView(mark.X,mark.Z,5))ValleySprite(mark.Kind,mark.X,mark.Z,mark.W,mark.H);
            if(t.LayoutVersion==0)
            {
            for(int row=-2;row<2;row++)for(int col=-2;col<2;col++)
            {
                float x=col*32+24,z=row*32+24;
                if((row+col)%2==0 && !BlocksView(x,z,5))ValleySprite(5,x,z,10,9);
            }
            if(!BlocksView(0,-28,5))ValleySprite(0,0,-28,11,9);
            if(!BlocksView(0,-63,5))ValleySprite(0,0,-63,10,8.5f);
            ValleySprite(4,8,-8,5,5);ValleySprite(4,-8,8,4.5f,4.5f);
            }
            for(int i=0;i<6;i++){Gl.BindTexture(Gl.TEXTURE_2D,valleyArt[i]);valleyProps[i].Draw();}
        }
    }
}
