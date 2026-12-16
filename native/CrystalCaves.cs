using System;

namespace Swarmfall
{
    sealed partial class Renderer
    {
        uint caveWall,caveIce;
        readonly uint[] caveArt=new uint[6];
        readonly Batch[] caveProps={new Batch(650),new Batch(650),new Batch(200),new Batch(16),new Batch(24),new Batch(900)};

        void LoadCrystalTextures()
        {
            caveWall=LoadWorldTexture("caveWall");caveIce=LoadWorldTexture("caveIce");
            string[] names={"caveBlue","cavePink","caveCeiling","caveSupport","caveCart","caveRubble"};
            for(int i=0;i<6;i++) caveArt[i]=LoadPropTexture(names[i],false,true);
        }
        void ReleaseCrystalTextures()
        {
            if(caveWall!=0) Gl.DeleteTextures(1,ref caveWall);
            if(caveIce!=0) Gl.DeleteTextures(1,ref caveIce);
            caveWall=caveIce=0;
            for(int i=0;i<caveArt.Length;i++) { if(caveArt[i]!=0) Gl.DeleteTextures(1,ref caveArt[i]);caveArt[i]=0; }
        }

        void CrystalIce(Terrain t)
        {
            Gl.BindTexture(Gl.TEXTURE_2D,caveIce);Gl.Begin(Gl.TRIANGLES);
            foreach(GroundPatch p in t.Ice)
            {
                for(int ring=0;ring<10;ring++) for(int i=0;i<80;i++)
                {
                    float a=i*M.Tau/80,b=(i+1)*M.Tau/80,inner=ring/10f,outer=(ring+1)/10f;
                    IceVertex(t,p,a,inner);IceVertex(t,p,b,outer);IceVertex(t,p,a,outer);
                    IceVertex(t,p,a,inner);IceVertex(t,p,b,inner);IceVertex(t,p,b,outer);
                }
            }
            Gl.End();
            CrystalLightPools(t);
            Gl.BindTexture(Gl.TEXTURE_2D,tileTexture);
        }
        static void CrystalLightPools(Terrain t)
        {
            Gl.Disable(Gl.TEXTURE_2D);Gl.Enable(Gl.BLEND);Gl.BlendFunc(Gl.SRC_ALPHA,Gl.ONE);Gl.DepthMask(0);
            Gl.Begin(Gl.TRIANGLES);
            int n=0;
            foreach(Prop p in t.Props)
            {
                int index=n++;if(index%5==0 || p.S<0.55f || t.OnIce(p.X,p.Z)) continue;
                Col c=new Col(index%2==0?0x47b9f5u:0xd06eee);
                float r=1.6f+p.S*1.5f;
                for(int j=0;j<20;j++)
                {
                    float a=j*M.Tau/20,b=(j+1)*M.Tau/20;
                    Gl.Color4(c.R,c.G,c.B,0.15f);Gl.Vertex(p.X,t.HeightAt(p.X,p.Z)+0.07f,p.Z);
                    float ax=p.X+M.Cos(a)*r,az=p.Z+M.Sin(a)*r,bx=p.X+M.Cos(b)*r,bz=p.Z+M.Sin(b)*r;
                    Gl.Color4(c.R,c.G,c.B,0);Gl.Vertex(ax,t.HeightAt(ax,az)+0.07f,az);Gl.Vertex(bx,t.HeightAt(bx,bz)+0.07f,bz);
                }
            }
            Gl.End();Gl.Disable(Gl.BLEND);Gl.DepthMask(1);Gl.BlendFunc(Gl.SRC_ALPHA,Gl.ONE_MINUS_SRC_ALPHA);Gl.Enable(Gl.TEXTURE_2D);
        }
        static void IceVertex(Terrain t,GroundPatch p,float angle,float fraction)
        {
            float r=p.Edge(angle)*fraction,x=p.X+M.Cos(angle)*r,z=p.Z+M.Sin(angle)*r;
            SetColor(new Col(0.8f,0.9f,1));
            Gl.TexCoord((x-p.X)/(p.Radius*2)+0.5f,(z-p.Z)/(p.Radius*2)+0.5f);
            Gl.Vertex(x,t.HeightAt(x,z)+0.045f,z);
        }

