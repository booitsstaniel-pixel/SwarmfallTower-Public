using System;

namespace Swarmfall
{
    sealed partial class Renderer
    {
        uint mesaCliff,mesaCapList;
        readonly uint[] mesaArt=new uint[6];
        readonly Batch[] mesaProps={new Batch(900),new Batch(900),new Batch(150),new Batch(900),new Batch(16),new Batch(900)};
        void LoadMesaTextures()
        {
            mesaCliff=LoadWorldTexture("mesaCliff");
            LoadMesaSky();
            string[] names={"mesaGrass","mesaCactus","mesaHoodoo","mesaRubble","mesaArch","mesaAgave"};
            for(int i=0;i<6;i++)mesaArt[i]=LoadPropTexture(names[i],false,true);
        }
        void ReleaseMesaTextures()
        {
            if(mesaCliff!=0)Gl.DeleteTextures(1,ref mesaCliff);mesaCliff=0;
            ReleaseMesaSky();
            if(mesaCapList!=0)Gl.DeleteLists(mesaCapList,1);mesaCapList=0;
            for(int i=0;i<6;i++){if(mesaArt[i]!=0)Gl.DeleteTextures(1,ref mesaArt[i]);mesaArt[i]=0;}
        }
        struct MesaPoint
        {
            public float X,Z,D;
            public MesaPoint(Terrain t,float x,float z){X=x;Z=z;D=t.MesaClearance(x,z);}
        }
        readonly MesaPoint[] mesaClip=new MesaPoint[5];
        MesaPoint mesaCutA,mesaCutB;
        int MesaClipTriangle(MesaPoint a,MesaPoint b,MesaPoint c,out bool cut)
        {
            int count=0,cuts=0;MesaPoint prev=c;
            for(int i=0;i<3;i++)
            {
                MesaPoint cur=i==0?a:i==1?b:c;
                if((prev.D>=0)!=(cur.D>=0))
                {
                    float t=prev.D/(prev.D-cur.D);
                    MesaPoint q=new MesaPoint();q.X=M.Lerp(prev.X,cur.X,t);q.Z=M.Lerp(prev.Z,cur.Z,t);
                    mesaClip[count++]=q;
                    if(cuts++==0)mesaCutA=q;else mesaCutB=q;
                }
                if(cur.D>=0)mesaClip[count++]=cur;
                prev=cur;
            }
            cut=cuts==2;return count;
        }
        void MesaGround(Terrain t)
        {
            MesaMesh(false);
        }
        void MesaMesh(bool cliffs)
        {
            for(int z=-112;z<112;z+=2)for(int x=-112;x<112;x+=2)
            {
                MesaMeshTriangle(new MesaPoint(run.Terrain,x,z),new MesaPoint(run.Terrain,x,z+2),new MesaPoint(run.Terrain,x+2,z),cliffs);
                MesaMeshTriangle(new MesaPoint(run.Terrain,x+2,z),new MesaPoint(run.Terrain,x,z+2),new MesaPoint(run.Terrain,x+2,z+2),cliffs);
            }
        }
        void MesaMeshTriangle(MesaPoint a,MesaPoint b,MesaPoint c,bool cliffs)
        {
            bool cut;int count=MesaClipTriangle(a,b,c,out cut);
            if(!cliffs && count>=3)
            {
                SetColor(MesaSunlight(0,1,0));
                for(int i=1;i<count-1;i++) { MesaTopVertex(mesaClip[0]);MesaTopVertex(mesaClip[i]);MesaTopVertex(mesaClip[i+1]); }
            }
            if(cliffs && cut)
            {
                MesaPoint p=mesaCutA,q=mesaCutB;
                bool alongX=Math.Abs(p.X-q.X)>Math.Abs(p.Z-q.Z);
                float pu=(alongX?p.X:p.Z)/12,qu=(alongX?q.X:q.Z)/12,py=Terrain.MesaTop(p.X,p.Z),qy=Terrain.MesaTop(q.X,q.Z);
                float nx=q.Z-p.Z,nz=p.X-q.X,len=M.Max(0.001f,M.Hypot(nx,nz));
                if(run.Terrain.MesaClearance((p.X+q.X)*0.5f+nx/len,(p.Z+q.Z)*0.5f+nz/len)>0){nx=-nx;nz=-nz;}
                SetColor(MesaSunlight(nx/len,0,nz/len));
                Gl.TexCoord(pu,0);Gl.Vertex(p.X,-72,p.Z);Gl.TexCoord(qu,0);Gl.Vertex(q.X,-72,q.Z);Gl.TexCoord(qu,(qy+72)/22);Gl.Vertex(q.X,qy,q.Z);
                Gl.TexCoord(pu,0);Gl.Vertex(p.X,-72,p.Z);Gl.TexCoord(qu,(qy+72)/22);Gl.Vertex(q.X,qy,q.Z);Gl.TexCoord(pu,(py+72)/22);Gl.Vertex(p.X,py,p.Z);
            }
        }
        static void MesaTopVertex(MesaPoint p)
        {
            Gl.TexCoord(p.X/7.75f,p.Z/7.75f);Gl.Vertex(p.X,Terrain.MesaTop(p.X,p.Z),p.Z);
        }
        void MesaSolids(Terrain t)
        {
            MesaMesh(true);
            foreach(Collider c in t.Colliders) MesaButte(c.X,c.Z,c.R,c.Base,c.Top,c.Scenery?0.88f:1);
        }
        void BuildMesaCaps(Terrain t)
        {
            mesaCapList=Gl.GenLists(1);Gl.NewList(mesaCapList,Gl.COMPILE);Gl.Begin(Gl.TRIANGLES);
            foreach(Collider c in t.Colliders)
            {
                SetColor(MesaSunlight(0,1,0));
                for(int i=0;i<12;i++)
                {
                    float a=i*M.Tau/12,b=(i+1)*M.Tau/12;
                    MesaCapVertex(c.X,c.Top,c.Z);MesaCapVertex(c.X+M.Cos(a)*c.R,c.Top,c.Z+M.Sin(a)*c.R);MesaCapVertex(c.X+M.Cos(b)*c.R,c.Top,c.Z+M.Sin(b)*c.R);
                }
            }
            // A far-away canyon floor establishes the vertical scale beneath the isolated mesas.
            SetColor(new Col(0.64f,0.43f,0.47f));
            MossQuad(-180,-72.2f,-180,180,-72.2f,-180,180,-72.2f,180,-180,-72.2f,180,20,20);
            Gl.End();Gl.EndList();
        }
        static void MesaCapVertex(float x,float y,float z)
        {
            Gl.TexCoord(x/7.75f,z/7.75f);Gl.Vertex(x,y,z);
        }
        static void MesaButte(float x,float z,float radius,float bottom,float top,float light)
        {
            for(int i=0;i<12;i++)
            {
                float a=i*M.Tau/12,b=(i+1)*M.Tau/12,ax=x+M.Cos(a)*radius,az=z+M.Sin(a)*radius,bx=x+M.Cos(b)*radius,bz=z+M.Sin(b)*radius;
                SetColor(MesaSunlight(M.Cos((a+b)*0.5f),0,M.Sin((a+b)*0.5f)).Mul(light));
                bool alongX=Math.Abs(ax-bx)>Math.Abs(az-bz);float pu=(alongX?ax:az)/12,qu=(alongX?bx:bz)/12,v0=(bottom+72)/22,v1=(top+72)/22;
                Gl.TexCoord(pu,v0);Gl.Vertex(ax,bottom,az);Gl.TexCoord(qu,v0);Gl.Vertex(bx,bottom,bz);Gl.TexCoord(qu,v1);Gl.Vertex(bx,top,bz);
                Gl.TexCoord(pu,v0);Gl.Vertex(ax,bottom,az);Gl.TexCoord(qu,v1);Gl.Vertex(bx,top,bz);Gl.TexCoord(pu,v1);Gl.Vertex(ax,top,az);
            }
        }
        void DrawMesaProps()
        {
            Terrain t=run.Terrain;if(!t.IsMesa)return;
            float px,pz;ScenePoint(out px,out pz);
            foreach(Batch b in mesaProps)b.Reset();int n=0;
            foreach(Prop p in t.Props)
            {
                int index=n++;if(M.Hypot(p.X-px,p.Z-pz)>70 || M.Hypot(p.X-px,p.Z-pz)<2.5f)continue;
                int type=index%9==0?1:index%4==0?5:index%3==0?3:0;
                float size=1.5f+p.S*2;
                Billboard(mesaProps[type],p.X,Terrain.MesaTop(p.X,p.Z)-0.05f,p.Z,size,size,-1,0,0,false,1,0.8f,0.73f,1);
            }
            foreach(Collider c in t.Colliders)
                if(c.Tall && !c.Scenery && !BlocksView(c.X,c.Z,c.R*2))Billboard(mesaProps[2],c.X,c.Base-0.05f,c.Z,c.R*3,c.Top-c.Base+1,-1,0,0,false,1,0.8f,0.73f,1);
            // A landmark on an outlying mesa, offset from its causeway and pitfall.
            if(t.LayoutVersion>0)foreach(LayoutMark mark in t.Marks)if(!BlocksView(mark.X,mark.Z,8))Billboard(mesaProps[mark.Kind],mark.X,Terrain.MesaTop(mark.X,mark.Z)-0.1f,mark.Z,mark.W,mark.H,-1,0,0,false,1,0.8f,0.73f,1);
            if(t.LayoutVersion==0 && !BlocksView(67,-13,8))Billboard(mesaProps[4],67,Terrain.MesaTop(67,-13)-0.1f,-13,13,11,-1,0,0,false,1,0.8f,0.73f,1);
            for(int i=0;i<6;i++){Gl.BindTexture(Gl.TEXTURE_2D,mesaArt[i]);mesaProps[i].Draw();}
        }
    }
}
