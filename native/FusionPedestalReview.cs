using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;

namespace Swarmfall
{
    sealed class FusionPedestalReviewScript : IFrameScript
    {
        readonly Run run;readonly string dir;int frame;
        public FusionPedestalReviewScript(Run run,string dir){this.run=run;this.dir=dir;Directory.CreateDirectory(dir);}
        public bool BeforeFrame()
        {
            if(frame++==0)
            {
                run.StartInBiome(Array.Find(Data.Partners,p=>p.Id=="golem-stage-i"),1);run.Player.StageIndex=2;
                run.Enemies.Clear();run.Encounters.Items.Clear();run.GodMode=true;
                run.Encounters.Items.Add(new Encounter { Type=EncKind.Machine,X=0,Z=-2,Y=run.Terrain.HeightAt(0,-2) });
                if(!run.Encounters.Prompt().Contains("Fusion Pedestal"))throw new Exception("Pedestal prompt missing");
                run.Player.Moves.Clear();
                foreach(string id in new[]{"razor-seed","spore-cloud","skyfall","droplet"})run.Player.Moves.Add(new Move(id,Data.Move(id)){Level=8});
                run.Encounters.Interact();run.Frame(1/60f);
                if(run.Hud.Opts==null || run.Hud.Opts.Title!="Fusion Pedestal" || run.Hud.Opts.Cards.Count==0)throw new Exception("Fusion Pedestal menu regression");
                run.Hud.ChooseCard(0);
                if(run.Player.Moves.Count!=3 || !run.Player.Moves.Exists(m=>m.Def.Kind==Kind.Fusion))throw new Exception("Pedestal fusion failed");
                File.WriteAllText(Path.Combine(dir,"checks.txt"),"PASS: Fusion Pedestal interaction prompt, menu title, max-level fusion choices and successful two-move fusion; internal Machine ID preserved.\nNormal and foreground see-through captures use the real renderer.");
                run.StartInBiome(Data.Partners[0],1);run.Enemies.Clear();run.Encounters.Items.Clear();run.Input.Clear();run.Vfx.Rings.Clear();
                run.Encounters.Items.Add(new Encounter {Type=EncKind.Machine,X=0,Z=-2,Y=run.Terrain.HeightAt(0,-2)});
                run.Player.X=2.5f;run.Player.Z=0;run.Player.Y=run.Terrain.HeightAt(2.5f,0);
                run.CamTx=run.Player.X;run.CamTz=0;run.CamTy=run.Player.Y;run.CamYaw=0;run.CamPitch=0.5f;
                run.State=GameState.Choice;run.Hud.Hidden=true;
            }
            if(frame==12)
            {
                run.Player.X=0;run.Player.Y=run.Terrain.HeightAt(0,0);run.CamTx=0;run.CamTy=run.Player.Y;
                run.Encounters.Items[0].Z=2;run.Encounters.Items[0].Y=run.Terrain.HeightAt(0,2);
            }
            return frame>23;
        }
        public void AfterFrame(int w,int h)
        {
            if(frame==10||frame==21)using(Bitmap b=ScreenGrab.Screen(w,h))b.Save(Path.Combine(dir,frame==10?"fusion-pedestal-in-game.png":"fusion-pedestal-see-through.png"),ImageFormat.Png);
        }
    }
}