        static float CaveRoof(float x,float z) { return 40-8*M.Min(1,M.Hypot(x,z)/124); }
        void CrystalSolids(Terrain t)
        {
            Gl.End();Gl.Enable(Gl.TEXTURE_2D);Gl.BindTexture(Gl.TEXTURE_2D,caveWall);Gl.Begin(Gl.TRIANGLES);
            foreach(Collider c in t.Colliders)
            {
                int sides=7;float top=c.Top;
                for(int i=0;i<sides;i++)
                {
                    float a=i*M.Tau/sides,b=(i+1)*M.Tau/sides;
                    float ax=c.X+M.Cos(a)*c.R,az=c.Z+M.Sin(a)*c.R,bx=c.X+M.Cos(b)*c.R,bz=c.Z+M.Sin(b)*c.R;
                    float shade=0.55f+0.07f*(i%3);SetColor(new Col(shade*0.87f,shade*0.94f,shade));
                    MossQuad(ax,c.Base-1,az,bx,c.Base-1,bz,bx,top,bz,ax,top,az,c.R*0.4f,(top-c.Base)*0.12f);
                    Gl.TexCoord(0.5f,0.5f);Gl.Vertex(c.X,top,c.Z);Gl.TexCoord(0,0);Gl.Vertex(ax,top,az);Gl.TexCoord(1,0);Gl.Vertex(bx,top,bz);
                }
            }
            // A high stone vault encloses the mine without obstructing the chase camera.
            SetColor(new Col(0.35f,0.39f,0.48f));
            for(int i=0;i<96;i++)
            {
                float a=i*M.Tau/96,b=(i+1)*M.Tau/96;
                float ax=M.Cos(a)*126,az=M.Sin(a)*126,bx=M.Cos(b)*126,bz=M.Sin(b)*126;
                Gl.TexCoord(0,0);Gl.Vertex(0,40,0);Gl.TexCoord(ax/18,az/18);Gl.Vertex(ax,CaveRoof(ax,az),az);Gl.TexCoord(bx/18,bz/18);Gl.Vertex(bx,CaveRoof(bx,bz),bz);
            }
            Gl.End();Gl.Disable(Gl.TEXTURE_2D);Gl.Begin(Gl.TRIANGLES);
            if(t.LayoutVersion>0)foreach(LayoutPath path in t.Paths)
            {
                float dx=path.Bx-path.Ax,dz=path.Bz-path.Az,len=M.Hypot(dx,dz),nx=-dz/M.Max(1,len),nz=dx/M.Max(1,len);
                for(float d=2;d<len-2;d+=2)
                {
                    float x=path.Ax+dx*d/len,z=path.Az+dz*d/len,y=t.HeightAt(x,z)+0.12f;
                    SetColor(new Col(0x45424b));
                    MossQuad(x+nx*1.7f,y,z+nz*1.7f,x-nx*1.7f,y,z-nz*1.7f,x-nx*1.7f+dx/len*0.25f,y,z-nz*1.7f+dz/len*0.25f,x+nx*1.7f+dx/len*0.25f,y,z+nz*1.7f+dz/len*0.25f,0,0);
                }
            }
            // Rails follow the floor and guide the eye towards the timber passage.
            for(int j=0;t.LayoutVersion==0 && j<24;j++)
            {
                float z=-6-j*1.6f,y=t.HeightAt(0,z)+0.07f;
                SetColor(new Col(0x45424b));
                MossQuad(-1.7f,y,z-0.14f,1.7f,y,z-0.14f,1.7f,y,z+0.14f,-1.7f,y,z+0.14f,0,0);
                for(int side=-1;side<=1;side+=2)
                {
                    float x=side*1.05f;SetColor(new Col(0x7d8f9b));
                    MossQuad(x-0.055f,t.HeightAt(x,z)+0.1f,z,x+0.055f,t.HeightAt(x,z)+0.1f,z,x+0.055f,t.HeightAt(x,z-1.6f)+0.1f,z-1.6f,x-0.055f,t.HeightAt(x,z-1.6f)+0.1f,z-1.6f,0,0);
                }
            }
        }

        void CaveSprite(int type,float x,float y,float z,float w,float h)
        {
            Billboard(caveProps[type],x,y,z,w,h,-1,0,0,false,0.9f,0.94f,1,1);
        }
        void DrawCrystalProps()
        {
            Terrain t=run.Terrain;if(!t.IsCrystal) return;
            foreach(Batch b in caveProps) b.Reset();
            int n=0;
            foreach(Collider c in t.Colliders)
            {
                int index=n++;
                bool wall=M.Hypot(c.X,c.Z)>98;
                if(M.Hypot(c.X-run.Player.X,c.Z-run.Player.Z)>82) continue;
                int color=index%2;
                if(!BlocksView(c.X,c.Z,c.R*2))
                {
                    if(wall) CaveSprite(color,c.X*0.95f,c.Base+5,c.Z*0.95f,8,10);
                    else CaveSprite(color,c.X,c.Base-0.25f,c.Z,c.R*3,c.Tall?c.Top-c.Base+2:c.R*2.6f);
                }
                if(index%2==0) CaveSprite(2,c.X,CaveRoof(c.X,c.Z)-8,c.Z,8,9);
            }
            n=0;
            foreach(Prop p in t.Props)
            {
                int index=n++;
                if(t.OnIce(p.X,p.Z) || Math.Abs(p.X)<2.2f || M.Hypot(p.X-run.Player.X,p.Z-run.Player.Z)<3 || M.Hypot(p.X-run.Player.X,p.Z-run.Player.Z)>65) continue;
                float s=1.2f+p.S*2;
                CaveSprite(index%5==0?5:index%2,p.X,t.HeightAt(p.X,p.Z)-0.1f,p.Z,s,s);
            }
            if(t.LayoutVersion>0)foreach(LayoutMark mark in t.Marks)CaveSprite(mark.Kind,mark.X,t.HeightAt(mark.X,mark.Z)-0.1f,mark.Z,mark.W,mark.H);
            if(t.LayoutVersion==0)
            {
            foreach(float z in new[]{-27f,-46f,-65f})
            {
                if(!BlocksView(0,z,5)) CaveSprite(3,0,t.HeightAt(0,z)-0.2f,z,11,10);
            }
            CaveSprite(4,4,t.HeightAt(4,-24),-24,4.5f,4.5f);
            CaveSprite(4,-7,t.HeightAt(-7,-47),-47,4,4);
            }
            for(int i=0;i<6;i++) { Gl.BindTexture(Gl.TEXTURE_2D,caveArt[i]);caveProps[i].Draw(); }
        }
    }
}
