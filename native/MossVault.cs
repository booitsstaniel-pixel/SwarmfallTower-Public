using System;
using System.IO;
using System.Reflection;

namespace Swarmfall
{
    sealed partial class Renderer
    {
        uint mossWall, mossSand;
        uint mossFern, mossTree, mossCanopy, mossRubble;
        readonly Batch mossFerns=new Batch(2000),mossTrees=new Batch(150),mossCrowns=new Batch(150),mossRocks=new Batch(800);

        void LoadMossPlants()
        {
            mossFern=LoadPropTexture("mossFern",false,true);mossTree=LoadPropTexture("mossTree",false,true);
            mossCanopy=LoadPropTexture("mossCanopy",false,true);mossRubble=LoadPropTexture("mossRubble",false,true);
        }

        void DrawMossPlants()
        {
            if(!run.Terrain.IsMoss) return;
            float px,pz;ScenePoint(out px,out pz);
            mossFerns.Reset();mossTrees.Reset();mossCrowns.Reset();mossRocks.Reset();
            foreach(Prop p in run.Terrain.Props)
            {
                if(run.Terrain.GroundSpeed(p.X,p.Z)<1 || M.Hypot(p.X-px,p.Z-pz)<3 || M.Hypot(p.X-px,p.Z-pz)>70) continue;
                bool rock=p.S>0.65f;
                float size=rock?2.4f+p.S*2:2+p.S*3;
                Billboard(rock?mossRocks:mossFerns,p.X,run.Terrain.HeightAt(p.X,p.Z)-0.1f,p.Z,size,size,-1,0,0,false,0.87f,0.94f,0.92f,1);
            }
            int n=0;
            foreach(Collider c in run.Terrain.Colliders)
            {
                if(!c.Tall || n++%3!=0 || BlocksView(c.X,c.Z,c.R*2)) continue;
                Billboard(mossTrees,c.X,c.Base-0.2f,c.Z,c.R*3,c.Top-c.Base,-1,0,0,false,0.82f,0.9f,0.88f,1);
                Billboard(mossCrowns,c.X,c.Top-4,c.Z,c.R*5,c.R*4,-1,0,0,false,0.75f,0.85f,0.82f,1);
            }
            Gl.BindTexture(Gl.TEXTURE_2D,mossFern);mossFerns.Draw();
            Gl.BindTexture(Gl.TEXTURE_2D,mossRubble);mossRocks.Draw();
            Gl.BindTexture(Gl.TEXTURE_2D,mossTree);mossTrees.Draw();
            Gl.BindTexture(Gl.TEXTURE_2D,mossCanopy);mossCrowns.Draw();
        }

        static uint LoadWorldTexture(string name,bool repeat=true)
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","icons",name+".png");
            using (Stream s = File.Exists(path) ? File.OpenRead(path) : (Assembly.GetExecutingAssembly().GetManifestResourceStream("icons/"+name+".png")
                ?? Assembly.GetExecutingAssembly().GetManifestResourceStream("icons/"+name+".jpg")))
            {
                if(s==null) throw new FileNotFoundException("Missing environment material",name);
                Pixels p=Platform.Decode(s,name);
                byte[] rgba=new byte[p.Width*p.Height*4];
                for(int i=0;i<p.Argb.Length;i++)
                {
                    uint c=p.Argb[i]; rgba[i*4]=(byte)Pixels.R(c);rgba[i*4+1]=(byte)Pixels.G(c);rgba[i*4+2]=(byte)Pixels.B(c);rgba[i*4+3]=255;
                }
                return UploadTexture(rgba,p.Width,p.Height,Gl.LINEAR,repeat?Gl.REPEAT:Gl.CLAMP);
            }
        }

        void ReleaseMossTextures()
        {
            if(mossWall!=0) Gl.DeleteTextures(1,ref mossWall);
            if(mossSand!=0) Gl.DeleteTextures(1,ref mossSand);
            if(mossFern!=0) Gl.DeleteTextures(1,ref mossFern);
            if(mossTree!=0) Gl.DeleteTextures(1,ref mossTree);
            if(mossCanopy!=0) Gl.DeleteTextures(1,ref mossCanopy);
            if(mossRubble!=0) Gl.DeleteTextures(1,ref mossRubble);
            mossFern=mossTree=mossCanopy=mossRubble=0;
            mossWall=mossSand=0;
        }

