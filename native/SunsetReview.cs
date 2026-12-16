using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
namespace Swarmfall
{
    sealed class SunsetReviewScript : IFrameScript
    {
        readonly Run run;readonly string dir;int frame;
        public SunsetReviewScript(Run run,string dir){this.run=run;this.dir=dir;Directory.CreateDirectory(dir);}
        public bool BeforeFrame()
        {
            if(frame++==0){Start(3);Pose(0,-28,0.25f,0.4f);}
            if(frame==11)Pose(36,0,-M.Pi/2,0.2f);
            if(frame==22)
            {
                Collider c=run.Terrain.Colliders.FindAll(o=>o.Scenery)[9];float a=(float)Math.Atan2(c.Z,c.X);
                Pose(c.X+M.Cos(a)*(c.R-2),c.Z+M.Sin(a)*(c.R-2),-a-M.Pi/2,0.48f,c.Top);
            }
            if(frame==33){Start(2);Pose(run.Terrain.BoundaryStart-5,0,-M.Pi/2,0.12f);}
            return frame>44;
        }
        void Start(int biome)
        {
            run.StartInBiome(Data.Partners[0],biome);run.State=GameState.Choice;run.Hud.Hidden=true;run.Enemies.Clear();run.Encounters.Items.Clear();run.Input.Clear();
        }
        void Pose(float x,float z,float yaw,float pitch,float height=float.NaN)
        {
            Player p=run.Player;p.X=x;p.Z=z;p.Y=float.IsNaN(height)?run.Terrain.HeightAt(x,z):height;p.Grounded=true;p.Vx=p.Vy=p.Vz=0;
            run.CamTx=x;run.CamTz=z;run.CamTy=p.Y;run.CamYaw=yaw;run.CamPitch=pitch;
        }
        public void AfterFrame(int w,int h)
        {
            string file=frame==9?"arid-mesas-setting-sun.png":frame==20?"arid-mesas-sunset-east.png":frame==31?"arid-mesas-sunset-pillar.png":frame==42?"drowned-valley-lowered-rim.png":null;
            if(file!=null)using(Bitmap b=ScreenGrab.Screen(w,h))b.Save(Path.Combine(dir,file),ImageFormat.Png);
        }
    }
}
