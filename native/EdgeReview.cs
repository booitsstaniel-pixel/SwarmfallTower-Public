using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;

namespace Swarmfall
{
    sealed class EdgeReviewScript : IFrameScript
    {
        readonly Run run;readonly string dir;int frame;
        public EdgeReviewScript(Run run,string dir){this.run=run;this.dir=dir;Directory.CreateDirectory(dir);}
        public bool BeforeFrame()
        {
            if(frame++==0)
            {
                for(int biome=0;biome<3;biome++)
                {
                    Start(biome);Terrain t=run.Terrain;t.Colliders.Clear();
                    for(int angle=0;angle<3;angle++)
                    {
                        float a=angle*M.Pi/4;Player p=run.Player;
                        p.X=M.Cos(a)*(t.BoundaryStart-8);p.Z=M.Sin(a)*(t.BoundaryStart-8);p.Y=t.HeightAt(p.X,p.Z);
                        p.Vx=p.Vy=p.Vz=0;p.Grounded=true;run.CamYaw=-a;run.Input.Clear();run.Input.Press(GameButton.D);
                        for(int i=0;i<600;i++){p.Update(1/60f);run.Input.EndFrame();}
                        if(M.Hypot(p.X,p.Z)>t.BoundaryStart+13)throw new Exception("Player walked up the rim in "+t.Biome.Name);
                        if(p.Y<t.HeightAt(p.X,p.Z)-0.6f)throw new Exception("Player penetrated visible rim");
                    }
                }
                Start(3);Player actor=run.Player;Terrain mesa=run.Terrain;Collider pillar=mesa.Colliders.Find(c=>c.Scenery);
                actor.X=pillar.X;actor.Z=pillar.Z;actor.Y=pillar.Top+14;actor.Vx=actor.Vy=actor.Vz=0;actor.Grounded=false;
                run.Input.Clear();for(int i=0;i<150;i++)actor.Update(1/60f);
                if(!actor.Grounded || Math.Abs(actor.Y-pillar.Top)>0.01f || M.Hypot(actor.X-pillar.X,actor.Z-pillar.Z)>0.1f)throw new Exception("Player cannot land/stay on distant pillar");
                float hp=actor.Hp;actor.X=0;actor.Z=40;actor.Y=-19;actor.Grounded=false;actor.Update(1/60f);
                if(M.Hypot(actor.X-pillar.X,actor.Z-pillar.Z)>0.1f || Math.Abs(actor.Y-pillar.Top)>0.01f || Math.Abs(actor.Hp-(hp-actor.Stats.MaxHp*0.15f))>0.01f)throw new Exception("Pillar recovery anchor failed");
                File.WriteAllText(Path.Combine(dir,"checks.txt"),"PASS: actual player walks against three visible curved stage rims at three angles; actual landing/standing on a distant pillar and returning there after a penalized fall.");
                Start(0);RimPose();
            }
            if(frame==11){Start(1);RimPose();}
            if(frame==22){Start(2);RimPose();}
            if(frame==33)
            {
                Start(3);Collider c=run.Terrain.Colliders.Find(o=>o.Scenery);Player p=run.Player;
                p.X=c.X;p.Z=c.Z;p.Y=c.Top;p.Grounded=true;run.CamTx=p.X;run.CamTz=p.Z;run.CamTy=p.Y;run.CamYaw=1.2f;run.CamPitch=0.4f;
            }
            return frame>44;
        }
        void Start(int biome)
        {
            run.StartInBiome(Data.Partners[0],biome);run.State=GameState.Choice;run.Hud.Hidden=true;run.Enemies.Clear();run.Encounters.Items.Clear();run.Input.Clear();
        }
        void RimPose()
        {
            Player p=run.Player;p.X=run.Terrain.BoundaryStart-5;p.Z=0;p.Y=run.Terrain.HeightAt(p.X,p.Z);p.Vx=p.Vy=p.Vz=0;p.Grounded=true;
            run.CamTx=p.X;run.CamTz=p.Z;run.CamTy=p.Y;run.CamYaw=-M.Pi/2;run.CamPitch=0.2f;
        }
        public void AfterFrame(int w,int h)
        {
            string file=frame==9?"crystal-caves-rim.png":frame==20?"moss-vault-rim.png":frame==31?"drowned-valley-rim.png":frame==42?"arid-mesas-pillar-top.png":null;
            if(file!=null)using(Bitmap b=ScreenGrab.Screen(w,h))b.Save(Path.Combine(dir,file),ImageFormat.Png);
        }
    }
}
