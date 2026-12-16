using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;

namespace Swarmfall
{
    sealed class PortalReviewScript : IFrameScript
    {
        readonly Run run;readonly string dir;int frame;
        public PortalReviewScript(Run run,string dir){this.run=run;this.dir=dir;Directory.CreateDirectory(dir);}
        public bool BeforeFrame()
        {
            if(frame++==0)
            {
                run.StartInBiome(Data.Partners[0],1);run.Encounters.Items.Clear();run.Enemies.Clear();
                run.Pickups.SpawnPortal(1,0);int zone=run.Zone;run.Input.Press(GameButton.E);run.Frame(1/60f);run.Input.Clear();
                if(run.Zone!=zone+1 || run.Pickups.HasPortal)throw new Exception("Portal travel/zone cleanup regression");
                File.WriteAllText(Path.Combine(dir,"checks.txt"),"PASS: portal interaction advances exactly one zone and clears the previous exit.\nReal-renderer captures cover pulse phases, foreground visibility and a bright biome.");
                Start(1);
            }
            run.Pickups.PortalT=frame*0.09f;
            if(frame==35)
            {
                run.Player.X=0;run.CamTx=0;
                run.Pickups.PortalZ=2;run.Pickups.PortalY=run.Terrain.HeightAt(0,2);
            }
            if(frame==47)Start(3);
            return frame>59;
        }
        void Start(int biome)
        {
            run.StartInBiome(Data.Partners[0],biome);run.Enemies.Clear();run.Encounters.Items.Clear();run.Input.Clear();run.Vfx.Rings.Clear();
            run.Pickups.SpawnPortal(0,-3);
            run.Player.X=2.8f;run.Player.Z=0;run.Player.Y=run.Terrain.HeightAt(2.8f,0);
            run.CamTx=run.Player.X;run.CamTz=0;run.CamTy=run.Player.Y;run.CamYaw=0;run.CamPitch=0.4f;
            run.State=GameState.Choice;run.Hud.Hidden=true;
        }
        public void AfterFrame(int w,int h)
        {
            string file=frame==10?"portal-in-game.png":frame==18?"portal-pulse-2.png":frame==26?"portal-pulse-3.png":frame==33?"portal-pulse-4.png":frame==45?"portal-see-through.png":frame==57?"portal-bright-biome.png":null;
            if(file!=null)using(Bitmap b=ScreenGrab.Screen(w,h))b.Save(Path.Combine(dir,file),ImageFormat.Png);
        }
    }
}
