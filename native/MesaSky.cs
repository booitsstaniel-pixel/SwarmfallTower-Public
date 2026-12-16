using System;

namespace Swarmfall
{
    sealed partial class Renderer
    {
        uint mesaSkyTexture,mesaSkyList;
        readonly float[] mesaSkyView=new float[16];
        static Col MesaSunlight(float nx,float ny,float nz)
        {
            float facing=M.Clamp(-nz*0.92f+ny*0.4f-nx*0.15f,-1,1);
            return new Col(0.57f,0.42f,0.59f).Lerp(new Col(1,0.83f,0.65f),0.5f+facing*0.5f);
        }
        void LoadMesaSky()
        {
            mesaSkyTexture=LoadWorldTexture("mesaSky",false);
            mesaSkyList=Gl.GenLists(1);Gl.NewList(mesaSkyList,Gl.COMPILE);Gl.Begin(Gl.TRIANGLES);Gl.Color4(1,1,1,1);
            for(int row=0;row<32;row++)for(int col=0;col<128;col++)
            {
                float u0=col/128f,u1=(col+1)/128f,v0=row/32f,v1=(row+1)/32f;
                MesaSkyVertex(u0,v0);MesaSkyVertex(u1,v0);MesaSkyVertex(u1,v1);
                MesaSkyVertex(u0,v0);MesaSkyVertex(u1,v1);MesaSkyVertex(u0,v1);
            }
            Gl.End();Gl.EndList();
        }
        static void MesaSkyVertex(float u,float v)
        {
            float lon=u*M.Tau,lat=(0.5f-v)*M.Pi,r=M.Cos(lat)*200;
            Gl.TexCoord(u,v);Gl.Vertex(M.Cos(lon)*r,M.Sin(lat)*200,M.Sin(lon)*r);
        }
        void ReleaseMesaSky()
        {
            if(mesaSkyTexture!=0)Gl.DeleteTextures(1,ref mesaSkyTexture);
            if(mesaSkyList!=0)Gl.DeleteLists(mesaSkyList,1);mesaSkyTexture=mesaSkyList=0;
        }
        void DrawMesaSky()
        {
            if(!run.Terrain.IsMesa || mesaSkyTexture==0)return;
            Array.Copy(view,mesaSkyView,16);mesaSkyView[12]=mesaSkyView[13]=mesaSkyView[14]=0;
            Gl.Disable(Gl.DEPTH_TEST);Gl.DepthMask(0);Gl.Disable(Gl.FOG);Gl.Disable(Gl.BLEND);Gl.Disable(Gl.ALPHA_TEST);
            Gl.Enable(Gl.TEXTURE_2D);Gl.BindTexture(Gl.TEXTURE_2D,mesaSkyTexture);
            Gl.MatrixMode(Gl.MODELVIEW);Gl.LoadMatrix(mesaSkyView);Gl.CallList(mesaSkyList);Gl.LoadMatrix(view);
            Gl.DepthMask(1);Gl.Enable(Gl.DEPTH_TEST);
        }
    }
}