        void MossSand(Terrain t)
        {
            Gl.BindTexture(Gl.TEXTURE_2D,mossSand);
            Gl.Begin(Gl.TRIANGLES);
            SetColor(new Col(0.85f,0.87f,0.83f));
            foreach(Quicksand q in t.Sand)
            {
                // Concentric tessellation follows the same heightfield as the surrounding terrain.
                for(int ring=0;ring<8;ring++) for(int i=0;i<64;i++)
                {
                    float a=i*M.Tau/64, b=(i+1)*M.Tau/64;
                    float inner=q.Radius*ring/8,outer=q.Radius*(ring+1)/8;
                    SandVertex(t,q,a,inner);SandVertex(t,q,b,outer);SandVertex(t,q,a,outer);
                    SandVertex(t,q,a,inner);SandVertex(t,q,b,inner);SandVertex(t,q,b,outer);
                }
            }
            Gl.End();
            Gl.BindTexture(Gl.TEXTURE_2D,tileTexture);
        }
        static void SandVertex(Terrain t,Quicksand q,float angle,float radius)
        {
            radius=radius/q.Radius*q.Edge(angle);
            float x=q.X+M.Cos(angle)*radius,z=q.Z+M.Sin(angle)*radius;
            Gl.TexCoord(0.5f+(x-q.X)/(q.Radius*2),0.5f+(z-q.Z)/(q.Radius*2));
            Gl.Vertex(x,t.HeightAt(x,z)+0.045f,z);
        }

        void MossSolids(Terrain t)
        {
            // Called inside the terrain triangle list; render masonry with its painted material.
            Gl.End(); Gl.Enable(Gl.TEXTURE_2D); Gl.BindTexture(Gl.TEXTURE_2D,mossWall); Gl.Begin(Gl.TRIANGLES);
            int n=0;
            foreach(Collider c in t.Colliders)
            {
                if(c.Tall && n++%3==0) continue; // Painted tree with the same collision footprint.
                float h=c.Top-c.Base,r=c.R*0.70f;
                // The square base fits inside the collision circle. Stepped caps stay within it too.
                MossBox(c.X,c.Base-0.4f,c.Z,r,h+0.4f,r,0.88f);
                MossBox(c.X,c.Top-0.35f,c.Z,r*1.01f,0.35f,r*1.01f,1);
                if(c.Tall) MossBox(c.X,c.Top-2.2f,c.Z,r*0.88f,1.8f,r*0.88f,0.9f);
            }
            Gl.End();Gl.Disable(Gl.TEXTURE_2D);Gl.Begin(Gl.TRIANGLES);
        }

        static void MossBox(float x,float y,float z,float rx,float h,float rz,float shade)
        {
            for(int side=0;side<4;side++)
            {
                float ax=side==0||side==3?-rx:rx,az=side<2?-rz:rz;
                float bx=side<2?rx:-rx,bz=side==0||side==3?-rz:rz;
                SetColor(new Col(shade*(side%2==0?0.8f:0.65f),shade*(side%2==0?0.85f:0.72f),shade*(side%2==0?0.83f:0.7f)));
                MossQuad(x+ax,y,z+az,x+bx,y,z+bz,x+bx,y+h,z+bz,x+ax,y+h,z+az,rx*0.55f,h*0.24f);
            }
            SetColor(new Col(shade,shade,shade));
            MossQuad(x-rx,y+h,z-rz,x+rx,y+h,z-rz,x+rx,y+h,z+rz,x-rx,y+h,z+rz,1,1);
        }
        static void MossQuad(float ax,float ay,float az,float bx,float by,float bz,float cx,float cy,float cz,float dx,float dy,float dz,float u,float v)
        {
            Gl.TexCoord(0,0);Gl.Vertex(ax,ay,az);Gl.TexCoord(u,0);Gl.Vertex(bx,by,bz);Gl.TexCoord(u,v);Gl.Vertex(cx,cy,cz);
            Gl.TexCoord(0,0);Gl.Vertex(ax,ay,az);Gl.TexCoord(u,v);Gl.Vertex(cx,cy,cz);Gl.TexCoord(0,v);Gl.Vertex(dx,dy,dz);
        }
    }
}
