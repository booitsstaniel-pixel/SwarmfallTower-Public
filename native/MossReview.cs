using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;

namespace Swarmfall
{
    // Real-renderer review, isolated profile, no player-save writes.
    sealed class MossReviewScript : IFrameScript
    {
        readonly Run run;
        readonly string dir;
        int frame;
        public MossReviewScript(Run run,string dir) { this.run=run;this.dir=dir;Directory.CreateDirectory(dir); }
        public bool BeforeFrame()
        {
            if(frame++==0)
            {
                run.StartInBiome(Data.Partners[0],1);
                Terrain t=run.Terrain;
                if(!t.IsMoss || t.Sand.Count<1 || t.GroundSpeed(0,0)!=1) throw new Exception("Moss spawn/hazard check failed");
                foreach(Quicksand q in t.Sand)
                {
                    if(t.GroundSpeed(q.X,q.Z)!=0.48f) throw new Exception("Quicksand center does not slow");
                    if(t.Colliders.Exists(c=>M.Hypot(c.X-q.X,c.Z-q.Z)<c.R+q.Radius)) throw new Exception("Blocked quicksand");
                }
                foreach(Biome b in Data.Biomes) if(b.Name!="Moss Vault" && new Terrain(123,b).Sand.Count!=0) throw new Exception("Other biome gained sand");
                run.Enemies.Clear();run.Encounters.Items.Clear();run.Hud.Hidden=true;run.State=GameState.Choice;
                run.CamYaw=0;run.CamPitch=0.65f;
                // Exercise actual grounded movement, airborne movement and immediate recovery.
                Quicksand test=t.Sand[0];Player p=run.Player;
                float groundStep=Step(p,test.X,test.Z,true),dryStep=Step(p,0,0,true),airStep=Step(p,test.X,test.Z,false);
                if(Math.Abs(groundStep/dryStep-0.48f)>0.03f || airStep<dryStep*0.9f) throw new Exception("Quicksand movement regression");
                p.X=p.Z=0;p.Y=t.HeightAt(0,0);p.Vx=p.Vy=p.Vz=0;p.Grounded=true;run.Input.Clear();
                run.CamTx=run.CamTz=0;run.CamTy=p.Y;
                File.WriteAllText(Path.Combine(dir,"checks.txt"),"PASS: safe spawn, reachable slow zones, centers slow, other biomes unchanged; actual grounded movement ratio "+(groundStep/dryStep)+", air unaffected. Sand zones: "+t.Sand.Count);
            }
            if(frame==10) { run.Player.X=9;run.Player.Z=-6;run.Player.Y=run.Terrain.HeightAt(9,-6);run.CamTx=9;run.CamTz=-6;run.CamTy=run.Player.Y; }
            if(frame==21) { run.Player.X=0;run.Player.Z=-19;run.Player.Y=run.Terrain.HeightAt(0,-19);run.CamTx=0;run.CamTz=-19;run.CamTy=run.Player.Y;run.CamPitch=0.3f; }
            return frame>30;
        }
        float Step(Player p,float x,float z,bool grounded)
        {
            run.Input.Clear();run.Input.Press(GameButton.D);
            p.X=x;p.Z=z;p.Y=run.Terrain.HeightAt(x,z)+(grounded?0:4);p.Vx=p.Stats.Speed;p.Vz=p.Vy=0;p.Grounded=grounded;p.Diving=false;
            p.Update(1/60f);return p.X-x;
        }
        public void AfterFrame(int w,int h)
        {
            if(frame==8 || frame==19) using(Bitmap b=ScreenGrab.Screen(w,h)) b.Save(Path.Combine(dir,frame==8?"moss-vault-start.png":"moss-vault-quicksand.png"),ImageFormat.Png);
            if(frame==29) using(Bitmap b=ScreenGrab.Screen(w,h)) b.Save(Path.Combine(dir,"moss-vault-ruins.png"),ImageFormat.Png);
        }
    }
}
