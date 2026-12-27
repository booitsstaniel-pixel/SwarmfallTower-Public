using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;

namespace Swarmfall
{
    // Reproducible real-renderer views of preparation, a mixed wave and the cleared gate.
    sealed class ArenaReviewScript : IFrameScript
    {
        readonly Run run;
        readonly string dir;
        int frame;

        public ArenaReviewScript(Run run, string dir)
        {
            this.run = run;
            this.dir = dir;
            Directory.CreateDirectory(dir);
        }

        public bool BeforeFrame()
        {
            if (frame == 0)
            {
                run.Mode = GameMode.ArenaRush;
                run.StartInBiome(Data.Partners[0], 0);
                run.GodMode = true;
            }
            if (frame % 30 == 0)
            {
                int scene = frame / 30;
                if (scene == 6) return true;
                run.LoadZone(scene < 4 ? scene + 1 : 5, 76543u);
                run.CamYaw = 0;
                run.CamPitch = 0.48f;
                if (scene >= 4)
                {
                    run.Director.SummonGuardian(true);
                    if (scene == 5)
                    {
                        while (run.Director.BossIndex() >= 0)
                            run.DamageEnemy(run.Director.BossIndex(), 1e9f, null, default(HitOpts));
                        run.PendingLevels = 0;
                        run.Player.Z = 9;
                        run.CamTz = 9;
                    }
                }
            }
            frame++;
            return false;
        }

        public void AfterFrame(int w, int h)
        {
            if (frame % 30 == 24)
                using (Bitmap b = ScreenGrab.Screen(w,h))
                    b.Save(Path.Combine(dir,"arena-" + (frame / 30) + ".png"), ImageFormat.Png);
        }
    }

    sealed class GenerationReviewScript : IFrameScript
    {
        readonly Run run;readonly string dir;int frame,index;
        public GenerationReviewScript(Run run,string dir){this.run=run;this.dir=dir;Directory.CreateDirectory(dir);}
        public bool BeforeFrame()
        {
            if(frame%12==0)
            {
                index=frame/12;if(index>=12)return true;
                run.StartInBiome(Data.Partners[0],index/3);run.LoadZone(1,(uint)(7919*(index%3+1)+4000000001u));
                run.State=GameState.Choice;run.Hud.Hidden=true;run.Input.Clear();run.Enemies.Clear();run.Encounters.Items.Clear();
                Terrain t=run.Terrain;Player p=run.Player;
                float x=index%3==0?0:t.Rooms[1].X,z=index%3==0?0:t.Rooms[1].Z;t.PushOut(ref x,ref z,p.Radius);
                p.X=x;p.Z=z;p.Y=t.HeightAt(x,z);p.Grounded=true;p.Vx=p.Vy=p.Vz=0;
                run.CamTx=x;run.CamTz=z;run.CamTy=p.Y;run.CamYaw=0.5f;run.CamPitch=0.55f;
                using(Bitmap map=new Bitmap(440,440))
                {
                    for(int j=0;j<440;j++)for(int i=0;i<440;i++)
                    {
                        float wx=(i-220)*0.5f,wz=(j-220)*0.5f;
                        Color c=t.ValidPlacement(wx,wz,0.5f)?Color.FromArgb(100,127,109):Color.FromArgb(28,34,44);
                        if(t.IsValley && t.InValleyWater(wx,wz))c=Color.FromArgb(70,100,130);
                        if(t.OnIce(wx,wz))c=Color.LightBlue;
                        if(t.GroundSpeed(wx,wz)<1)c=Color.SandyBrown;
                        map.SetPixel(i,j,c);
                    }
                    using(Graphics g=Graphics.FromImage(map)){g.FillEllipse(Brushes.White,216,216,8,8);g.DrawString(t.Biome.Name+" / "+t.LayoutMood,SystemFonts.DefaultFont,Brushes.White,4,4);}
                    map.Save(Path.Combine(dir,"layout-"+index+".png"),ImageFormat.Png);
                }
            }
            frame++;return false;
        }
        public void AfterFrame(int w,int h)
        {
            if(frame%12==10)using(Bitmap b=ScreenGrab.Screen(w,h))b.Save(Path.Combine(dir,"world-"+index+".png"),ImageFormat.Png);
        }
    }
}
