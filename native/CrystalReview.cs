using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;

namespace Swarmfall
{
    sealed class CrystalReviewScript : IFrameScript
    {
        readonly Run run;readonly string dir;int frame;
        public CrystalReviewScript(Run run,string dir) { this.run=run;this.dir=dir;Directory.CreateDirectory(dir); }
        public bool BeforeFrame()
        {
            if(frame++==0)
            {
                run.StartInBiome(Data.Partners[0],0);
                Terrain t=run.Terrain;
                if(!t.IsCrystal || t.OnIce(0,0) || t.Ice.Count<1) throw new Exception("Crystal Caves setup regression");
                run.Enemies.Clear();run.Encounters.Items.Clear();run.Hud.Hidden=true;run.State=GameState.Choice;
                run.CamYaw=0;run.CamPitch=0.5f;
                float rockAcceleration=Probe(0,0,0,true,true,60),iceAcceleration=Probe(t.Ice[0].X,t.Ice[0].Z,0,true,true,60);
                float rockGlide=Probe(0,0,8,true,false,20),iceGlide=Probe(t.Ice[0].X,t.Ice[0].Z,8,true,false,20);
                float dryAir=Probe(0,0,8,false,true,1),iceAir=Probe(t.Ice[0].X,t.Ice[0].Z,8,false,true,1);
                float recovery=Probe(0,0,13.2f,true,false,20);
                if(iceAcceleration<rockAcceleration*1.2f || iceGlide<rockGlide*4 || Math.Abs(dryAir-iceAir)>0.001f || recovery>0.2f)
                    throw new Exception("Ice traction/momentum/air regression");
                File.WriteAllText(Path.Combine(dir,"checks.txt"),"PASS: Crystal Caves/music name, safe spawn, faster icy movement, longer glide, normal air physics and dry-ground recovery.\nRock speed: "+rockAcceleration+", ice speed: "+iceAcceleration+", ice/rock residual glide: "+iceGlide+" / "+rockGlide+", dry recovery: "+recovery);
                Position(0,0);run.Input.Clear();
            }
            if(frame==11) { Position(7,-7);run.CamPitch=0.55f; }
            if(frame==22) { Position(0,-19);run.CamPitch=0.3f; }
            if(frame==33) { Position(59,10);run.CamPitch=0.22f;run.CamYaw=0.8f; }
            return frame>43;
        }
        void Position(float x,float z)
        {
            Player p=run.Player;run.Terrain.PushOut(ref x,ref z,p.Radius);
            p.X=x;p.Z=z;p.Y=run.Terrain.HeightAt(x,z);p.Vx=p.Vy=p.Vz=0;p.Grounded=true;p.Diving=false;
            run.CamTx=x;run.CamTz=z;run.CamTy=p.Y;
        }
        float Probe(float x,float z,float speed,bool grounded,bool moving,int steps)
        {
            Position(x,z);Player p=run.Player;p.Vx=speed;run.Input.Clear();if(moving)run.Input.Press(GameButton.D);
            for(int i=0;i<steps;i++)
            {
                // Hold position within one surface while measuring velocity integration.
                p.X=x;p.Z=z;p.Y=run.Terrain.HeightAt(x,z)+(grounded?0:4);p.Grounded=grounded;p.Vy=0;
                p.Update(1/60f);run.Input.EndFrame();
            }
            return p.Vx;
        }
        public void AfterFrame(int w,int h)
        {
            string file=frame==9?"crystal-caves-start.png":frame==20?"crystal-caves-ice.png":frame==31?"crystal-caves-mine.png":frame==42?"crystal-caves-vault.png":null;
            if(file!=null) using(Bitmap b=ScreenGrab.Screen(w,h)) b.Save(Path.Combine(dir,file),ImageFormat.Png);
        }
    }
}
