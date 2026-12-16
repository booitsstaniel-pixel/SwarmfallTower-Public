using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;

namespace Swarmfall
{
    sealed class MesaReviewScript : IFrameScript
    {
        readonly Run run;readonly string dir;int frame;
        public MesaReviewScript(Run run,string dir){this.run=run;this.dir=dir;Directory.CreateDirectory(dir);}
        public bool BeforeFrame()
        {
            if(frame++==0)
            {
                run.StartInBiome(Data.Partners[0],3);run.LoadZone(1,211,0);Terrain t=run.Terrain;
                if(!t.IsMesa || t.HeightAt(0,0)<-2)throw new Exception("Arid Mesas spawn regression");
                foreach(Encounter e in run.Encounters.Items)if(t.HeightAt(e.X,e.Z)<-2)throw new Exception("Encounter in canyon");
                run.State=GameState.Choice;run.Hud.Hidden=true;run.Encounters.Items.Clear();run.Enemies.Clear();run.Input.Clear();
                Position(0,0,0.4f,0.45f);Player p=run.Player;
                p.Iframes=0;p.Update(1/60f);float hp=p.Hp;
                FallAt(0,40);
                if(Math.Abs(p.Hp-(hp-p.Stats.MaxHp*0.15f))>0.01f || M.Hypot(p.X,p.Z)>0.1f)throw new Exception("Cliff recovery/penalty failed");
                float after=p.Hp;p.Update(1/60f);if(p.Hp!=after)throw new Exception("Repeated fall penalty after recovery");
                FallAt(t.MesaPits[0].X,t.MesaPits[0].Z);
                if(Math.Abs(p.Hp-(after-p.Stats.MaxHp*0.15f))>0.01f || p.Y < -2)throw new Exception("Pitfall recovery failed");
                Position(68,0,0,0.4f);p.Update(1/60f);float safeX=p.X,safeZ=p.Z;
                FallAt(0,40);
                if(M.Hypot(p.X-safeX,p.Z-safeZ)>0.1f)throw new Exception("Fall did not return to last visited mesa");
                float x=68,z=0,tx=-68,tz=0;t.PushOut(ref x,ref z,0.6f);t.PushOut(ref tx,ref tz,0.6f);
                int steps=0;
                while(M.Hypot(x-tx,z-tz)>2 && steps++<2400)
                {
                    float wx,wz;t.MesaRoute(x,z,tx,tz,out wx,out wz);
                    float dx=wx-x,dz=wz-z,len=M.Max(0.001f,M.Hypot(dx,dz));
                    x+=dx/len*0.2f;z+=dz/len*0.2f;t.PushOut(ref x,ref z,0.6f);
                    if(t.HeightAt(x,z)<-2)throw new Exception("Ground route entered canyon");
                }
                if(steps>=2400)throw new Exception("Ground route stuck between mesas");
                File.WriteAllText(Path.Combine(dir,"checks.txt"),"PASS: safe spawn and encounters, real cliff fall, real pitfall, 15% maximum HP once per fall, safe recovery, cross-mesa ground navigation ("+steps+" steps).\nMusic: "+t.Biome.Music);
                Position(0,0,0.4f,0.45f);p.Hp=p.Stats.MaxHp;p.FlashT=0;p.Iframes=0;
            }
            if(frame==11)Position(0,28,M.Pi,0.32f);
            if(frame==22)Position(36,0,-M.Pi/2,0.32f);
            if(frame==33)Position(-15,-5,0,0.6f);
            return frame>44;
        }
        void FallAt(float x,float z)
        {
            Player p=run.Player;p.X=x;p.Z=z;p.Y=0;p.Vx=p.Vy=p.Vz=0;p.Grounded=false;p.Diving=false;
            for(int i=0;i<160;i++){p.Update(1/60f);if(p.Grounded && p.Y>-2)return;}
            throw new Exception("Fall did not recover");
        }
        void Position(float x,float z,float yaw,float pitch)
        {
            Player p=run.Player;run.Terrain.PushOut(ref x,ref z,p.Radius);p.X=x;p.Z=z;p.Y=run.Terrain.HeightAt(x,z);
            p.Vx=p.Vy=p.Vz=0;p.Grounded=true;p.Diving=false;run.CamTx=x;run.CamTz=z;run.CamTy=p.Y;run.CamYaw=yaw;run.CamPitch=pitch;
        }
        public void AfterFrame(int w,int h)
        {
            string file=frame==9?"arid-mesas-start.png":frame==20?"arid-mesas-cliffs.png":frame==31?"arid-mesas-causeway.png":frame==42?"arid-mesas-pitfall.png":null;
            if(file!=null)using(Bitmap b=ScreenGrab.Screen(w,h))b.Save(Path.Combine(dir,file),ImageFormat.Png);
        }
    }
}
