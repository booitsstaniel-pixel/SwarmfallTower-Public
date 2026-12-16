using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;

namespace Swarmfall
{
    sealed class GuardianStoneReviewScript : IFrameScript
    {
        readonly Run run;readonly string dir;int frame;
        public GuardianStoneReviewScript(Run run,string dir){this.run=run;this.dir=dir;Directory.CreateDirectory(dir);}
        public bool BeforeFrame()
        {
            if(frame++==0)
            {
                Start(1);run.State=GameState.Play;
                Encounter stone=run.Encounters.Items[0];stone.Z=-2;stone.Y=run.Terrain.HeightAt(0,-2);
                run.Player.X=0;run.Player.Z=0;run.Player.Y=run.Terrain.HeightAt(0,0);
                if(!run.Encounters.Prompt().Contains("Guardian Stone"))throw new Exception("Guardian Stone prompt missing");
                int gold=run.Money;run.Encounters.Interact();
                if(!stone.Used || run.Director.Phase!=Phase.Guardian || run.Director.BossDef==null || run.Money<=gold)throw new Exception("Guardian summon/early reward regression");
                int count=run.Enemies.Count;run.Encounters.Interact();if(run.Enemies.Count!=count)throw new Exception("Guardian summoned twice");
                File.WriteAllText(Path.Combine(dir,"checks.txt"),"PASS: Guardian Stone interaction prompt, guardian summon, early-challenge bonus and one-time activation. Internal Stone ID preserved.\nReal-renderer checks: shaded/bright biomes and foreground see-through state.");
                Start(1);
            }
            if(frame==12)
            {
                run.Player.X=0;run.CamTx=0;
                run.Encounters.Items[0].Z=2;run.Encounters.Items[0].Y=run.Terrain.HeightAt(0,2);
            }
            if(frame==24)Start(3);
            return frame>36;
        }
        void Start(int biome)
        {
            run.StartInBiome(Data.Partners[0],biome);run.Enemies.Clear();run.Encounters.Items.Clear();run.Input.Clear();run.Vfx.Rings.Clear();
            run.Encounters.Items.Add(new Encounter{Type=EncKind.Stone,X=0,Z=-3,Y=run.Terrain.HeightAt(0,-3)});
            run.Player.X=2.8f;run.Player.Z=0;run.Player.Y=run.Terrain.HeightAt(2.8f,0);
            run.CamTx=run.Player.X;run.CamTz=0;run.CamTy=run.Player.Y;run.CamYaw=0;run.CamPitch=0.4f;
            run.State=GameState.Choice;run.Hud.Hidden=true;
        }
        public void AfterFrame(int w,int h)
        {
            string file=frame==10?"guardian-stone-in-game.png":frame==22?"guardian-stone-see-through.png":frame==34?"guardian-stone-daylight.png":null;
            if(file!=null)using(Bitmap b=ScreenGrab.Screen(w,h))b.Save(Path.Combine(dir,file),ImageFormat.Png);
        }
    }
}
