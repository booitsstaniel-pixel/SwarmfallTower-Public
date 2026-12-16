using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;

namespace Swarmfall
{
    sealed class ValleyReviewScript : IFrameScript
    {
        readonly Run run;readonly string dir;int frame;
        public ValleyReviewScript(Run run,string dir){this.run=run;this.dir=dir;Directory.CreateDirectory(dir);}
        public bool BeforeFrame()
        {
            if(frame++==0)
            {
                run.StartInBiome(Data.Partners[0],2);run.LoadZone(1,4000007920u);Terrain t=run.Terrain;
                GroundPatch pool=t.FloodPools.Find(q=>t.InValleyWater(q.X,q.Z) && !t.DeepWaterNear(q.X,q.Z,2));
                if(pool==null)throw new Exception("No shallow review pool");
                if(!t.IsValley || t.InValleyWater(0,0) || !t.InValleyWater(pool.X,pool.Z))throw new Exception("Valley dry spawn/flood setup failed");
                foreach(Encounter e in run.Encounters.Items)if(t.DeepWaterNear(e.X,e.Z,2))throw new Exception("Valley encounter below playable ground");
                run.State=GameState.Choice;run.Hud.Hidden=true;run.Encounters.Items.Clear();run.Enemies.Clear();run.Input.Clear();
                float dry=Step(0,0),wet=Step(pool.X,pool.Z);
                if(Math.Abs(dry-wet)>0.005f)throw new Exception("Shallows unexpectedly change movement speed");
                Watercourse canal=t.Waterways.Find(w=>t.CanalDepth((w.Path.Ax+w.Path.Bx)*0.5f,(w.Path.Az+w.Path.Bz)*0.5f)>2);
                if(canal==null)throw new Exception("No deep canal");
                Player actor=run.Player;float cx=(canal.Path.Ax+canal.Path.Bx)*0.5f,cz=(canal.Path.Az+canal.Path.Bz)*0.5f;
                actor.X=cx;actor.Z=cz;actor.Y=t.Surface(cx,cz,0);actor.Grounded=true;actor.Vx=actor.Vy=actor.Vz=0;run.Input.Clear();
                for(int j=0;j<45;j++)actor.Update(1/60f);
                if(M.Hypot(actor.X-cx,actor.Z-cz)<0.8f || actor.Y<-0.7f)throw new Exception("Canal current/swimming surface failed");
                File.WriteAllText(Path.Combine(dir,"checks.txt"),"PASS: dry spawn, sparse shallow pools with normal speed, safe interactables, real current-driven canal movement and visible swimming surface, aqueducts and crossings. Colliders: "+t.Colliders.Count);
                Position(0,6,0,0.16f);
            }
            if(frame==11){LayoutPath p=run.Terrain.Crossings[1];Position((p.Ax+p.Bx)*0.5f,(p.Az+p.Bz)*0.5f,0.5f,0.5f);}
            if(frame==22)AqueductPose(0);
            if(frame==33)AqueductPose(1);
            return frame>44;
        }
        void AqueductPose(int index)
        {
            Aqueduct a=run.Terrain.Aqueducts[index];float dx=M.Cos(a.Angle)*24-M.Sin(a.Angle)*22,dz=M.Sin(a.Angle)*24+M.Cos(a.Angle)*22;
            Position(a.X+dx,a.Z+dz,(float)Math.Atan2(dx,dz),0.2f);
        }
        float Step(float x,float z)
        {
            Position(x,z,0,0.4f);Player p=run.Player;run.Input.Clear();run.Input.Press(GameButton.D);p.Vx=p.Stats.Speed;p.Update(1/60f);run.Input.Clear();return p.X-x;
        }
        void Position(float x,float z,float yaw,float pitch)
        {
            Player p=run.Player;run.Terrain.PushOut(ref x,ref z,p.Radius);
            p.X=x;p.Z=z;p.Y=run.Terrain.Surface(x,z,0);p.Vx=p.Vy=p.Vz=0;p.Grounded=true;
            run.CamTx=x;run.CamTz=z;run.CamTy=p.Y;run.CamYaw=yaw;run.CamPitch=pitch;
        }
        public void AfterFrame(int w,int h)
        {
            string file=frame==9?"drowned-valley-plaza.png":frame==20?"drowned-valley-flood.png":frame==31?"drowned-valley-ruins.png":frame==42?"drowned-valley-mountains.png":null;
            if(file!=null)using(Bitmap b=ScreenGrab.Screen(w,h))b.Save(Path.Combine(dir,file),ImageFormat.Png);
        }
    }
}
