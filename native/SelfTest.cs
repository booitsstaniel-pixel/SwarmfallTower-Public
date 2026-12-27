using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Swarmfall
{
    // A simple player for automated testing: it walks to encounters, takes the first offer it can,
    // and never dodges on purpose. Real players should do better, so treat its results as a floor.
    sealed class Bot
    {
        readonly Run run;
        readonly bool adventurous;
        int frame, routeFrame;
        float routeX, routeZ, goalLastX, goalLastZ;
        Terrain routeTerrain;
        readonly HashSet<Encounter> visited = new HashSet<Encounter>();

        public Bot(Run run, bool adventurous)
        {
            this.run = run;
            this.adventurous = adventurous;
        }

        void Tap(GameButton k)
        {
            run.Input.Release(k);
            run.Input.Press(k);
        }

        public void Step()
        {
            frame++;
            Player p = run.Player;
            if (run.State == GameState.Choice)
            {
                Choice o = run.Hud.Opts;
                if (o.Tools)
                {
                    int level = o.Cards.FindIndex(c => c.Key.StartsWith("level:"));
                    run.Hud.ChooseCard(level >= 0 ? level : 0);
                    return;
                }
                int i = o.Cards.FindIndex(c => !c.Disabled);
                if (i >= 0) run.Hud.ChooseCard(i);
                else run.Hud.CloseButton();
                return;
            }
            if (run.State != GameState.Play) return;

            int ready = 0;
            foreach (Move m in p.Moves) if (m.Def.Kind != Kind.Fusion && m.Level >= Moves.FuseLevel) ready++;
            float goalX = 0, goalZ = 0;
            bool hasGoal = false;
            Encounter goalEnc = null;
            float wildX, wildZ;
            bool chaseWild = !run.Pickups.HasPortal && (run.Capture.State == CaptureState.Downed || (adventurous && run.Capture.State == CaptureState.Roaming));
            if (chaseWild && run.Capture.Locate(out wildX, out wildZ))
            {
                goalX = wildX;
                goalZ = wildZ;
                hasGoal = true;
                if (run.Capture.State == CaptureState.Downed && frame % 10 == 0) Tap(GameButton.E);
            }
            else if (run.Pickups.HasPortal)
            {
                goalX = run.Pickups.PortalX;
                goalZ = run.Pickups.PortalZ;
                hasGoal = true;
                // The portal needs the interact key.
                if (run.Pickups.NearPortal(p.X, p.Z) && frame % 10 == 0) Tap(GameButton.E);
            }
            else
            {
                float best = 1e9f;
                foreach (Encounter o in run.Encounters.Items)
                {
                    if (o.Used || o.Type == EncKind.Stone) continue;
                    if (!adventurous && (o.Type == EncKind.Risk || o.Type == EncKind.Cursed || o.Type == EncKind.Fossil || o.Type == EncKind.Merchant)) continue;
                    if (o.Type == EncKind.Machine && ready < 2) continue;
                    if (o.Type == EncKind.Merchant && (run.Money < 80 || visited.Contains(o))) continue;
                    if (o.Type == EncKind.Chest && o.Cost > run.Money) continue;
                    float d = M.Hypot(o.X - p.X, o.Z - p.Z);
                    if (d < best)
                    {
                        best = d;
                        goalEnc = o;
                        goalX = o.X;
                        goalZ = o.Z;
                        hasGoal = true;
                    }
                }
            }
            GameInput input = run.Input;
            input.Release(GameButton.W);
            input.Release(GameButton.A);
            input.Release(GameButton.S);
            input.Release(GameButton.D);
            run.CamYaw = 0;
            if (hasGoal)
            {
                float dx = goalX - p.X, dz = goalZ - p.Z;
                float d = M.Hypot(dx, dz);
                // Test drivers follow the same walkable routes as ground creatures.
                // Direct steering cannot traverse the new mine walls and Mesa causeways.
                Terrain terrain=run.Terrain;
                if((terrain.IsMesa || terrain.LayoutVersion>0) && d>2.5f)
                {
                    if(routeTerrain!=terrain || frame>=routeFrame || M.Hypot(goalX-goalLastX,goalZ-goalLastZ)>3)
                    {
                        terrain.MesaRoute(p.X,p.Z,goalX,goalZ,out routeX,out routeZ);
                        routeFrame=frame+18;routeTerrain=terrain;goalLastX=goalX;goalLastZ=goalZ;
                    }
                    dx=routeX-p.X;dz=routeZ-p.Z;
                }
                bool hold = goalEnc != null && goalEnc.Type == EncKind.Charge && d < 3;
                if (!hold)
                {
                    if (dz < -0.6f) input.Press(GameButton.W);
                    if (dz > 0.6f) input.Press(GameButton.S);
                    if (dx < -0.6f) input.Press(GameButton.A);
                    if (dx > 0.6f) input.Press(GameButton.D);
                }
                if (d < 2.5f && goalEnc != null && goalEnc.Type != EncKind.Charge && goalEnc.Type != EncKind.Pod)
                {
                    Tap(GameButton.E);
                    visited.Add(goalEnc);
                }
            }
            else
            {
                float a = frame / 200f;
                input.Press(M.Sin(a) > 0 ? GameButton.W : GameButton.S);
                input.Press(M.Cos(a) > 0 ? GameButton.D : GameButton.A);
            }
            if (frame % 120 == 0) Tap(GameButton.R);
            if (frame % 47 == 0) Tap(GameButton.Shift);
            if (frame % 311 == 0) Tap(GameButton.Space);
        }
    }

    // Headless playthroughs. Plays full runs with no window and writes a report, so game logic
    // can be checked by an automated tool: Swarmfall.exe --selftest report.txt
    static class SelfTest
    {
        public static int RunGeneration(string path)
        {
            var report=new StringBuilder();bool ok=true;
            for(int biome=0;biome<4;biome++)
            {
                var run=new Run();run.StartInBiome(Data.Partners[0],biome);run.LoadZone(1,4000007920u);run.GodMode=true;
                for(int i=0;i<300;i++)
                {
                    float a=i*M.Tau/300,d=30+i%40;
                    run.Enemies.Spawn(i%5==0?"wisp":"skitter",M.Cos(a)*d,M.Sin(a)*d,1,1);
                }
                var bot=new Bot(run,true);var watch=System.Diagnostics.Stopwatch.StartNew();int peak=0;
                for(int f=0;f<1800;f++)
                {
                    bot.Step();run.Frame(1/60f);run.Input.EndFrame();peak=Math.Max(peak,run.Enemies.Count);
                    if(float.IsNaN(run.Player.X+run.Player.Y+run.Player.Z))ok=false;
                    for(int i=0;i<run.Enemies.Count;i++)if(float.IsNaN(run.Enemies.X[i]+run.Enemies.Y[i]+run.Enemies.Z[i]))ok=false;
                }
                report.AppendLine(run.Terrain.Biome.Name+": 1800 simulated frames, peak "+peak+" enemies, "+(watch.Elapsed.TotalMilliseconds/1800).ToString("0.000")+" ms/frame; player "+run.Player.X.ToString("0.0")+","+run.Player.Z.ToString("0.0"));
                File.WriteAllText(path,report.ToString()+"RUNNING\n");
            }
            report.AppendLine(ok?"RESULT: PASS":"RESULT: FAIL");File.WriteAllText(path,report.ToString());return ok?0:1;
        }

        static string progressPath;
        public static int Run_(string path)
        {
            progressPath=path;
            var report = new StringBuilder();
            bool ok = true;
            // Runs start Even here; CheckGrowth sets temperaments on purpose.
            Player.RollTemperaments = false;
            foreach (Partner partner in Data.Partners)
            {
                if (!partner.Starter && partner.Id != "skitter" && partner.Id != "burrowkit" && partner.Id != "sleach" && partner.Forms == null) continue;
                foreach (bool god in new[] { false, true })
                {
                    ok &= PlayRun(partner, god, report);
                    File.WriteAllText(path,report.ToString()+"RUNNING: remaining regression checks\n");
                }
            }
            ok &= CheckFusions(report);
            ok &= CheckSheets(report);
            ok &= CheckEvolution(report);
            ok &= CheckCapture(report);
            ok &= CheckSave(report);
            ok &= CheckPortalSwarm(report);
            ok &= CheckArenaRush(report);
            ok &= CheckStarterChoice(report);
            ok &= CheckLearnsetTypes(report);
            ok &= CheckSlimeForms(report);
            ok &= CheckMusic(report);
            ok &= CheckTypeDesignMoves(report);
            ok &= CheckGuwugBranches(report);
            ok &= CheckGrowth(report);
            ok &= CheckPreferred(report);
            ok &= CheckBachibebi(report);
            ok &= CheckPorkcelin(report);
            ok &= CheckRoster(report);
            ok &= CheckUpgrades(report);
            ok &= CheckSecondTypes(report);
            ok &= CheckTypeChart(report);
            ok &= CheckReactions(report);
            ok &= CheckDifficulty(report);
            ok &= CheckBalanceRules(report);
            ok &= CheckRoutes(report);
            ok &= CheckSurvival(report);
            ok &= CheckSettingsAndRunSave(report);
            ok &= CheckUpdater(report);
            report.AppendLine(ok ? "RESULT: PASS" : "RESULT: FAIL");
            File.WriteAllText(path, report.ToString());
            return ok ? 0 : 1;
        }

        static bool PlayRun(Partner partner, bool god, StringBuilder report)
        {
            var run = new Run();
            run.Start(partner);
            run.GodMode = god;
            var bot = new Bot(run, god);
            string phaseLast = "";
            float lowest = 1;
            int peak = 0;
            float fusionAt = -1;
            report.AppendLine("--- " + partner.Name + (god ? " (invincible, tries every encounter)" : " (mortal, plays it safe)"));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int frames = 0;
            try
            {
                for (int f = 0; f < 150000 && run.State != GameState.Won && run.State != GameState.Dead; f++)
                {
                    bot.Step();
                    run.Frame(1 / 60f);
                    run.Input.EndFrame();
                    frames++;
                    if(f%6000==5999 && progressPath!=null) File.WriteAllText(progressPath,report.ToString()+"RUNNING: "+partner.Name+" frame="+frames+" pos="+run.Player.X.ToString("0.0")+","+run.Player.Z.ToString("0.0")+" enemies="+run.Enemies.Count+" map="+run.Terrain.Biome.Name+" seed="+run.Terrain.Seed+" portal="+run.Pickups.HasPortal+"@"+run.Pickups.PortalX+","+run.Pickups.PortalZ+"\n");
                    lowest = M.Min(lowest, run.Player.Hp / run.Player.Stats.MaxHp);
                    peak = Math.Max(peak, run.Enemies.Count);
                    if (fusionAt < 0 && run.Player.Moves.Exists(m => m.Def.Kind == Kind.Fusion)) fusionAt = run.Time;
                    string phase = run.Zone + ":" + run.Director.Phase;
                    if (phase != phaseLast)
                    {
                        report.AppendLine("  " + phase + " t=" + run.Time.ToString("0") + " lv" + run.Player.Level + " kills=" + run.Kills + " gold=" + run.Money + " lowestHp=" + (lowest * 100).ToString("0") + "%");
                        phaseLast = phase;
                        lowest = 1;
                    }
                    Player p = run.Player;
                    if (float.IsNaN(p.X + p.Y + p.Z) || float.IsInfinity(p.X + p.Y + p.Z)) throw new InvalidOperationException("Player position became invalid");
                }
            }
            catch (Exception e)
            {
                report.AppendLine("  ERROR: " + e);
                return false;
            }
            var moves = new List<string>();
            foreach (Move m in run.Player.Moves) moves.Add(m.Def.Name + ":" + m.Level);
            report.AppendLine("  END " + run.State + " zone=" + run.Zone + " time=" + run.Time.ToString("0") + " level=" + run.Player.Level + " kills=" + run.Kills + " peakEnemies=" + peak
                + " stage=" + run.Player.Stage.Name + " caught=" + run.Capture.Caught + " allies=" + run.Player.Allies().Count + " items=" + run.Player.ItemCounts.Count + " drones=" + run.Player.Drones.Count + " fusionAt=" + fusionAt.ToString("0") + " moves=[" + string.Join(", ", moves) + "]"
                + " simMsPerFrame=" + (watch.Elapsed.TotalMilliseconds / Math.Max(1, frames)).ToString("0.00"));
            bool finished = run.State == GameState.Won || run.State == GameState.Dead;
            if (god && run.State != GameState.Won)
            {
                report.AppendLine("  ERROR: an invincible run should always reach the end");
                return false;
            }
            return finished;
        }

        // Plays frames, answering any reward or level-up window with its first available card.
        static void AdvanceChoosing(Run run, int frames)
        {
            for (int f = 0; f < frames; f++)
            {
                if (run.State == GameState.Choice && run.Hud.Opts != null)
                {
                    int i = run.Hud.Opts.Cards.FindIndex(c => !c.Disabled);
                    if (i >= 0) run.Hud.ChooseCard(i);
                    else run.Hud.CloseButton();
                }
                Advance(run, 1);
            }
        }

        static bool CheckArenaRush(StringBuilder report)
        {
            bool ok = true;
            var a = new Run { Mode = GameMode.ArenaRush, GodMode = true };
            a.StartInBiome(Data.Partners[0], 0);
            int cap = 0;
            float hp = 0, damage = 0;
            for (int floor = 1; floor <= 9; floor++)
            {
                a.LoadZone(floor, (uint)(412 + floor));
                Terrain t = a.Terrain;
                Director d = a.Director;
                List<Encounter> objects = a.Encounters.Items;
                ok &= Expect(t.Compact && t.Biome == Data.Biomes[(floor-1) % Data.Biomes.Length]
                    && t.PlayableRadius == 32 && !t.InBounds(35,0,0), "arena map rotation and bounds on floor " + floor, report);
                ok &= Expect(objects.Count == 5 + (floor % 2 == 0 ? 1 : 0)
                    && objects.FindAll(o => o.Type == EncKind.Chest).Count == 3
                    && objects[0].Type == EncKind.Stone && objects[0].X == 0 && objects[0].Z == 0,
                    "arena gate, three chests and one or two stations", report);
                foreach (Encounter o in objects)
                    ok &= Expect(t.ValidPlacement(o.X, o.Z, 2), "arena interactable needs a clear approach in " + t.Biome.Name, report);
                ok &= Expect(d.T == 30 && d.SpawnCap > cap && d.CurrentHpMult > hp && d.CurrentDmgMult > damage,
                    "floor pressure should rise each time", report);
                cap = d.SpawnCap;
                hp = d.CurrentHpMult;
                damage = d.CurrentDmgMult;
                if (floor == 1)
                {
                    d.Update(7);
                    var preparing = new Run();
                    RunSave.Restore(preparing, RunSave.Write(a));
                    ok &= Expect(preparing.Arena && preparing.Director.T == 23 && preparing.Encounters.Items[1].X == objects[1].X,
                        "resume must not reset the preparation clock or move loot", report);
                    d.Update(22.99f);
                    ok &= Expect(d.Phase == Phase.Zone && a.Enemies.Count > 0 && !objects[0].Used, "loot clock before deadline", report);
                    d.Update(0.02f);
                }
                else
                {
                    a.Player.X = a.Player.Z = 0;
                    a.Input.Press(GameButton.E);
                    Advance(a, 1);
                    a.Input.Release(GameButton.E);
                    a.Encounters.Interact();
                }
                int expected = 1 + (floor - 1) / Data.Biomes.Length;
                int alive = 0;
                for (int i = 0; i < a.Enemies.Count; i++)
                {
                    if ((a.Enemies.Flags[i] & Flag.Boss) == 0) continue;
                    alive++;
                    if (floor == 1) ok &= Expect((a.Enemies.Flags[i] & Flag.Giant) != 0, "first guardian is an enlarged regular monster", report);
                    if ((a.Enemies.Flags[i] & Flag.Giant) != 0)
                        ok &= Expect(a.Enemies.Hgt[i] > a.Enemies.Kinds[a.Enemies.Kind[i]].Size && a.Enemies.MaxHp[i] >= 490,
                            "a giant needs a scaled body and boss health", report);
                }
                ok &= Expect(alive == expected && d.Phase == Phase.Guardian && objects.TrueForAll(o => o.Used),
                    "timer and obelisk each summon one complete wave and lock preparation", report);
                for (int left = expected; left > 0; left--)
                {
                    int boss = d.BossIndex();
                    ok &= Expect(boss >= 0 && d.BossesLeft == left && !a.Pickups.HasPortal, "a live boss must guard the portal", report);
                    if (boss < 0) return false;
                    a.DamageEnemy(boss, 1e9f, null, default(HitOpts));
                    if (left == 2)
                    {
                        var restored = new Run();
                        RunSave.Restore(restored, RunSave.Write(a));
                        ok &= Expect(restored.Zone == floor && restored.Arena && restored.Director.BossesLeft == 1
                            && restored.Director.BossIndex() >= 0 && !restored.Pickups.HasPortal,
                            "a partial wave must resume with only the surviving boss", report);
                    }
                }
                ok &= Expect(a.Profile.Get("arenaBest") == floor && a.Pickups.HasPortal && d.Phase == Phase.Cleared &&
                    objects.FindAll(o => o.Type == EncKind.Bounty).Count == expected, "one item drop per boss and one portal", report);
            }
            var b = new Run();
            RunSave.Restore(b, RunSave.Write(a));
            ok &= Expect(b.Zone == 9 && b.Pickups.HasPortal && b.Director.Phase == Phase.Cleared
                && b.Encounters.Items.FindAll(o => o.Type == EncKind.Bounty).Count == 3,
                "saved clear preserves portal and boss loot beyond zone three", report);
            Encounter drop = b.Encounters.Items.Find(o => o.Type == EncKind.Bounty);
            if (drop == null) return false;
            b.Player.X = drop.X;
            b.Player.Z = drop.Z;
            b.Encounters.Interact();
            ok &= Expect(drop.Used && b.Player.ItemCounts.Count == 1, "boss drop grants an item", report);
            b.State = GameState.Play;
            b.Player.X = b.Player.Z = 0;
            b.Input.Press(GameButton.E);
            Advance(b, 1);
            ok &= Expect(b.Zone == 10 && !b.Pickups.HasPortal && b.Director.T == 30 && b.Player.ItemCounts.Count == 1,
                "arena portal preserves the build and restarts the clock", report);
            report.AppendLine("--- Arena Rush: nine floors, early and timed summons, multi-boss saves, drops and portal " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // After a guardian falls the portal opens and the final swarm keeps growing; only the interact key at the
        // portal moves on to the next zone.
        static bool CheckPortalSwarm(StringBuilder report)
        {
            bool ok = true;
            var run = new Run();
            run.Start(Data.Partners[0]);
            run.GodMode = true;
            run.Director.SummonGuardian(false);
            Advance(run, 2);
            int boss = run.Director.BossIndex();
            ok &= Expect(boss >= 0, "a guardian should appear", report);
            if (boss >= 0) run.DamageEnemy(boss, 1e9f, "basic", default(HitOpts));
            AdvanceChoosing(run, 120);
            ok &= Expect(run.Director.Phase == Phase.Swarm && run.Pickups.HasPortal, "beating the guardian should open the portal and start the final swarm, not " + run.Director.Phase, report);

            // Held on the portal every frame: the growing swarm can shove the player out of reach, which used to fail
            // this check now and then (about 1 run in 4, 2026-12-09) without anything moving on.
            Player p = run.Player;
            for (int f = 0; f < 240; f++)
            {
                p.X = run.Pickups.PortalX;
                p.Z = run.Pickups.PortalZ;
                AdvanceChoosing(run, 1);
            }
            ok &= Expect(run.Zone == 1 && run.Pickups.HasPortal, "standing in the portal should not move on by itself (zone " + run.Zone + ")", report);
            ok &= Expect(run.Pickups.NearPortal(run.Pickups.PortalX, run.Pickups.PortalZ), "the portal should still be open to enter", report);
            int capEarly = run.Director.SpawnCap, countEarly = run.Enemies.Count;
            AdvanceChoosing(run, 60 * 40);
            p.X = run.Pickups.PortalX;
            p.Z = run.Pickups.PortalZ;
            int capLate = run.Director.SpawnCap, countLate = run.Enemies.Count;
            ok &= Expect(capLate > capEarly + 100 && countLate > countEarly, "the final swarm should keep growing (cap " + capEarly + " -> " + capLate + ", enemies " + countEarly + " -> " + countLate + ")", report);

            // It grows stronger too (user, 2026-12-10): elite bursts, then per-minute HP, damage and speed.
            int elites = run.Director.SwarmElites;
            ok &= Expect(elites >= 10, "the final swarm should bring elites in bursts (" + elites + " sent in " + Math.Round(run.Director.SwarmT) + " s)", report);
            float swarmT = run.Director.SwarmT;
            run.Director.SwarmT = 60;
            Director d = run.Director;
            ok &= Expect(Math.Abs(d.SwarmHp - 2.5f) < 1e-4f && Math.Abs(d.SwarmDmg - 1.8f) < 1e-4f && Math.Abs(d.SwarmSpeed - 1.08f) < 1e-4f, "a minute into the final swarm, new enemies should have x2.5 HP, x1.8 damage and +8% speed", report);
            run.Director.SwarmT = 600;
            ok &= Expect(d.SwarmSpeed == Director.SwarmSpeedMax, "swarm speed should stop at x1.6", report);
            float lateHp = d.CurrentHpMult;
            run.Director.SwarmT = 0;
            ok &= Expect(lateHp > d.CurrentHpMult * 1000, "ten minutes into the swarm, enemy HP should be far beyond its start", report);
            run.Director.SwarmT = swarmT;

            run.Input.Press(GameButton.E);
            Advance(run, 1);
            run.Input.Release(GameButton.E);
            AdvanceChoosing(run, 30);
            ok &= Expect(run.Zone == 2 && run.Director.Phase == Phase.Zone && !run.Pickups.HasPortal, "pressing E at the portal should go to zone 2", report);
            ok &= Expect(run.Director.SwarmHp == 1 && run.Director.SwarmSpeed == 1, "the next zone should start without the swarm's growth", report);
            report.AppendLine("--- Portal and final swarm: swarm cap " + capEarly + " -> " + capLate + ", enemies " + countEarly + " -> " + countLate + " " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        static void Advance(Run run, int frames)
        {
            for (int f = 0; f < frames; f++)
            {
                run.Frame(1 / 60f);
                run.Input.EndFrame();
            }
        }

        // Offline: a temp folder stands in for GitHub. Downloads are checked but never installed over this exe.
        static bool CheckUpdater(StringBuilder report)
        {
            bool ok = true;
            int release;
            long size;
            string sha;
            ok &= Expect(Updater.TryParse("release=7\r\nsize=10\nsha256=" + new string('A', 64) + "\n", out release, out size, out sha) && release == 7 && size == 10 && sha == new string('a', 64), "latest.txt should parse", report);
            ok &= Expect(!Updater.TryParse("release=7\nsize=10\n", out release, out size, out sha) && !Updater.TryParse("<html>Not Found</html>", out release, out size, out sha) && !Updater.TryParse(null, out release, out size, out sha), "a broken latest.txt should be rejected", report);

            string dir = Path.Combine(Path.GetTempPath(), "swarmfall-update-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string download = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName + ".download";
            string savedSource = Updater.Source;
            try
            {
                byte[] fake = Encoding.ASCII.GetBytes("not really a game, just update test bytes");
                File.WriteAllBytes(Path.Combine(dir, "Swarmfall.exe"), fake);
                Updater.Source = new Uri(dir + Path.DirectorySeparatorChar).AbsoluteUri;
                Func<int, string, UpdateState> attempt = (rel, hash) =>
                {
                    File.WriteAllText(Path.Combine(dir, "latest.txt"), "release=" + rel + "\nsize=" + fake.Length + "\nsha256=" + hash + "\n");
                    Updater.State = UpdateState.Idle;
                    Updater.CheckAsync();
                    for (int i = 0; i < 200 && Updater.Busy; i++) System.Threading.Thread.Sleep(25);
                    if (Updater.State != UpdateState.Available) return Updater.State;
                    Updater.DownloadAsync();
                    for (int i = 0; i < 200 && Updater.Busy; i++) System.Threading.Thread.Sleep(25);
                    return Updater.State;
                };
                ok &= Expect(attempt(Updater.Release, Updater.Sha256(fake)) == UpdateState.UpToDate, "the same release should count as up to date", report);
                ok &= Expect(attempt(Updater.Release - 1, Updater.Sha256(fake)) == UpdateState.UpToDate, "an older release should never be offered", report);
                ok &= Expect(attempt(Updater.Release + 1, new string('0', 64)) == UpdateState.Failed && Updater.Error != null && !File.Exists(download), "a download with the wrong checksum should be refused and removed", report);
                ok &= Expect(attempt(Updater.Release + 1, Updater.Sha256(fake)) == UpdateState.Ready && File.Exists(download) && Updater.LatestRelease == Updater.Release + 1, "a newer release should download and check out", report);
            }
            finally
            {
                Updater.Source = savedSource;
                Updater.State = UpdateState.Idle;
                Updater.Error = null;
                try { File.Delete(download); } catch { }
                Directory.Delete(dir, true);
            }
            report.AppendLine("--- Updater: latest.txt, newer only, checksum, download " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        static bool Expect(bool condition, string what, StringBuilder report)
        {
            if (!condition) report.AppendLine("  FAILED: " + what);
            return condition;
        }

        // Every partner evolves twice, at the listed levels, and gains what its stage says.
        static bool CheckEvolution(StringBuilder report)
        {
            bool ok = true;
            foreach (Partner partner in Data.Partners)
            {
                var run = new Run();
                run.Start(partner);
                run.GodMode = true;
                run.Hud.Opts = null;
                Player p = run.Player;
                if (partner.Evolutions.Length == 0) continue;
                ok &= Expect(p.Stages.Length == partner.Evolutions.Length + 1, partner.Name + " should have every stage", report);
                float hpBefore = p.Stats.MaxHp;
                foreach (Stage next in partner.Evolutions)
                {
                    int stageBefore = p.StageIndex;
                    p.Level = next.Level - 1;
                    run.State = GameState.Play;
                    Advance(run, 2);
                    ok &= Expect(p.StageIndex == stageBefore, partner.Name + " evolved too early", report);
                    p.Level = next.Level;
                    if (next.GoldCost > 0)
                    {
                        // Gold-priced stages (Porkcelin line) wait for the run's gold, then take it.
                        run.Money = next.GoldCost - 1;
                        Advance(run, 2);
                        ok &= Expect(p.StageIndex == stageBefore, partner.Name + " evolved without the gold for " + next.Name, report);
                        run.Money = next.GoldCost + 5;
                    }
                    Advance(run, 2);
                    if (run.State == GameState.Choice) run.Hud.ChooseCard(0);
                    ok &= Expect(p.Stage == next, partner.Name + " should be " + next.Name + " at level " + next.Level, report);
                    if (next.GoldCost > 0) ok &= Expect(run.Money == 5, next.Name + " should cost " + next.GoldCost + " gold", report);
                    ok &= Expect(run.Atlas.Frame(p.Stage.Id) >= 0, next.Name + " needs art", report);
                }
                ok &= Expect(p.Stats.MaxHp > hpBefore || partner.Id == "none", partner.Name + " should gain HP from evolving", report);
                p.Level = 50;
                run.State = GameState.Play;
                Advance(run, 2);
                ok &= Expect(p.StageIndex == partner.Evolutions.Length, partner.Name + " should stop at its final stage", report);
            }
            report.AppendLine("--- Evolution: all partners " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Round trips, cut-off and garbage files, newer versions, and keeping unknown lines. Uses a temp folder only.
        static bool CheckSave(StringBuilder report)
        {
            bool ok = true;
            string dir = Path.Combine(Path.GetTempPath(), "swarmfall-save-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "sub", "save.txt");
            try
            {
                Partner skitter = Array.Find(Data.Partners, x => x.Id == "skitter");
                Profile a = Profile.Load(path);
                ok &= Expect(a.Warning == null && a.Get("kills") == 0, "a missing save should start fresh", report);
                a.Add("kills", 1234);
                a.Best("bestLevel", 7);
                a.Best("bestLevel", 3);
                a.AddToRoster(skitter);
                a.LastPartner = "fugiri";
                ok &= Expect(a.Save(), "saving should succeed and create the folder", report);
                ok &= Expect(!File.Exists(path + ".tmp"), "no temp file should be left behind", report);

                a.LastPartner = "sproutling";
                a.Save();
                ok &= Expect(Profile.Load(path).LastPartner == "golem-stage-i", "a save last played as Sproutling should open on the golem line", report);
                ok &= Expect(Array.Find(Data.Partners, x => x.Id == "sproutling") == null, "Sproutling should be gone", report);
                a.LastPartner = "fugiri";
                a.Save();
                Profile b = Profile.Load(path);
                ok &= Expect(b.Warning == null && b.Get("kills") == 1234 && b.Get("bestLevel") == 7, "counters should survive a reload", report);
                ok &= Expect(b.Owns(skitter) && b.LastPartner == "fugiri", "roster and last partner should survive a reload", report);
                b.Add("kills");
                b.Save();
                ok &= Expect(File.Exists(path + ".bak") && Profile.Load(path + ".bak").Get("kills") == 1234, "the previous save should be kept as a backup", report);

                // Unknown lines from a later feature must survive a save.
                string text = File.ReadAllText(path).Replace("end", "future.thing=3" + Environment.NewLine + "end");
                File.WriteAllText(path, text);
                Profile c = Profile.Load(path);
                c.Save();
                ok &= Expect(File.ReadAllText(path).Contains("future.thing=3"), "unknown lines should be preserved", report);

                // A cut-off file is set aside, not deleted, and the game starts fresh.
                File.WriteAllText(path, File.ReadAllText(path).Replace("end", ""));
                Profile d = Profile.Load(path);
                ok &= Expect(d.Warning != null && d.Get("kills") == 0, "a cut-off save should start fresh with a warning", report);
                ok &= Expect(Directory.GetFiles(Path.GetDirectoryName(path), "save.txt.damaged-*").Length == 1, "a cut-off save should be kept aside", report);

                // Garbage numbers and files.
                File.WriteAllText(path, "swarmfall-save 1\ncounter.kills=lots\nend\n");
                ok &= Expect(Profile.Load(path).Warning != null, "a damaged number should be detected", report);
                File.WriteAllText(path, "not a save at all");
                ok &= Expect(Profile.Load(path).Warning != null, "a non-save file should be detected", report);

                // A save from a newer game is left exactly as it was.
                string future = "swarmfall-save 99\ncounter.kills=5\nend\n";
                File.WriteAllText(path, future);
                Profile e = Profile.Load(path);
                e.Add("kills");
                e.Save();
                ok &= Expect(e.Warning != null && File.ReadAllText(path) == future, "a newer save must not be overwritten", report);

                // An in-memory profile writes nothing.
                Profile m = Profile.InMemory();
                m.Add("kills");
                ok &= Expect(m.Save(), "an in-memory save should quietly do nothing", report);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
            report.AppendLine("--- Saves: reload, backup, damage, newer versions " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        static int AddTarget(Run run)
        {
            float x = run.Player.X + 12, z = run.Player.Z;
            run.Terrain.PushOut(ref x, ref z, 3);
            return run.Enemies.Spawn("shockling", x, z, 1000, 1);
        }

        // Approved starter lines gain their second type only at the final stage.
        static bool CheckSecondTypes(StringBuilder report)
        {
            bool ok = true;
            ok &= Expect(Data.Elements["leaf"].Name == "Bloom", "the grass type should be called Bloom", report);
            foreach (string[] line in new[] { new[] { "golem-stage-i", "stone", "leaf", "spitter" }, new[] { "fugiri", "water", "iron", "sporeling" }, new[] { "burrowkit", "fire", "stone", "ramhorn" }, new[] { "chichar", "volt", "venom", "skitter" } })
            {
                Partner partner = Array.Find(Data.Partners, x => x.Id == line[0]);
                ok &= Expect(partner != null && partner.Elem == line[1], line[0] + " should exist with the right type", report);
                if (partner == null) continue;
                var run = new Run();
                run.Start(partner);
                Player p = run.Player;
                ok &= Expect(p.SecondElem == null, partner.Name + " should start with one type", report);
                p.Evolve();
                ok &= Expect(p.SecondElem == null, p.Stage.Name + " should still have one type", report);
                p.Evolve();
                ok &= Expect(p.SecondElem == line[2] && p.Partner.Elem == line[1], p.Stage.Name + " should gain its approved second type and keep its first type", report);
                float bonus;
                p.ElemBonus.TryGetValue(line[2], out bonus);
                ok &= Expect(M.Abs(bonus - 0.25f) < 0.001f, p.Stage.Name + " should get +25% second-type move damage", report);

                // Each target is weaker to the new type than to the original type.
                run.Enemies.Clear();
                int i = run.Enemies.Spawn(line[3], p.X + 12, p.Z, 1000, 1);
                Advance(run, 1);
                float before = run.Enemies.Hp[i];
                p.Stats.Crit = 0;
                run.Blast(run.Enemies.X[i], 0, run.Enemies.Z[i], 2, 100, partner.Elem, 0xffffff, 0, default(Status), 0, p.SecondElem);
                ok &= Expect(M.Abs(before - run.Enemies.Hp[i] - 2 * run.Enemies.Defended(i, 100, false)) < 1, p.Stage.Name + " blasts should choose its stronger second type", report);
            }
            // Sleach starts Basic/Iron; at Dealeach, Volt replaces Iron rather than adding a third type.
            Partner sleach = Array.Find(Data.Partners, x => x.Id == "sleach");
            ok &= Expect(sleach != null && sleach.Evolutions.Length == 1 && sleach.Evolutions[0].Name == "Dealeach", "Sleach should evolve once, into Dealeach", report);
            if (sleach != null)
            {
                var srun = new Run();
                srun.Start(sleach);
                Player sp = srun.Player;
                ok &= Expect(sp.Elem == "basic" && sp.SecondElem == "iron", "Sleach should be Basic/Iron", report);
                MoveDef harpoon = Data.Move(sleach.Move);
                ok &= Expect(harpoon.Id == "harpoon-lance" && harpoon.Elem == "iron" && harpoon.Kind == Kind.Lance, "Sleach should start with Harpoon Lance, an Iron line move", report);
                ok &= Expect(string.Join(",", Upgrades.PoolOf(harpoon)) == "dmg,area,cd", "Harpoon Lance should level up damage, area and attack speed only", report);

                // The harpoon is a long pointed shot that flies its range, pierces everything and then disappears.
                srun.GodMode = true;
                srun.State = GameState.Play;
                srun.Enemies.Clear();
                srun.Projectiles.Clear();
                int target = AddTarget(srun);
                Advance(srun, 1);
                float hpBefore = srun.Enemies.Hp[target];
                srun.Projectiles.Clear();
                Move lance = sp.Moves.Find(x => x.Id == "harpoon-lance");
                ok &= Expect(lance != null && Moves.Fire(srun, lance), "Harpoon Lance should fire at a target in range", report);
                Shot spear = srun.Projectiles.Items.Find(x => x.Spear > 0);
                ok &= Expect(spear != null && spear.Pierce >= 999 && M.Abs(spear.Life * M.Hypot(spear.Vx, spear.Vz) - harpoon.Range * sp.Stats.Area) < 0.5f, "Harpoon Lance should be a piercing harpoon that flies its range", report);
                Advance(srun, 60);
                ok &= Expect(srun.Enemies.Hp[target] < hpBefore && !srun.Projectiles.Items.Exists(x => x.Spear > 0), "Harpoon Lance should hit its target and be gone after its flight", report);
                srun.Enemies.Clear();
                srun.Projectiles.Clear();
                sp.Evolve();
                ok &= Expect(sp.Stage.Name == "Dealeach" && sp.Elem == "basic" && sp.SecondElem == "volt", "Dealeach should be Basic/Volt, with Volt replacing Iron", report);
                ok &= Expect(sleach.TypeLine() == "BASIC / IRON · VOLT AT LV 28", "Sleach's type line should show the swap: " + sleach.TypeLine(), report);
                ok &= Expect(Data.WildDef("sleach") != null && Data.Signature.ContainsKey("sleach"), "Sleach should be catchable and have a signature fusion", report);
            }
            Partner single = Array.Find(Data.Partners, x => x.Id == "skitter");
            ok &= Expect(single.DualStage() == null, "other lines should keep one type", report);
            ok &= Expect(Data.BestElem("leaf", "stone", "water") == "leaf" && Data.BestElem("leaf", "stone", "fire") == "stone" && Data.BestElem("leaf", null, "fire") == "leaf", "the better type should be chosen", report);
            report.AppendLine("--- Second types: Toyat, Fugiri, Furrowkit and Chichar lines, blasts " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Every matchup against the approved chart, then how immunity and dual types behave in play.
        static bool CheckTypeChart(StringBuilder report)
        {
            bool ok = true;
            string[] order = { "fire", "water", "leaf", "volt", "stone", "iron", "venom", "spirit", "basic", "sky" };
            // Rows attack, columns defend. h is half, 0 is immune, - is normal.
            string[] chart = { "hh2-h22---", "2hh-2-h2-h", "h2h22hh--h", "-2-h02-h-2", "2hh2h-20-2", "h-2h2h-2--", "-22-h0h02h", "-h-2-h-h2-", "----hh-0--", "-22hhh2--h" };
            for (int a = 0; a < order.Length; a++)
            {
                for (int d = 0; d < order.Length; d++)
                {
                    char c = chart[a][d];
                    float want = c == '2' ? 2 : c == 'h' ? 0.5f : c == '0' ? 0 : 1;
                    ok &= Expect(Data.Effectiveness(order[a], order[d]) == want, order[a] + " against " + order[d] + " should be " + want, report);
                }
                ok &= Expect(Data.TypeFusions.ContainsKey(order[a]), order[a] + " should have a type fusion", report);
                ok &= Expect(Array.FindAll(Data.MoveList, m => m.Elem == order[a]).Length >= 2, order[a] + " should have two moves to fuse", report);
            }
            ok &= Expect(Data.Effectiveness("water", "fire", "stone") == 4 && Data.Effectiveness("fire", "water", "stone") == 0.25f && Data.Effectiveness("volt", "water", "stone") == 0, "dual types should multiply", report);

            var run = new Run();
            Partner artSource = Array.Find(Data.Partners, x => x.Id == "burrowkit");
            run.Start(new Partner { Id = artSource.Id, Name = "Stone test fixture", Elem = "stone", Move = "boulder-lob", Art = artSource.Art });
            run.GodMode = true;
            Enemies e = run.Enemies;
            run.Player.Stats.Crit = 0;
            run.Player.Stats.Lifesteal = 1;
            run.Player.Hp = 10;
            int wisp = e.Spawn("wisp", run.Player.X + 12, run.Player.Z, 1000, 1);
            Advance(run, 1);
            float hp = e.Hp[wisp], healed = run.Player.Hp;
            ok &= Expect(!run.DamageEnemy(wisp, 100, "stone", default(HitOpts)) && e.Hp[wisp] == hp, "stone should not hurt a spirit", report);
            ok &= Expect(run.Player.Hp == healed, "an immune hit should give no lifesteal", report);
            ok &= Expect(e.Nearest(e.X[wisp], e.Z[wisp], 1, "stone") != wisp && e.Nearest(e.X[wisp], e.Z[wisp], 1, "water") == wisp, "moves should not aim at a target that is immune to them", report);
            e.Flags[wisp] |= Flag.Boss;
            ok &= Expect(e.TypeMultiplier(wisp, "stone") == Data.BossImmunityFloor, "a boss should not be fully immune", report);

            int warden = e.Spawn("tower-warden", run.Player.X - 12, run.Player.Z, 1000, 1);
            hp = e.Hp[warden];
            e.Hit(warden, 100, "water", default(HitOpts));
            ok &= Expect(M.Abs(hp - e.Hp[warden] - 200) < 1, "tide should do 2x to stone/iron (stone only)", report);

            int shock = e.Spawn("shockling", run.Player.X, run.Player.Z + 12, 1000, 1);
            ok &= Expect(e.AttackDamage(shock, 10) == 0, "volt attacks should not hurt a stone partner", report);
            run.GodMode = false;
            run.Player.Iframes = 0;
            hp = run.Player.Hp;
            ok &= Expect(!run.Player.Hurt(0) && run.Player.Hp == hp, "a zero attack should do nothing", report);
            run.GodMode = true;
            int neutral = e.Spawn("wisp", run.Player.X, run.Player.Z - 12, 1000, 1);
            ok &= Expect(e.AttackDamage(neutral, 10) == 10, "a neutral attack should be unchanged", report);
            e.Flags[shock] |= Flag.Boss;
            ok &= Expect(e.AttackDamage(shock, 10) == 10 * Data.BossImmunityFloor, "a boss attack should always get through", report);
            ok &= Expect(e.AttackDamage(warden, 10) == 20, "iron attacks should double against stone", report);

            var golem = new Run();
            golem.Start(Array.Find(Data.Partners, x => x.Id == "golem-stage-i"));
            golem.Player.Evolve();
            golem.Player.Evolve();
            int big = golem.Enemies.Spawn("tower-warden", golem.Player.X + 12, golem.Player.Z, 1000, 1);
            ok &= Expect(golem.Enemies.AttackDamage(big, 10) == 40, "iron should do 4x to bloom and stone", report);
            golem.Enemies.Flags[big] |= Flag.Boss;
            ok &= Expect(golem.Enemies.AttackDamage(big, 10) == 20, "a boss attack should be capped at 2x", report);

            // Each move is physical (Might, Armor) or special (Focus, Will), whatever its type.
            ok &= Expect(Data.Move("ember-shot").Special && !Data.Move("razor-seed").Special && Data.Move("screech").Special && !Data.Move("quick-jab").Special && !Data.Move("riptide").Special, "moves should pick physical or special for themselves", report);
            var seenPhys = new HashSet<string>();
            var seenSpec = new HashSet<string>();
            foreach (MoveDef md in Data.MoveList) (md.Special ? seenSpec : seenPhys).Add(md.Elem);
            ok &= Expect(seenPhys.Count >= 4 && seenSpec.Count >= 4, "both categories should be spread across several types", report);
            Stats st = golem.Player.Stats;
            st.Might = 2; st.Focus = 3; st.Armor = 4; st.Will = 6;
            ok &= Expect(st.Power(false) == 2 && st.Power(true) == 3 && st.Guard(false) == 4 && st.Guard(true) == 6, "power and guard should follow the category", report);            golem.Player.AddStat("power", true, 0.5f);
            golem.Player.AddStat("guard", false, 1);
            ok &= Expect(st.Might == 3 && st.Focus == 4.5f && st.Armor == 5 && st.Will == 7, "power and guard should raise both stats", report);
            // The damage formula: ((2 x Level / 5 + 2) x Power x Attack / Defense / 50 + 2).
            ok &= Expect(M.Abs(Data.Defend(Data.Attack(1, 10, 50), 50) - (2.4f * 10 * Data.PowerScale / 50 + 2)) < 0.01f, "level 1, equal stats should give 2.4 x power / 50 + 2", report);
            ok &= Expect(Data.Defend(Data.Attack(40, 10, 50), 50) > 6 * Data.Defend(Data.Attack(1, 10, 50), 50), "level 40 should hit about 7 times as hard as level 1", report);
            ok &= Expect(Data.Defend(Data.Attack(1, 10, 50), 100) < Data.Defend(Data.Attack(1, 10, 50), 50), "more defense should mean less damage", report);
            st.Armor = 400; st.Will = 4;
            ok &= Expect(golem.Enemies.HitOnPlayer(big, 10, true) > golem.Enemies.HitOnPlayer(big, 10, false), "enemy hits should use armor or will by category", report);
            // The four moves added on 2026-11-09.
            Func<string, string, bool, bool> isMove = (id, elem, special) => { MoveDef md = Data.Move(id); return md.Elem == elem && md.Special == special; };
            ok &= Expect(isMove("flame-claw", "fire", false) && isMove("sun-shot", "leaf", true) && isMove("zip-jab", "volt", false) && isMove("lightning-charge", "volt", false), "flame claw, sun shot, zip jab and lightning charge should have the asked-for type and category", report);

            // Lightning Charge is only in Dealeach's pool of learnable moves.
            var sleach = new Run();
            sleach.Start(Array.Find(Data.Partners, x => x.Id == "sleach"));
            Advance(sleach, 1);
            Player sp = sleach.Player;
            bool offered = false;
            for (int i = 0; i < 300; i++) offered |= Upgrades.RollLevelCards(sp).Exists(c => c.Key == "new:lightning-charge");
            ok &= Expect(!offered, "sleach should never be offered lightning charge", report);
            sp.Evolve();
            for (int i = 0; i < 300 && !offered; i++) offered |= Upgrades.RollLevelCards(sp).Exists(c => c.Key == "new:lightning-charge");
            ok &= Expect(offered && sp.Moves.Count == 1, "dealeach should be offered lightning charge, not given it", report);
            var charge = new Move("lightning-charge", Data.Move("lightning-charge"));
            sp.Moves.Add(charge);
            int dummy = sleach.Enemies.Spawn("skitter", sp.X + 5, sp.Z, 1000, 1);
            float dummyHp = sleach.Enemies.Hp[dummy], startX = sp.X;
            sp.Iframes = 0;
            Advance(sleach, 1);
            sp.Iframes = 0;
            dummyHp = sleach.Enemies.Hp[dummy];
            startX = sp.X;
            sp.FacingX = 1;
            sp.FacingZ = 0;
            ok &= Expect(Moves.Fire(sleach, charge), "lightning charge should fire", report);
            ok &= Expect(sleach.Enemies.Hp[dummy] < dummyHp, "lightning charge should hit the enemy in its path", report);
            ok &= Expect(sp.Iframes > 0, "dealeach should be unhittable while charging", report);
            Advance(sleach, 24);
            ok &= Expect(sp.X - startX > 3, "lightning charge should carry dealeach the way it faces", report);
            sleach.Enemies.Clear();
            sp.FacingX = 0;
            sp.FacingZ = 1;
            float startZ = sp.Z;
            charge.CdLeft = 0;
            ok &= Expect(Moves.Fire(sleach, charge), "lightning charge should fire with no enemies around", report);
            Advance(sleach, 24);
            ok &= Expect(sp.Z - startZ > 3, "lightning charge should still dash when nothing is there", report);
            report.AppendLine("--- Type chart: all matchups, immunity, bosses, dual types, physical and special, new moves " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Each reaction raises damage, clears what it should, and has a cooldown.
        static bool CheckReactions(StringBuilder report)
        {
            bool ok = true;
            var run = new Run();
            run.Start(Data.Partners[0]);
            run.GodMode = true;
            Enemies e = run.Enemies;
            run.Player.Stats.Crit = 0;
            Func<int> fresh = () =>
            {
                e.Clear();
                int i = AddTarget(run);
                e.Spawn(Data.Enemies[0].Id, e.X[i] + 1.5f, e.Z[i], 1000, 1);
                Advance(run, 1);
                return 0;
            };
            Func<int, string, float> hit = (i, elem) =>
            {
                float before = e.Hp[i];
                // An attack that comes to 100 against this target's Armor, before matchups and reactions.
                run.DamageEnemy(i, 98 * e.Kinds[e.Kind[i]].Armor * 50, elem, default(HitOpts));
                return before - e.Hp[i];
            };

            int t = fresh();
            ok &= Expect(M.Abs(hit(t, "spirit") - 100 * Data.Effectiveness("spirit", "volt")) < 1, "a plain hit should not react", report);
            t = fresh();
            hit(t, "water");
            ok &= Expect(e.WetT[t] > 0, "water should make a target wet", report);
            float shock = hit(t, "volt");
            ok &= Expect(M.Abs(shock - 160 * Data.Effectiveness("volt", "volt")) < 1, "wet + volt should do 60% more", report);
            ok &= Expect(e.WetT[t] <= 0 && e.Hp[1] < e.MaxHp[1], "shock should use up the wet and hit neighbours", report);
            ok &= Expect(run.Profile.Get("reactions") == 1, "reactions should be counted", report);

            t = fresh();
            e.BurnT[t] = 3;
            hit(t, "water");
            ok &= Expect(e.BurnT[t] <= 0 && e.StunT[1] > 0, "water on a burning target should make steam that stuns neighbours", report);

            t = fresh();
            e.BurnT[t] = 3;
            hit(t, "leaf");
            ok &= Expect(e.BurnT[1] > 0, "leaf on a burning target should spread the fire", report);

            t = fresh();
            e.StunT[t] = 1;
            float shatter = hit(t, "stone");
            ok &= Expect(M.Abs(shatter - 180 * Data.Effectiveness("stone", "volt")) < 1 && e.StunT[t] <= 0, "stone on a stunned target should shatter", report);

            // No chain reaction: the splash has no element, and a cooldown stops instant repeats.
            t = fresh();
            e.WetT[t] = 3;
            hit(t, "volt");
            e.WetT[t] = 3;
            float repeat = hit(t, "volt");
            ok &= Expect(M.Abs(repeat - 100 * Data.Effectiveness("volt", "volt")) < 1, "a second reaction straight away should be blocked", report);

            report.AppendLine("--- Reactions: damage, statuses, splash, cooldown " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Difficulty scales enemies and rewards, and is remembered.
        static bool CheckDifficulty(StringBuilder report)
        {
            bool ok = true;
            Func<int, Run> make = d =>
            {
                Profile profile = Profile.InMemory();
                profile.Set("lastDifficulty", d);
                var r = new Run(profile);
                r.Start(Data.Partners[1]);
                r.Time = 200;
                return r;
            };
            Run normal = make(0), hard = make(1), nightmare = make(2);
            ok &= Expect(normal.Diff.Name == "Normal" && nightmare.Diff.Name == "Nightmare", "the saved difficulty should be used", report);
            ok &= Expect(M.Abs(hard.Director.CurrentHpMult / normal.Director.CurrentHpMult - 1.7f) < 0.01f, "Hard should give enemies 70% more HP", report);
            ok &= Expect(M.Abs(nightmare.Director.CurrentHpMult / normal.Director.CurrentHpMult - 2.6f) < 0.01f, "Nightmare should give enemies 160% more HP", report);
            ok &= Expect(hard.Director.CurrentDmgMult > normal.Director.CurrentDmgMult, "Hard should hit harder", report);
            for (int k = 0; k < 4; k++) hard.Earn(1);
            ok &= Expect(hard.RunShards == 7, "fractions of shards should add up, not be lost", report);
            nightmare.Earn(10);
            ok &= Expect(nightmare.RunShards == 25, "Nightmare should pay 2.5x", report);
            Profile out_of_range = Profile.InMemory();
            out_of_range.Set("lastDifficulty", 99);
            ok &= Expect(new Run(out_of_range).Diff.Name == "Nightmare", "a bad saved value should not crash", report);
            report.AppendLine("--- Difficulty: scaling, shards, memory " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // No portal or guardian stone, a boss on schedule, a pact after it, and a saved best time.
        // Title screen pieces (user, 2026-12-10): the options file, and a run left early coming back whole.
        static bool CheckSettingsAndRunSave(StringBuilder report)
        {
            bool ok = true;
            string oldSettings = Settings.Path, oldRun = RunSave.Path;
            Settings.Reset();
            Settings.Parse("volume 0.4");
            Settings.Parse("music 7");
            Settings.Parse("effects -1");
            Settings.Parse("width 1600");
            Settings.Parse("fullscreen 1");
            Settings.Parse("levelups 9");
            Settings.Parse("volume nonsense");
            ok &= Expect(Settings.Volume == 0.4f && Settings.MusicLevel == 1 && Settings.EffectsLevel == 0 && Settings.Width == 1600 && Settings.Fullscreen && Settings.LevelUps == Settings.LevelUpNames.Length - 1, "settings should read and clamp their values", report);
            string text = Settings.Text();
            Settings.Reset();
            foreach (string line in text.Split('\n')) Settings.Parse(line);
            ok &= Expect(Settings.Text() == text && Math.Abs(Settings.MusicGain - 0.4f) < 1e-6f && Settings.EffectsGain == 0, "settings should survive a save and load", report);
            Settings.Reset();

            // A run with a bit of everything in it.
            var a = new Run();
            a.Start(Data.Partners[0]);
            Player p = a.Player;
            p.Level = 23;
            p.Xp = 17.5f;
            p.XpNext = Player.XpForLevel(23);
            p.AddItem(Array.Find(Data.Items, x => x.Id == "leech-tooth"), 1.9f);
            p.AddItem(Data.Items[0]);
            p.Picks["might"] = 3;
            p.AddStat("might", true, 0.036f);
            p.AddAlly(Data.Enemies[0]);
            p.AddDrone();
            p.Moves[0].Level = 6;
            p.Moves[0].Mods.Dmg = 1.7f;
            p.SetTemper(Data.Temper("stolid"));
            p.Moves[0].Mods.Count = 2;
            p.Moves.Add(new Move(Data.GlitchFusion.Id, Data.GlitchFusion) { Level = 2 });
            p.Fused.Add("ember-shot");
            p.Banished.Add("vitamin:jump");
            p.Evolve();
            a.Money = 321;
            a.Kills = 999;
            a.Time = 200;
            a.Heat = 0.15f;
            a.Director.T = 77;
            a.Director.Elapsed = 163;
            a.Encounters.Items[0].Used = true;
            a.Encounters.Items[2].Markup = 1.5f;
            a.Encounters.DropChest(12, -9);
            a.State = GameState.Paused;
            ok &= Expect(RunSave.InProgress(a), "a paused run should count as in progress", report);
            string saved = RunSave.Write(a);

            var b = new Run();
            RunSave.Restore(b, saved);
            string again = RunSave.Write(b);
            var first = new List<string>(saved.Split('\n'));
            var second = new List<string>(again.Split('\n'));
            first.Sort(StringComparer.Ordinal);
            second.Sort(StringComparer.Ordinal);
            string diff = "";
            for (int k = 0; k < Math.Max(first.Count, second.Count) && diff.Length == 0; k++)
            {
                string x = k < first.Count ? first[k] : "(none)", y = k < second.Count ? second[k] : "(none)";
                if (x != y) diff = x + " / " + y;
            }
            ok &= Expect(diff.Length == 0, "a continued run should save exactly as it was saved" + (diff.Length > 0 ? ": " + diff : ""), report);
            ok &= Expect(b.State == GameState.Paused && b.Player.Stage.Id == p.Stage.Id && b.Player.Moves.Count == p.Moves.Count && b.Player.Allies().Count == 1
                && Math.Abs(b.Player.Stats.Lifesteal - p.Stats.Lifesteal) < 1e-6f && b.Encounters.Items[0].Used && b.Money == 321,
                "a continued run should come back paused with its build, items, allies, gold and used chests", report);
            ok &= Expect(b.Player.Temper.Id == "stolid", "a continued run should keep its temperament", report);

            // Left after the guardian fell: the next zone.
            string swarm = saved.Replace("phase 0\n", "phase " + (int)Phase.Swarm + "\n");
            var c = new Run();
            RunSave.Restore(c, swarm);
            ok &= Expect(c.Zone == 2 && c.Director.Phase == Phase.Zone, "a run left with the portal open should continue in the next zone", report);

            bool threw = false;
            try { RunSave.Restore(new Run(), saved.Substring(0, saved.Length / 2)); } catch (FormatException) { threw = true; }
            ok &= Expect(threw, "a cut-off saved run should be refused", report);

            // The file: kept for Continue, refused when broken, gone when a new run starts or the run ends.
            string dir = Path.Combine(Path.GetTempPath(), "swarmfall-runsave-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                RunSave.Path = Path.Combine(dir, "run.txt");
                RunSave.Save(a);
                ok &= Expect(RunSave.Available && RunSave.Summary != null && RunSave.Summary.Contains("Level 23"), "a saved run should be offered on the title with a summary", report);
                var d = new Run();
                string error;
                ok &= Expect(RunSave.Continue(d, out error) && d.Player.Level == 23, "Continue Run should load the saved run", report);
                File.WriteAllText(RunSave.Path, "swarmfall-run 1\nmode 0\nend\n");
                RunSave.Refresh();
                ok &= Expect(!RunSave.Continue(new Run(), out error) && error != null && !File.Exists(RunSave.Path) && Directory.GetFiles(dir, "run.txt.unreadable-*").Length == 1, "a broken saved run should be set aside with a message", report);
                RunSave.Save(a);
                new Run().Start(Data.Partners[0]);
                ok &= Expect(!RunSave.Available && !File.Exists(RunSave.Path), "starting a new run should drop the saved one", report);
                RunSave.Save(a);
                a.OnPlayerDead();
                ok &= Expect(!File.Exists(RunSave.Path), "a run that ends should drop its save", report);
            }
            finally
            {
                RunSave.Path = oldRun;
                Settings.Path = oldSettings;
                RunSave.Refresh();
                try { Directory.Delete(dir, true); } catch (IOException) { }
            }
            report.AppendLine("--- Title: options file, Continue Run save and load " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Ground creatures must reach a player standing against a rock, and cave walls must hold the player in.
        internal static bool CheckRoutes(StringBuilder report)
        {
            bool ok = true;
            ok &= Expect(WalksTo(new Terrain(1968548809, Data.Biomes[1], 1), 67.3f, 45.9f, 76.2f, 64.1f), "a boss should reach a player beside a Moss Vault tree", report);
            ok &= Expect(WalksTo(new Terrain(3435879112, Data.Biomes[3], 1), -54.9f, -22.9f, -27.8f, -12), "a boss should reach a player at an Arid Mesas ledge", report);
            for (uint seed = 1; seed <= 10; seed++) ok &= Expect(CaveSealed(new Terrain(seed * 7919, Data.Biomes[0], 1)), "the Crystal Caves walls should have no gaps (seed " + seed * 7919 + ")", report);
            return ok;
        }

        // Walks a boss-sized body along the routes ground enemies use, for up to a minute.
        static bool WalksTo(Terrain terrain, float x, float z, float tx, float tz)
        {
            float wx = tx, wz = tz;
            for (int f = 0; f < 3600; f++)
            {
                if (M.Hypot(tx - x, tz - z) < 3) return true;
                if (f % 12 == 0 || M.Hypot(wx - x, wz - z) < 0.7f) terrain.MesaRoute(x, z, tx, tz, out wx, out wz);
                float dx = wx - x, dz = wz - z, d = M.Max(0.01f, M.Hypot(dx, dz)), y = terrain.HeightAt(x, z);
                x += dx / d * 4 / 60f;
                z += dz / d * 4 / 60f;
                terrain.PushOut(ref x, ref z, 1.2f, y);
            }
            return false;
        }

        // Floods the open floor from the first room in quarter-unit steps. The body is 0.3 wide, slimmer than the
        // player's 0.55, because being shoved can squeeze the player through a gap that is slightly too small.
        static bool CaveSealed(Terrain terrain)
        {
            const int Size = 800;
            var taken = new bool[Size * Size];
            foreach (Collider c in terrain.Colliders)
            {
                float r = c.R + 0.3f;
                for (int j = (int)((c.Z - r + 100) * 4); j <= (c.Z + r + 100) * 4; j++)
                    for (int i = (int)((c.X - r + 100) * 4); i <= (c.X + r + 100) * 4; i++)
                        if (i >= 0 && j >= 0 && i < Size && j < Size && M.Hypot(i * 0.25f - 100 - c.X, j * 0.25f - 100 - c.Z) < r) taken[j * Size + i] = true;
            }
            var open = new Queue<int>();
            LayoutRoom room = terrain.Rooms[0];
            open.Enqueue((int)((room.Z + 100) * 4) * Size + (int)((room.X + 100) * 4));
            while (open.Count > 0)
            {
                int at = open.Dequeue();
                if (taken[at]) continue;
                taken[at] = true;
                float x = at % Size * 0.25f - 100, z = at / Size * 0.25f - 100;
                // Past here the outer rim is the wall.
                if (M.Hypot(x, z) > 84) continue;
                if (terrain.LayoutClearance(x, z) < -9.5f) return false;
                open.Enqueue(at - 1);
                open.Enqueue(at + 1);
                open.Enqueue(at - Size);
                open.Enqueue(at + Size);
            }
            return true;
        }

        static bool CheckSurvival(StringBuilder report)
        {
            bool ok = true;
            Profile profile = Profile.InMemory();
            profile.Set("lastMode", 1);
            var run = new Run(profile);
            run.Start(Data.Partners[1]);
            run.GodMode = true;
            ok &= Expect(run.Mode == GameMode.Survival && run.Director.Phase == Phase.Survive, "the saved mode should be used", report);
            ok &= Expect(!run.Encounters.Items.Exists(o => o.Type == EncKind.Stone), "Survival should have no guardian stone", report);
            var bot = new Bot(run, false);
            bool sawBoss = false, sawPact = false, sawPortal = false, sawChest = false;
            int chestsAtStart = run.Encounters.Items.Count;
            for (int f = 0; f < 60 * 660; f++)
            {
                if (run.State == GameState.Choice && run.Hud.Opts != null && run.Hud.Opts.Title == "Choose a pact") sawPact = true;
                bot.Step();
                run.Frame(1 / 60f);
                run.Input.EndFrame();
                if (run.Director.Phase == Phase.Guardian) sawBoss = true;
                if (run.Pickups.HasPortal) sawPortal = true;
                if (run.Encounters.Items.Count > chestsAtStart) sawChest = true;
            }
            ok &= Expect(sawBoss && run.Time > 300, "a milestone boss should arrive after 5 minutes", report);
            ok &= Expect(sawPact, "beating a milestone should offer a pact", report);
            ok &= Expect(!sawPortal && run.Zone == 1, "Survival should stay on one map", report);
            ok &= Expect(sawChest, "chests should keep appearing", report);
            ok &= Expect(run.State != GameState.Won, "Survival should never be won", report);
            run.GodMode = false;
            run.Player.Stats.Revives = 0;
            run.Player.Hp = 1;
            run.Player.Iframes = 0;
            run.Player.Hurt(1000);
            ok &= Expect(run.State == GameState.Dead && profile.Get("survivalBest") >= 600, "dying should record the time survived", report);
            string nightFailure = NightFailure();
            ok &= Expect(nightFailure == null, "the Endless Night should end every run: " + nightFailure, report);
            report.AppendLine("--- Survival: boss, pact, chests, one map, best time (" + run.Time.ToString("0") + "s, heat " + run.Heat.ToString("0.00") + ") " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // The Endless Night must end a run, even for a very strong player. Returns null if it did.
        static string NightFailure()
        {
            Profile nightProfile = Profile.InMemory();
            nightProfile.Set("lastMode", 1);
            var nightRun = new Run(nightProfile);
            nightRun.Start(Data.Partners[1]);
            nightRun.Director.Elapsed = 2700;
            nightRun.Player.Stats.MaxHp = 5000;
            nightRun.Player.Hp = 5000;
            nightRun.Player.Stats.Regen = 20;
            nightRun.Player.Stats.Armor = 100000;
            var nightBot = new Bot(nightRun, false);
            for (int f = 0; f < 60 * 300 && nightRun.State != GameState.Dead; f++)
            {
                nightBot.Step();
                nightRun.Frame(1 / 60f);
                nightRun.Input.EndFrame();
            }
            if (nightRun.State == GameState.Dead) return null;
            return "state=" + nightRun.State + " title=" + (nightRun.Hud.Opts != null ? nightRun.Hud.Opts.Title : "none") + " cards=" + (nightRun.Hud.Opts != null ? nightRun.Hud.Opts.Cards.Count : 0) + " phase=" + nightRun.Director.Phase + " elapsed=" + (int)nightRun.Director.Elapsed + " hp=" + (int)nightRun.Player.Hp + "/" + (int)nightRun.Player.Stats.MaxHp + " revives=" + nightRun.Player.Stats.Revives + " level=" + nightRun.Player.Level + " regen=" + nightRun.Player.Stats.Regen.ToString("0.0") + " steal=" + nightRun.Player.Stats.Lifesteal.ToString("0.00") + " dead=" + nightRun.Player.IsDead + " time=" + (int)nightRun.Time;
        }

        // How far the non-dodging bot gets at each difficulty, for judging balance. Reported, never failed on.
        // Every line's stats at the maximum level, evolving as soon as it can, Even temperament, no Lab upgrades:
        // one line per path (branches and forms each get their own). Speed is shown as a multiple of the base.
        public static int RunLevel100(string path)
        {
            Player.RollTemperaments = false;
            var report = new StringBuilder("Creature,Path,HP,Might,Focus,Armor,Will,Speed\r\n");
            foreach (Partner partner in Data.Partners)
            {
                var paths = new List<Stage[]>();
                if (partner.Forms != null) foreach (Stage f in partner.Forms) { var l = new List<Stage> { f }; l.AddRange(f.Next); paths.Add(l.ToArray()); }
                else paths.Add(partner.Evolutions);
                foreach (Stage[] stages in paths)
                {
                    var run = new Run(Profile.InMemory());
                    run.Start(partner);
                    Player p = run.Player;
                    int next = 0;
                    while (p.Level < Data.StatLevel)
                    {
                        p.AddXp(p.XpNext / p.Stats.XpGain + 0.01f);
                        while (next < stages.Length && p.Level >= (next == 0 && partner.Forms != null ? partner.FormLevel : stages[next].Level))
                        {
                            if (next == 0 && partner.Forms != null) p.TakeForm(stages[0]); else p.Evolve();
                            next++;
                        }
                    }
                    var names = new List<string> { partner.Name };
                    foreach (Stage st in stages) names.Add(st.Name);
                    Stats s = p.Stats;
                    report.Append(partner.Name + "," + string.Join(" > ", names.ToArray()) + "," + Math.Round(s.MaxHp) + "," + Math.Round(s.Might) + "," + Math.Round(s.Focus) + "," + Math.Round(s.Armor) + "," + Math.Round(s.Will) + "," + (s.Speed / Data.BaseSpeed).ToString("0.00") + "\r\n");
                }
            }
            File.WriteAllText(path, report.ToString());
            return 0;
        }

        public static int RunBalance(string path)
        {
            var report = new StringBuilder();
            ReportBalance(report);
            File.WriteAllText(path, report.ToString());
            return 0;
        }

        static void ReportBalance(StringBuilder report)
        {
            report.AppendLine("--- Balance, no upgrades, bot does not dodge:");
            for (int d = 0; d < Data.Difficulties.Length; d++)
            {
                foreach (int mode in new[] { 0, 1 })
                {
                    var line = new StringBuilder("  " + Data.Difficulties[d].Name + (mode == 1 ? " Survival:" : " Classic:"));
                    foreach (Partner partner in Data.Partners)
                    {
                        if (!partner.Starter) continue;
                        Profile profile = Profile.InMemory();
                        profile.Set("lastDifficulty", d);
                        profile.Set("lastMode", mode);
                        var run = new Run(profile);
                        run.Start(partner);
                        var bot = new Bot(run, false);
                        for (int f = 0; f < 60 * 2400 && run.State != GameState.Won && run.State != GameState.Dead; f++)
                        {
                            bot.Step();
                            run.Frame(1 / 60f);
                            run.Input.EndFrame();
                        }
                        line.Append("\r\n    " + partner.Name + "=" + (run.State == GameState.Won ? "won" : run.State == GameState.Dead ? "died" : "alive") + "@" + (int)run.Time + "s L" + run.Player.Level + " hp" + (int)run.Player.Stats.MaxHp + " arm" + run.Player.Stats.Armor.ToString("0") + " might" + run.Player.Stats.Might.ToString("0.0") + " lasthit" + (int)run.Player.LastHit + " alive" + run.Enemies.Count + " hpx" + run.Director.CurrentHpMult.ToString("0.0") + " dmgx" + run.Director.CurrentDmgMult.ToString("0.0") + " heat" + run.Heat.ToString("0.00"));
                    }
                    report.AppendLine(line.ToString());
                }
            }
        }

        // Buying, costs, limits, saving, and every upgrade actually taking effect in a run.
        static bool CheckUpgrades(StringBuilder report)
        {
            bool ok = true;
            Func<string, UpgradeDef> find = id => Array.Find(Data.LabUpgrades, u => u.Id == id);
            Profile profile = Profile.InMemory();
            UpgradeDef might = find("might");

            ok &= Expect(!profile.Buy(might) && profile.Level(might) == 0, "buying with no shards should fail", report);
            profile.Add("shards", 50);
            ok &= Expect(profile.Cost(might) == 20 && profile.Buy(might), "the first level should cost 20", report);
            ok &= Expect(profile.Get("shards") == 30 && profile.Level(might) == 1, "buying should take shards and add a level", report);
            ok &= Expect(profile.Cost(might) == 30, "the next level should cost more", report);
            profile.Add("shards", 1000000);
            while (profile.Buy(might)) { }
            ok &= Expect(profile.Level(might) == might.Max, "levels should stop at the maximum", report);

            // A run with nothing bought has the base limits.
            var plain = new Run(Profile.InMemory());
            plain.Start(Data.Partners[0]);
            Stats b = plain.Player.Stats;
            ok &= Expect(b.MoveSlots == 3 && b.VitaminSlots == 3 && b.CardOptions == 3, "base slots should be 3 moves, 3 vitamins, 3 options", report);
            ok &= Expect(Upgrades.RollLevelCards(plain.Player).Count == 3, "level-ups should offer 3 cards", report);
            plain.Player.Moves.Clear();
            plain.Player.Moves.Add(new Move("droplet", Data.Move("droplet")));
            plain.Player.Moves.Add(new Move("wail", Data.Move("wail")));
            plain.Player.Moves.Add(new Move("riptide", Data.Move("riptide")));
            for (int i = 0; i < 40; i++)
            {
                ok &= Expect(!Upgrades.RollLevelCards(plain.Player).Exists(c => c.Key.StartsWith("new:")), "full slots should not offer a new move", report);
            }

            // Everything maxed, then a new run. Each upgrade should show up on the player.
            foreach (UpgradeDef u in Data.LabUpgrades)
            {
                while (profile.Buy(u)) profile.Add("shards", 1000000);
            }
            var run = new Run(profile);
            run.Start(Data.Partners[0]);
            Player p = run.Player;
            Stats s = p.Stats;
            const float single = 1.03f;
            ok &= Expect(M.Abs(s.Might - b.Might * 1.032f * single) < 0.01f && M.Abs(s.Focus - b.Focus * 1.032f * single) < 0.01f, "might and focus should be up 3.2%, then 3% (Brawn, Insight)", report);
            ok &= Expect(M.Abs(s.Will - b.Will * 1.03f * single) < 0.01f, "will should be up 3%, then 3% (Resolve)", report);
            ok &= Expect(M.Abs(s.MaxHp - (b.MaxHp + 48)) < 0.01f && M.Abs(p.Hp - s.MaxHp) < 0.01f, "max HP should be up 48, and start full", report);
            ok &= Expect(M.Abs(s.Speed - b.Speed * 1.15f) < 0.01f, "speed should be up 15%", report);
            ok &= Expect(M.Abs(s.Armor - b.Armor * 1.03f * single) < 0.01f && M.Abs(s.Regen - (b.Regen + 1)) < 0.01f, "armor (with Plating) and regen should be up", report);
            ok &= Expect(s.MoveSlots == 4 && s.VitaminSlots == 5 && s.CardOptions == 4, "slots and options should be up", report);
            ok &= Expect(p.Refreshes == 5 && p.Skips == 5 && p.Banishes == 3, "run tools should be up", report);
            ok &= Expect(s.Revives == 1, "the run should start with a revive", report);
            ok &= Expect(Upgrades.RollLevelCards(p).Count == 4, "level-ups should offer 4 cards", report);

            // Shards are earned from play, and survive a save.
            string dir = Path.Combine(Path.GetTempPath(), "swarmfall-lab-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                string path = Path.Combine(dir, "save.txt");
                Profile saved = Profile.Load(path);
                var earner = new Run(saved);
                earner.Start(Data.Partners[0]);
                earner.GodMode = true;
                Bot bot = new Bot(earner, false);
                for (int f = 0; f < 60 * 120; f++)
                {
                    bot.Step();
                    earner.Frame(1 / 60f);
                    earner.Input.EndFrame();
                }
                ok &= Expect(earner.RunShards > 0 && saved.Get("shards") == earner.RunShards, "playing should earn shards", report);
                saved.Add("shards", 500);
                saved.Buy(find("slot"));
                saved.Buy(might);
                long left = saved.Get("shards");
                saved.Save();
                Profile again = Profile.Load(path);
                ok &= Expect(again.Level(find("slot")) == 1 && again.Level(might) == 1 && again.Get("shards") == left, "upgrades and shards should survive a reload", report);
                File.WriteAllText(path, File.ReadAllText(path).Replace("upgrade.slot=1", "upgrade.slot=99"));
                ok &= Expect(Profile.Load(path).Level(find("slot")) == 1, "a level above the maximum should count as the maximum", report);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }

            report.AppendLine("--- Lab: buying, limits, every effect, earning, saving " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // A new save picks one of three starters, once. Only that one is unlocked, and old IDs carry over.
        static bool CheckLearnsetTypes(StringBuilder report)
        {
            bool ok = true;
            foreach (Partner partner in Data.Partners)
            {
                var run = new Run(); run.Start(partner); Player p = run.Player; p.Level = 100;
                ok &= Expect(Upgrades.MoveMatchesType(p, Data.Move(partner.Move)), partner.Name + " starting move must match its type", report);
                var paths = new List<Stage[]> { partner.Stages() };
                if (partner.Forms != null) foreach (Stage f in partner.Forms)
                {
                    var path = new List<Stage> { partner.Stages()[0], f }; path.AddRange(f.Next); paths.Add(path.ToArray());
                }
                foreach (Stage[] path in paths) for (int k = 0; k < path.Length; k++)
                {
                    p.Stages = path; p.StageIndex = k;
                    foreach (MoveDef move in Data.MoveList)
                        if (Upgrades.CanLearnMove(p, move)) ok &= Expect((partner.Id == "slime-basic" && k == 0) || Upgrades.MoveMatchesType(p, move), p.Stage.Name + " cannot learn off-type " + move.Name, report);
                }
            }
            Partner fox = Array.Find(Data.Partners, x => x.Id == "kitseki");
            ok &= Expect(fox.Starter && fox.Evolutions[0].Level == 16 && fox.Evolutions[1].Level == 36 && fox.Evolutions[1].AddElem == "spirit", "Kitseki evolution levels and final Spirit typing", report);
            string pathSave = Path.Combine(Path.GetTempPath(), "swarmfall-toyat-" + Guid.NewGuid().ToString("N") + ".txt");
            try {
                File.WriteAllText(pathSave, "swarmfall-save 1\nroster=\nnotified=\nlast=golem-stage-i\nstarter=golem-stage-i\nend\n");
                Profile old = Profile.Load(pathSave);
                ok &= Expect(!old.NeedsStarter && old.Owns(Array.Find(Data.Partners, x => x.Id == "golem-stage-i")), "existing Toyat starter saves remain playable", report);
            } finally { File.Delete(pathSave); }
            report.AppendLine("--- Learnsets: every evolution path, current types, Quilven exception and Toyat compatibility " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        static bool CheckStarterChoice(StringBuilder report)
        {
            bool ok = true;
            Partner[] starters = Array.FindAll(Data.Partners, x => x.Starter);
            ok &= Expect(starters.Length == 3 && starters[0].Name == "Coanitzo" && starters[1].Name == "Fugiri" && starters[2].Name == "Kitseki", "the starters should be Coanitzo, Fugiri and Kitseki, in that order", report);
            Partner furrowkit = Array.Find(Data.Partners, x => x.Id == "burrowkit");
            ok &= Expect(furrowkit != null && !furrowkit.Starter && furrowkit.Name == "Furrowkit", "Furrowkit should stay in the roster but no longer be offered as a starter", report);
            foreach (string gone in new[] { "emberkit", "tidepup", "sproutling" }) ok &= Expect(!Array.Exists(Data.Partners, x => x.Id == gone), gone + " should be gone", report);
            ok &= Expect(starters[0].Elem == "sky" && Data.Move(starters[0].Move).Elem == "sky"
                && starters[0].Evolutions[0].Id == "rafagato" && starters[0].Evolutions[0].AddElem == null
                && starters[0].Evolutions[1].Id == "borrasccoa" && starters[0].Evolutions[1].AddElem == "volt",
                "Coanitzo should start as Sky and gain Volt only as Borrasccoa", report);
            ok &= Expect(Data.Signature.ContainsKey("chichar") && Data.Signature.ContainsKey("burrowkit") && Data.Signature.ContainsKey("fugiri") && !Data.Signature.ContainsKey("emberkit") && !Data.Signature.ContainsKey("tidepup"), "signature fusions should belong to the current lines", report);
            // Select screen: the newer drawn creatures first, then enemy-backed entries and design slots.
            bool placeholderSeen = false, orderOk = true;
            foreach (Partner x in Data.Partners)
            {
                bool placeholder = Array.Exists(Data.Enemies, e => e.Id == x.Id) || x.Id.StartsWith("placeholder-", StringComparison.Ordinal);
                if (placeholder) placeholderSeen = true;
                else if (placeholderSeen) orderOk = false;
            }
            ok &= Expect(orderOk && Data.Partners[3] == furrowkit && Data.Partners[4].Id == "slime-basic", "placeholder creatures should come after the newer creatures", report);
            ok &= Expect(Data.WildDef("burrowkit") != null && Data.WildDef("chichar") != null, "Furrowkit and Chichar should be catchable in the wild", report);

            string dir = Path.Combine(Path.GetTempPath(), "swarmfall-starter-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "save.txt");
            try
            {
                Profile a = Profile.Load(path);
                ok &= Expect(a.NeedsStarter && a.OwnedCount() == 0, "a new save should have nothing unlocked", report);
                Partner kitseki = Array.Find(starters, x => x.Name == "Kitseki"), fugiri = Array.Find(starters, x => x.Name == "Fugiri");
                ok &= Expect(!a.ChooseStarter(Array.Find(Data.Partners, x => x.Id == "skitter")) && a.NeedsStarter, "only a starter can be chosen", report);
                ok &= Expect(a.ChooseStarter(kitseki) && !a.NeedsStarter, "choosing a starter should work", report);
                ok &= Expect(a.OwnedCount() == 1 && a.Owns(kitseki) && !a.Owns(fugiri), "only the chosen starter should be unlocked", report);
                ok &= Expect(!a.ChooseStarter(fugiri) && !a.Owns(fugiri), "a save can only choose once", report);

                Profile b = Profile.Load(path);
                ok &= Expect(!b.NeedsStarter && b.Owns(kitseki) && !b.Owns(fugiri) && b.LastPartner == kitseki.Id, "the choice should survive a reload", report);

                // The other starters are earned like everyone else, and can really be caught.
                ok &= Expect(!b.Ready(fugiri), "other starters should begin locked", report);
                b.Add(fugiri.ChallengeCounter, fugiri.ChallengeTarget);
                ok &= Expect(b.Ready(fugiri) && b.NextTarget() == fugiri, "another starter's challenge should make it available", report);
                var run = new Run(b);
                run.Start(kitseki);
                run.GodMode = true;
                run.Capture.SpawnWild(Data.WildDef(fugiri.Id));
                ok &= Expect(run.Capture.State == CaptureState.Roaming && run.Capture.WildName == fugiri.Name, "another starter should appear in the wild", report);
                ok &= Expect(!Array.Exists(Data.Enemies, x => x.Id == fugiri.Id), "starters should never be regular enemies", report);

                // Older saves get the window too, keep their roster, and their last partner carries over.
                File.WriteAllText(path, "swarmfall-save 1\ncounter.runs=4\nroster=skitter\nnotified=\nlast=emberkit\nend\n");
                Profile old = Profile.Load(path);
                ok &= Expect(old.Warning == null && old.NeedsStarter && old.Get("runs") == 4 && old.LastPartner == "burrowkit", "an older save should load and ask for a starter", report);
                ok &= Expect(old.Owns(Array.Find(Data.Partners, x => x.Id == "skitter")), "an older save should keep its roster", report);
                File.WriteAllText(path, "swarmfall-save 1\nroster=\nnotified=\nlast=tidepup\nstarter=nonsense\nend\n");
                Profile odd = Profile.Load(path);
                ok &= Expect(odd.LastPartner == "fugiri" && odd.NeedsStarter, "an unknown starter should ask again instead of leaving nothing playable", report);

                // A save that picked Furrowkit before Chichar replaced it keeps Furrowkit and isn't asked again.
                File.WriteAllText(path, "swarmfall-save 1\nroster=\nnotified=\nlast=burrowkit\nstarter=burrowkit\nend\n");
                Profile former = Profile.Load(path);
                ok &= Expect(!former.NeedsStarter && former.Owns(furrowkit) && former.OwnedCount() == 1 && !former.ChooseStarter(starters[0]), "a save that chose Furrowkit should keep it as its starter", report);

                File.WriteAllText(path, "swarmfall-save 1\nroster=\nnotified=\nlast=chichar\nstarter=chichar\nend\n");
                Profile formerChichar = Profile.Load(path);
                Partner chichar = Array.Find(Data.Partners, x => x.Id == "chichar");
                ok &= Expect(chichar != null && !chichar.Starter && !formerChichar.NeedsStarter && formerChichar.Owns(chichar),
                    "an existing Chichar starter save should keep Chichar", report);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
            report.AppendLine("--- Starter choice: new save, one unlock, reload, older saves " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Bachi creatures evolve by eating a caught ally or a beaten elite, after asking; the roster keeps the creature.
        // Porkcelin (user, 2026-12-11): hidden until broken, joins after a fortune spent at the stall, grows luck and
        // gold, fires bouncing coins; every item and new move rolls a rarity that luck improves.
        static bool CheckPorkcelin(StringBuilder report)
        {
            bool ok = true;
            Partner pork = Array.Find(Data.Partners, x => x.Id == "porkcelin");
            ok &= Expect(pork != null && Data.WildDef("porkcelin") != null, "porkcelin should exist", report);
            if (pork == null) return false;
            var run = new Run();
            run.Start(Data.Partners[0]);
            run.GodMode = true;
            Profile prof = run.Profile;
            ok &= Expect(!prof.Revealed(pork) && !prof.Ready(pork), "porkcelin should start hidden", report);

            // The treasure pig: runs, never hurts, and breaking it reveals the box and drops gold.
            run.State = GameState.Play;
            run.Treasure.Spawn();
            ok &= Expect(run.Treasure.Active, "a treasure porkcelin should spawn", report);
            int t = -1;
            for (int i = 0; i < run.Enemies.Count; i++) if (!run.Enemies.Dead[i] && (run.Enemies.Flags[i] & Flag.Treasure) != 0) t = i;
            ok &= Expect(t >= 0, "the treasure porkcelin should carry its flag", report);
            if (t >= 0)
            {
                int coinsBefore = run.Pickups.Items.FindAll(d => d.Kind == Pickups.Coin).Count;
                run.DamageEnemy(t, 1e7f, "basic", default(HitOpts));
                Advance(run, 2);
                ok &= Expect(prof.Get("porkcelinBroken") == 1 && prof.Revealed(pork), "breaking it should reveal porkcelin", report);
                ok &= Expect(run.Pickups.Items.FindAll(d => d.Kind == Pickups.Coin).Count >= coinsBefore + 20, "breaking it should drop a pile of gold", report);
                ok &= Expect(!prof.Owns(pork), "breaking it should not add it to the roster", report);
            }
            float rare = run.Treasure.ChanceNow;
            run.Player.Stats.Luck += 1;
            ok &= Expect(run.Treasure.ChanceNow > rare * 1.9f && rare < 0.05f, "it should be rare, and luck should raise the chance", report);
            run.Player.Stats.Luck -= 1;

            // Spending at Boarder's stall unlocks it straight onto the roster.
            prof.Add("boarderSpent", Data.PorkcelinSpend - 1);
            Advance(run, 70);
            ok &= Expect(!prof.Owns(pork), "porkcelin should wait for the whole sum", report);
            prof.Add("boarderSpent", 1);
            Advance(run, 70);
            ok &= Expect(prof.Owns(pork) && !prof.Ready(pork), "porkcelin should join once the sum is spent", report);

            // Its own run: luck and gold from the start and each level, and Spare Change.
            var own = new Run();
            own.Start(pork);
            own.GodMode = true;
            Player p = own.Player;
            float luck = p.Stats.Luck, gold = p.Stats.GoldGain;
            ok &= Expect(luck >= 0.15f && gold >= 1.15f, "porkcelin should start with extra luck and gold", report);
            ok &= Expect(p.Moves.Count == 1 && p.Moves[0].Id == "spare-change", "porkcelin should start with Spare Change", report);
            p.AddXp(p.XpNext * 0.999f + 1);
            ok &= Expect(p.Stats.Luck > luck && p.Stats.GoldGain > gold, "luck and gold should rise with each level", report);
            string[] pool = Upgrades.PoolOf(Data.Move("spare-change"));
            ok &= Expect(pool.Length == 3 && Array.IndexOf(pool, "count") >= 0 && Array.IndexOf(pool, "cd") >= 0 && Array.IndexOf(pool, "bounce") >= 0, "spare change should level projectiles, attack speed and bounces", report);

            // A coin bounces on to a second enemy.
            own.Enemies.Clear();
            own.Projectiles.Clear();
            float px = p.X, pz = p.Z, ground = own.Terrain.HeightAt(px + 4, pz);
            int a = own.Enemies.Spawn("skitter", px + 4, pz, 50, 0);
            int b = own.Enemies.Spawn("skitter", px + 4, pz + 4, 50, 0);
            if (a >= 0 && b >= 0)
            {
                own.Enemies.Speed[a] = own.Enemies.Speed[b] = 0;
                float hpA = own.Enemies.Hp[a], hpB = own.Enemies.Hp[b];
                Shot s = own.Projectiles.Spawn();
                s.X = px + 2; s.Z = pz; s.Y = own.Enemies.Y[a] + 0.6f;
                s.Vx = 20; s.Vz = 0; s.Life = 2; s.Dmg = 5; s.Elem = "stone"; s.Color = 0xffd24a; s.Bounce = 1; s.Coins = true;
                for (int f = 0; f < 60; f++) { own.Enemies.Update(1 / 60f); own.Projectiles.Update(1 / 60f); }
                ok &= Expect(own.Enemies.Hp[a] < hpA && own.Enemies.Hp[b] < hpB, "a coin should bounce from one enemy to the next", report);
            }

            // Luck and rarity: items and new moves roll rarities, and the strength follows.
            p.Stats.Luck = 20000;
            List<Card> items = Upgrades.RollItemCards(p, 3, 0);
            ok &= Expect(items.Count == 3 && items.TrueForAll(c => c.Tag.StartsWith("Legendary") || Player.FixedItems.Contains(c.Key.Substring(5))), "high luck should roll legendary items: " + string.Join(" | ", items.ConvertAll(c => c.Tag).ToArray()), report);
            ItemDef stone = Array.Find(Data.Items, d => d.Id == "whetstone");
            ok &= Expect(Upgrades.ItemText(stone, 2.6f).Contains("+2.1%"), "a legendary whetstone should say +2.1% might: " + Upgrades.ItemText(stone, 2.6f), report);
            float might = p.Stats.Might;
            p.AddItem(stone, 2.6f);
            ok &= Expect(Math.Abs(p.Stats.Might / might - (1 + 0.008f * 2.6f)) < 0.0001f, "a legendary whetstone should give 2.6 times the might", report);
            ItemDef boots = Array.Find(Data.Items, d => d.Id == "spring-boots");
            float jumps = p.Stats.ExtraJumps;
            p.AddItem(boots, 2.6f);
            ok &= Expect(p.Stats.ExtraJumps == jumps + 1, "whole counts like air jumps should not scale", report);
            ok &= Expect(Upgrades.ItemText(boots, 2.6f).Contains("+1 air jump") && Upgrades.ItemText(boots, 2.6f).Contains("+39%"), "spring boots text should scale jump height only: " + Upgrades.ItemText(boots, 2.6f), report);
            return ok;
        }

        static bool CheckBachibebi(StringBuilder report)
        {
            bool ok = true;
            Partner bebi = Array.Find(Data.Partners, x => x.Id == "bachibebi");
            ok &= Expect(bebi != null && Data.WildDef("shumako") != null && Data.WildDef("bachibebi") != null && Data.WildDef("ghost-flower-stage-1") != null, "bachibebi, shuma'ko and the ghost flower should exist and be catchable", report);
            if (bebi == null) return false;
            Partner ramhornP = Array.Find(Data.Partners, x => x.Id == "ramhorn");
            Partner shumakoP = Array.Find(Data.Partners, x => x.Id == "shumako");
            var run = new Run();
            run.Start(bebi);
            run.GodMode = true;
            run.Profile.AddToRoster(ramhornP);
            run.Profile.AddToRoster(shumakoP);
            Player p = run.Player;
            p.Level = 18;
            Advance(run, 3);
            ok &= Expect(p.StageIndex == 0 && run.State == GameState.Play, "without an ally to eat, bachibebi should not evolve", report);
            p.AddAlly(Data.WildDef("ramhorn"));
            Advance(run, 2);
            ok &= Expect(run.State == GameState.Choice && run.Hud.Opts.Cards.Count == 1 && run.Hud.Opts.CloseLabel == "Not now", "a ramhorn ally should bring up the choice to eat it", report);
            run.Hud.CloseButton();
            run.CloseChoice();
            Advance(run, 3);
            ok &= Expect(p.StageIndex == 0 && p.Allies().Count == 1 && run.State == GameState.Play, "saying not now should keep the ally and not ask again at once", report);
            p.Level = 19;
            Advance(run, 2);
            ok &= Expect(run.State == GameState.Choice, "it should ask again at the next level", report);
            run.Hud.ChooseCard(0);
            Advance(run, 2);
            ok &= Expect(p.Stage.Name == "Rambachious" && p.Elem == "basic" && p.SecondElem == "fire", "eating ramhorn should give Rambachious (Basic/Flame)", report);
            ok &= Expect(p.Allies().Count == 0 && run.Profile.Owns(ramhornP), "the ramhorn ally should be used up, but stay on the roster", report);
            p.Level = 40;
            Advance(run, 3);
            ok &= Expect(p.Stage.Name == "Rambachious", "rambachious should wait for a shuma'ko ally", report);
            p.AddAlly(Data.WildDef("shumako"));
            Advance(run, 2);
            if (run.State == GameState.Choice) run.Hud.ChooseCard(0);
            Advance(run, 2);
            ok &= Expect(p.Stage.Name == "Rambachi'ko" && p.Elem == "fire" && p.SecondElem == "spirit" && run.Profile.Owns(shumakoP), "eating shuma'ko should give Rambachi'ko (Flame/Spirit)", report);

            // The other way round: shuma'ko first, then ramhorn.
            var other = new Run();
            other.Start(bebi);
            other.GodMode = true;
            Player q = other.Player;
            q.Level = 16;
            // A beaten elite Shuma'ko counts as food, and a Ramhorn elite is recorded for later.
            int elite = other.Enemies.Spawn("shumako", q.X + 4, q.Z, 1, 1, Flag.Elite);
            Advance(other, 1);
            other.Enemies.Hit(elite, 1e7f, null, default(HitOpts));
            Advance(other, 2);
            ok &= Expect(q.Meals.ContainsKey("shumako") && q.Meals["shumako"] == 1 && q.Allies().Count == 0, "beating an elite shuma'ko should give bachibebi a meal", report);
            if (other.State == GameState.Choice) other.Hud.ChooseCard(0);
            Advance(other, 2);
            ok &= Expect(q.Stage.Name == "Shumobachi" && q.SecondElem == "spirit" && q.Meals["shumako"] == 0, "eating the beaten shuma'ko should give Shumobachi (Basic/Spirit)", report);
            var sleachRun = new Run();
            sleachRun.Start(Array.Find(Data.Partners, x => x.Id == "sleach"));
            ok &= Expect(!sleachRun.Player.Eats("ramhorn") && !sleachRun.Player.Eats("shumako") && q.Eats("ramhorn"), "only the bachi creatures should eat", report);
            q.Level = 36;
            q.AddAlly(Data.WildDef("ramhorn"));
            Advance(other, 2);
            if (other.State == GameState.Choice) other.Hud.ChooseCard(0);
            Advance(other, 2);
            ok &= Expect(q.Stage.Name == "Rambachi'ko" && q.Elem == "fire" && q.SecondElem == "spirit", "shumobachi should also end as Rambachi'ko", report);
            report.AppendLine("--- Bachibebi: evolves by eating allies, asks first, both paths meet " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Guwug branches at level 16 by whichever of Focus, Might or Armor grew most, then follows that branch.
        static bool CheckGuwugBranches(StringBuilder report)
        {
            bool ok = true;
            Partner guwug = Array.Find(Data.Partners, x => x.Id == "guwug");
            ok &= Expect(guwug != null && guwug.Forms.Length == 3 && Data.WildDef("guwug") != null, "guwug should exist with 3 branches and be catchable", report);
            if (guwug == null) return false;
            string[,] cases = { { "focus", "Wuguun", "Jingu", "spirit" }, { "might", "Gushe", "Jiangu", "iron" }, { "armor", "Xigu", "Jugu", "stone" } };
            for (int c = 0; c < 3; c++)
            {
                var run = new Run();
                run.Start(guwug);
                run.GodMode = true;
                Player p = run.Player;
                if (cases[c, 0] == "armor") p.AddStat("armor", false, 3); else p.AddStat(cases[c, 0], true, 0.3f);
                p.Level = 15;
                Advance(run, 2);
                ok &= Expect(p.StageIndex == 0, "guwug should not branch before level 16", report);
                p.Level = 16;
                Advance(run, 2);
                if (run.State == GameState.Choice) run.Hud.ChooseCard(0);
                ok &= Expect(p.Stage.Name == cases[c, 1] && p.Elem == "basic" && p.SecondElem == "venom", cases[c, 0] + " growing most should give " + cases[c, 1] + " (Basic/Toxic)", report);
                p.Level = 40;
                Advance(run, 3);
                if (run.State == GameState.Choice) run.Hud.ChooseCard(0);
                if (cases[c, 2] == null) ok &= Expect(p.Stage.Name == cases[c, 1] && p.StageIndex == 1, cases[c, 1] + " should have no later stage yet", report);
                else ok &= Expect(p.Stage.Name == cases[c, 2] && p.Elem == cases[c, 3] && p.SecondElem == "venom", cases[c, 1] + " should carry on into " + cases[c, 2], report);
            }
            // Equal stats (the even base, or the same amount added to Might and Armor) are settled at random.
            var tie = new Run();
            tie.Start(guwug);
            var none = new HashSet<string>();
            for (int k = 0; k < 90; k++) none.Add(tie.Player.PickForm().Name);
            ok &= Expect(none.Count == 3, "with no growth any branch should come up", report);
            tie.Player.AddStat("might", false, 2);
            tie.Player.AddStat("armor", false, 2);
            var two = new HashSet<string>();
            for (int k = 0; k < 90; k++) two.Add(tie.Player.PickForm().Name);
            ok &= Expect(two.Count == 2 && two.Contains("Gushe") && two.Contains("Xigu"), "+2 might and +2 armor should tie", report);
            report.AppendLine("--- Guwug branches: by stat growth, ties random, each line continues " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Personalized creatures (user, 2026-12-11): each line's favourite moves are real, learnable by some stage of
        // the line, and offered more often than the rest.
        static bool CheckPreferred(StringBuilder report)
        {
            bool ok = true;
            foreach (var kv in Data.Preferred)
            {
                Partner partner = Array.Find(Data.Partners, x => x.Id == kv.Key);
                ok &= Expect(partner != null, "favourites for " + kv.Key + " should belong to a creature", report);
                if (partner == null) continue;
                var types = new HashSet<string> { partner.Elem };
                if (partner.Elem2 != null) types.Add(partner.Elem2);
                foreach (Stage st in partner.AllStages()) { if (st.Elem != null) types.Add(st.Elem); if (st.AddElem != null) types.Add(st.AddElem); }
                foreach (string id in kv.Value)
                {
                    MoveDef d = Array.Find(Data.MoveList, m => m.Id == id);
                    ok &= Expect(d != null && d.Signature == null && !d.QuilvenLineOnly && types.Contains(d.Elem), partner.Name + "'s favourite " + id + " should be a move one of its types can learn", report);
                }
            }
            Partner chichar = Array.Find(Data.Partners, x => x.Id == "chichar");
            var run = new Run();
            run.Start(chichar);
            int favourite = 0, other = 0;
            for (int k = 0; k < 3000; k++)
            {
                foreach (Card c in Upgrades.RollLevelCards(run.Player))
                {
                    if (c.Key == "new:chain-lightning") { favourite++; ok &= Expect(c.Tag.Contains("Favourite"), "a favourite move's card should say so", report); }
                    if (c.Key == "new:zip-jab") { other++; ok &= Expect(!c.Tag.Contains("Favourite"), "other moves' cards should not say Favourite", report); }
                }
                if (!ok) break;
            }
            ok &= Expect(other > 50 && favourite > other * 1.8f, "Chain Lightning (favourite) should be offered well over Zip Jab: " + favourite + " vs " + other, report);
            report.AppendLine("--- Personalized creatures: favourite moves " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Growth per level along each line's lean, and the run's temperament (user, 2026-12-11).
        static bool CheckGrowth(StringBuilder report)
        {
            bool ok = true;
            var stageIds = new HashSet<string>();
            foreach (Partner partner in Data.Partners) foreach (Stage st in partner.AllStages()) stageIds.Add(st.Id);
            foreach (string id in Data.Leans.Keys) ok &= Expect(stageIds.Contains(id), "the lean for " + id + " should belong to a real stage", report);
            ok &= Expect(Data.Temperaments.Length == 13 && Data.Temper("brash").Up == "might" && Data.Temper("brash").Down == "focus", "there should be 13 temperaments, Brash raising Might and lowering Focus", report);

            Partner chichar = Array.Find(Data.Partners, x => x.Id == "chichar");
            var run = new Run();
            run.Start(chichar);
            Player p = run.Player;
            ok &= Expect(p.Temper.Id == "even" && M.Abs(p.Stats.Might - chichar.Might) < 0.01f, "a self-test run should start Even, at base stats", report);
            p.SetTemper(Data.Temper("brash"));
            ok &= Expect(M.Abs(p.Stats.Might - chichar.Might * 1.1f) < 0.01f && M.Abs(p.Stats.Focus - chichar.Focus * 0.9f) < 0.01f && M.Abs(p.Stats.Armor - chichar.Armor) < 0.01f, "Brash should give +10% Might and -10% Focus", report);
            p.SetTemper(Data.Temper("intense"));
            ok &= Expect(M.Abs(p.Stats.Might - chichar.Might) < 0.01f && M.Abs(p.Stats.Focus - chichar.Focus * 1.1f) < 0.01f && M.Abs(p.Stats.Will - chichar.Will * 0.9f) < 0.01f, "changing to Intense should undo Brash", report);
            float focus = p.Stats.Focus, might = p.Stats.Might, armor = p.Stats.Armor, will = p.Stats.Will, hp = p.Stats.MaxHp;
            p.AddXp(p.XpNext / p.Stats.XpGain + 0.01f);
            ok &= Expect(p.Level == 2, "one level should be gained", report);
            ok &= Expect(M.Abs(p.Stats.Focus - (focus + chichar.Focus * 0.0066f)) < 0.01f && M.Abs(p.Stats.Might - (might + chichar.Might * 0.0018f)) < 0.01f && M.Abs(p.Stats.Armor - armor) < 0.01f
                && M.Abs(p.Stats.Will - (will - chichar.Will * 0.003f)) < 0.01f && M.Abs(p.Stats.MaxHp - (hp + chichar.MaxHp * 0.004f)) < 0.01f,
                "Chichar (Speed and Focus, then Might) should gain 0.36% of base Focus +0.3% Intense, 0.18% Might, Will -0.3% Intense, 0.4% HP, no Armor", report);

            // Each stage grows its own way (user, 2026-12-11): Chichar Speed and Focus then Might, Bijiban evenly, Chamzahar Might and Speed then Focus.
            var staged = new Run();
            staged.Start(chichar);
            Player c = staged.Player;
            float sp = c.Stats.Speed;
            c.AddXp(c.XpNext / c.Stats.XpGain + 0.01f);
            ok &= Expect(M.Abs(c.Stats.Speed - (sp + Data.BaseSpeed * 0.0036f)) < 0.001f, "Chichar should gain 0.36% of base speed a level", report);
            c.Evolve();
            float[] before = { c.Stats.Might, c.Stats.Focus, c.Stats.Armor, c.Stats.Will, c.Stats.Speed };
            c.AddXp(c.XpNext / c.Stats.XpGain + 0.01f);
            ok &= Expect(c.Stage.Id == "bijiban" && M.Abs(c.Stats.Might - before[0] - chichar.Might * 0.00225f) < 0.001f && M.Abs(c.Stats.Focus - before[1] - chichar.Focus * 0.00225f) < 0.001f
                && M.Abs(c.Stats.Armor - before[2] - chichar.Armor * 0.00225f) < 0.001f && M.Abs(c.Stats.Will - before[3] - chichar.Will * 0.00225f) < 0.001f && M.Abs(c.Stats.Speed - before[4]) < 0.001f,
                "Bijiban should grow Might, Focus, Armor and Will evenly and Speed not at all", report);
            c.Evolve();
            before = new[] { c.Stats.Might, c.Stats.Focus, c.Stats.Armor, c.Stats.Will, c.Stats.Speed };
            c.AddXp(c.XpNext / c.Stats.XpGain + 0.01f);
            ok &= Expect(c.Stage.Id == "chamzahar" && M.Abs(c.Stats.Might - before[0] - chichar.Might * 0.0036f) < 0.001f && M.Abs(c.Stats.Focus - before[1] - chichar.Focus * 0.0018f) < 0.001f
                && M.Abs(c.Stats.Armor - before[2]) < 0.001f && M.Abs(c.Stats.Will - before[3]) < 0.001f && M.Abs(c.Stats.Speed - before[4] - Data.BaseSpeed * 0.0036f) < 0.001f,
                "Chamzahar should grow 40% of its budget each in Might and Speed and 20% in Focus", report);
            // Single-stage creatures, Sleach and Quilven grow evenly to their level-100 values (user, 2026-12-14).
            foreach (Partner one in Data.Partners)
            {
                if (Data.Changes(one) == 0) ok &= Expect(Data.Level100.ContainsKey(one.Id), one.Name + " never evolves, so it should have level-100 values", report);
                float[] goal;
                if (!Data.Level100.TryGetValue(one.Id, out goal)) continue;
                var lr = new Run();
                lr.Start(one);
                Player lp = lr.Player;
                float startFocus = lp.Stats.Focus;
                lp.AddXp(lp.XpNext / lp.Stats.XpGain + 0.01f);
                ok &= Expect(M.Abs(lp.Stats.Focus - startFocus - (goal[2] - one.Focus) / (Data.StatLevel - 1)) < 0.01f, one.Name + " should gain a 99th of its Focus gap a level", report);
                while (lp.Level < Data.StatLevel) lp.AddXp(lp.XpNext / lp.Stats.XpGain + 0.01f);
                ok &= Expect(M.Abs(lp.Stats.MaxHp - goal[0]) < 0.05f && M.Abs(lp.Stats.Might - goal[1]) < 0.05f && M.Abs(lp.Stats.Focus - goal[2]) < 0.05f && M.Abs(lp.Stats.Armor - goal[3]) < 0.05f && M.Abs(lp.Stats.Will - goal[4]) < 0.05f,
                    one.Name + " should reach its level-100 values at 100", report);
            }
            foreach (string[] path in new[] { new[] { "sleach", "" }, new[] { "slime-basic", "slime-flame" }, new[] { "slime-basic", "slime-iron" } })
            {
                Partner line = Array.Find(Data.Partners, x => x.Id == path[0]);
                var lr = new Run();
                lr.Start(line);
                Player lp = lr.Player;
                Stage last = null;
                while (lp.Level < Data.StatLevel)
                {
                    lp.AddXp(lp.XpNext / lp.Stats.XpGain + 0.01f);
                    if (line.Forms != null && lp.StageIndex == 0 && lp.Level >= line.FormLevel) lp.TakeForm(Array.Find(line.Forms, f => f.Id == path[1]));
                    else if (line.Forms == null && lp.StageIndex + 1 < lp.Stages.Length && lp.Level >= lp.Stages[lp.StageIndex + 1].Level) lp.Evolve();
                }
                last = lp.Stage;
                float[] goal = Data.Level100[last.Id];
                float[] got = { lp.Stats.MaxHp, lp.Stats.Might, lp.Stats.Focus, lp.Stats.Armor, lp.Stats.Will };
                bool close = true;
                for (int i = 0; i < 5; i++) close &= M.Abs(got[i] - goal[i]) < (line.Forms != null ? 3 : 0.5f);
                ok &= Expect(close, last.Name + " should end near its level-100 values: " + string.Join("/", Array.ConvertAll(got, x => x.ToString("0.0"))), report);
            }
            // The level-up setting (user, 2026-12-14): auto-pick or gold, past level 100 or always.
            int[][] modes = { new[] { 2, 100 }, new[] { 1, 100 }, new[] { 1, 50 }, new[] { 4, 50 } };
            foreach (int[] mode in modes)
            {
                Settings.LevelUps = mode[0];
                // Skitter never evolves, so no evolution choice gets in the way.
                var ur = new Run();
                ur.Start(Array.Find(Data.Partners, x => x.Id == "skitter"));
                ur.GodMode = true;
                Player up = ur.Player;
                up.Level = mode[1];
                int money = ur.Money, moves = up.Moves.Count, moveLevels = 0;
                float stats = up.Stats.Might + up.Stats.Focus + up.Stats.Armor + up.Stats.Will + up.Stats.MaxHp + up.Stats.Haste + up.Stats.Speed + up.Stats.Area;
                foreach (Move m in up.Moves) moveLevels += m.Level;
                up.AddXp(up.XpNext / up.Stats.XpGain + 0.01f);
                Advance(ur, 3);
                int after = 0;
                foreach (Move m in up.Moves) after += m.Level;
                bool asked = ur.State == GameState.Choice;
                float statsAfter = up.Stats.Might + up.Stats.Focus + up.Stats.Armor + up.Stats.Will + up.Stats.MaxHp + up.Stats.Haste + up.Stats.Speed + up.Stats.Area;
                if (mode[0] == 1 && mode[1] == 50) ok &= Expect(asked && ur.Hud.Opts != null && ur.Hud.Opts.Title == "Level 51", "auto-pick past 100 should still ask at level 51", report);
                else if (mode[0] == 1) ok &= Expect(!asked && (up.Moves.Count > moves || after > moveLevels || statsAfter != stats), "auto-pick should take a card past level 100 without asking", report);
                else ok &= Expect(!asked && ur.Money >= money + 20 && up.Moves.Count == moves && after == moveLevels, "the gold setting should give gold instead of a pick (mode " + mode[0] + ")", report);
            }
            Settings.LevelUps = 0;
            string text = Data.GrowthText(chichar);
            ok &= Expect(text.StartsWith("Grows Speed and Focus most, then Might; as Bijiban evenly; as Chamzahar Might and Speed most, then Focus"), "menus should list each stage's growth: " + text, report);
            p.Level = Data.StatLevel;
            focus = p.Stats.Focus;
            int pending = run.PendingLevels;
            p.AddXp(p.XpNext / p.Stats.XpGain + 0.01f);
            ok &= Expect(p.Level == Data.StatLevel + 1 && M.Abs(p.Stats.Focus - focus) < 0.01f && run.PendingLevels == pending + 1, "past level " + Data.StatLevel + " a run should keep levelling and getting picks, but its stats shouldn't grow", report);

            Partner skitter = Array.Find(Data.Partners, x => x.Id == "skitter");
            string[] lean = Data.LeanOf(skitter);
            ok &= Expect(lean.Length == 2 && lean[0] == "might" && lean[1] == "armor", "a line with no lean entry should lean on its two best base stats", report);

            // Guwug: its actual stats decide. Even levels leave it open, the temperament counts, more Might outweighs it.
            Partner guwug = Array.Find(Data.Partners, x => x.Id == "guwug");
            var g = new Run();
            g.Start(guwug);
            Player q = g.Player;
            for (int k = 0; k < 9; k++) q.AddXp(q.XpNext / q.Stats.XpGain + 0.01f);
            var even = new HashSet<string>();
            for (int k = 0; k < 90; k++) even.Add(q.PickForm().Name);
            ok &= Expect(even.Count == 3, "an Even Guwug's levels alone should leave every branch open", report);
            q.SetTemper(Data.Temper("studious"));
            var studious = new HashSet<string>();
            for (int k = 0; k < 30; k++) studious.Add(q.PickForm().Name);
            ok &= Expect(studious.Count == 1 && studious.Contains("Wuguun"), "a Studious Guwug (+Focus, -Might) should become Wuguun", report);
            q.AddStat("might", true, 0.25f);
            var picks = new HashSet<string>();
            for (int k = 0; k < 30; k++) picks.Add(q.PickForm().Name);
            ok &= Expect(picks.Count == 1 && picks.Contains("Gushe"), "+25% Might should outweigh a Studious temperament", report);
            report.AppendLine("--- Growth per level and temperament " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Moves added from the type designs (2026-12-09), and the Drain, Exploit, Crit and Recoil effects they use.
        // Balance rules (user, 2026-12-10): same-type bonus, cooldown floor, mega crits past
        // 100% crit, lower lifesteal, and a random stat bonus once every level-up choice is maxed.
        static bool CheckBalanceRules(StringBuilder report)
        {
            bool ok = true;
            var run = new Run();
            run.Start(Data.Partners[0]);
            Player p = run.Player;
            string own = p.Elem, other = null;
            foreach (string k in Data.Elements.Keys) if (k != p.Elem && k != p.SecondElem) { other = k; break; }
            ok &= Expect(p.SameTypeBonus(own) == 1.25f && p.SameTypeBonus(other) == 1, "a move of the creature's own type should hit 25% harder, others normally", report);

            var quick = new Move("ember-shot", Data.Move("ember-shot"));
            p.Stats.Haste = 1000;
            ok &= Expect(Moves.Cooldown(quick, p.Stats) == Moves.MinCooldown, "attack speed should not push a cooldown under 0.12 s", report);
            p.Stats.Haste = 1;
            ok &= Expect(Math.Abs(Moves.Cooldown(quick, p.Stats) - quick.Def.Cd) < 0.0001f, "a normal cooldown should be unchanged", report);

            Enemies e = run.Enemies;
            int a = e.Spawn("skitter", p.X + 40, p.Z, 100, 1), b = e.Spawn("skitter", p.X - 40, p.Z, 100, 1);
            p.Stats.Crit = 1;
            float ha = e.Hp[a];
            run.DamageEnemy(a, 50, "basic", default(HitOpts));
            float critHit = ha - e.Hp[a];
            p.Stats.Crit = 2;
            float hb = e.Hp[b];
            run.DamageEnemy(b, 50, "basic", default(HitOpts));
            float megaHit = hb - e.Hp[b];
            report.AppendLine("    crit hit " + critHit + ", mega hit " + megaHit);
            ok &= Expect(critHit > 0 && Math.Abs(megaHit - critHit * 2) < 0.01f * critHit, "at 200% crit every hit should be a mega crit, twice a crit (x4 at base)", report);
            ok &= Expect(Math.Abs(p.Stats.CritDmg * Run.MegaCritMult - 4) < 0.001f, "a mega crit should be x4 with base crit damage", report);

            p.Stats.Crit = 0;
            ItemDef tooth = Array.Find(Data.Items, x => x.Id == "leech-tooth");
            ok &= Expect(tooth != null && tooth.Rolled && Math.Abs(tooth.Stats[0].Value * tooth.Max - 0.1f) < 1e-6f, "five Common Leech Teeth should give 10% lifesteal", report);
            float ls = p.Stats.Lifesteal;
            p.AddItem(tooth, Data.Rarities[3].Mult);
            ok &= Expect(Math.Abs(p.Stats.Lifesteal - ls - 0.02f * 2.6f) < 1e-6f, "a Legendary Leech Tooth should give 2.6 times a Common one", report);
            bool sawRare = false;
            for (int k = 0; k < 400 && !sawRare; k++)
                foreach (Card c in Upgrades.RollItemCards(p, 3, 1)) if (c.Key == "item:leech-tooth" && !c.Tag.StartsWith("Common")) sawRare = c.Desc.Contains("%") && !c.Desc.Contains("{");
            ok &= Expect(sawRare, "Leech Tooth should be offered at rarer rolls with its amount shown", report);
            p.Stats.Lifesteal = ls;
            ok &= Expect(Math.Abs(Data.Move("sap-bite").St.Drain - 0.15f) < 1e-6f, "Sap Bite should heal 15% of its damage", report);
            p.Stats.Lifesteal = 0.025f;
            p.Hp = p.Stats.MaxHp * 0.5f;
            float before = p.Hp, hpA = e.Hp[a];
            run.DamageEnemy(a, 50, "basic", default(HitOpts));
            float dealt = hpA - e.Hp[a];
            ok &= Expect(Math.Abs(p.Hp - before - dealt * 0.025f) < 0.01f, "lifesteal should heal its share of the damage with no cap", report);

            var stats = new List<string>();
            foreach (PassiveDef d in Data.Passives) stats.Add(d.Stat);
            var was = new float[stats.Count];
            for (int k = 0; k < stats.Count; k++) was[k] = p.Stats.Get(stats[k]);
            string text = Upgrades.MaxedBonus(p);
            int changed = 0;
            for (int k = 0; k < stats.Count; k++) if (p.Stats.Get(stats[k]) != was[k]) changed++;
            ok &= Expect(!string.IsNullOrEmpty(text) && changed == 1, "a maxed level-up should raise exactly one random stat", report);
            int xpPicks = 0;
            for (int k = 0; k < 600; k++)
            {
                float xp = p.Stats.XpGain;
                Upgrades.MaxedBonus(p);
                if (p.Stats.XpGain != xp) xpPicks++;
            }
            ok &= Expect(xpPicks > 15, "XP gain should be in the maxed level-up pool (" + xpPicks + " of 600)", report);

            p.Stats.JumpHeight = 1.9f;
            p.JumpBank = 0;
            float jumps = p.Stats.ExtraJumps;
            p.AddStat("jumpHeight", false, 0.3f);
            ok &= Expect(p.Stats.JumpHeight == Player.JumpCap && Math.Abs(p.JumpBank - 0.2f) < 1e-4f && p.Stats.ExtraJumps == jumps, "jump height should stop at 200% and bank the rest", report);
            p.AddStat("jumpHeight", false, 0.9f);
            ok &= Expect(p.Stats.JumpHeight == Player.JumpCap && p.Stats.ExtraJumps == jumps + 1 && Math.Abs(p.JumpBank - 0.1f) < 1e-4f, "each 100% past the jump cap should give an air jump", report);
            report.AppendLine("--- Balance: same-type bonus, cooldown floor, mega crits, lifesteal, maxed level-ups " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        static bool CheckTypeDesignMoves(StringBuilder report)
        {
            bool ok = true;
            string[,] moves = { { "sap-bite", "leaf" }, { "seed-bomb", "leaf" }, { "hex", "spirit" }, { "steady-strike", "basic" }, { "surge", "water" }, { "flare-charge", "fire" }, { "chain-lightning", "volt" }, { "rockslide", "stone" }, { "pinpoint", "iron" }, { "toxic-bite", "venom" }, { "fester", "venom" }, { "gust", "sky" }, { "swoop", "sky" } };
            for (int k = 0; k < moves.GetLength(0); k++)
            {
                MoveDef d = Array.Find(Data.MoveList, x => x.Id == moves[k, 0]);
                ok &= Expect(d != null && d.Elem == moves[k, 1] && d.Signature == null, moves[k, 0] + " should exist as a learnable " + moves[k, 1] + " move", report);
            }
            var run = new Run();
            run.Start(Data.Partners[0]);
            Player p = run.Player;
            p.Stats.Crit = 0;
            Enemies e = run.Enemies;
            int plain = e.Spawn("skitter", p.X + 40, p.Z, 1000, 1), marked = e.Spawn("skitter", p.X - 40, p.Z, 1000, 1);
            e.SlowT[marked] = 5;
            ok &= Expect(!e.HasStatus(plain) && e.HasStatus(marked), "a slowed enemy should count as having a status", report);
            HitOpts exploit = HitOpts.From(Data.Move("hex").St);
            float h0 = e.Hp[plain], h1 = e.Hp[marked];
            run.DamageEnemy(plain, 5, "basic", exploit);
            run.DamageEnemy(marked, 5, "basic", exploit);
            float lostPlain = h0 - e.Hp[plain], lostMarked = h1 - e.Hp[marked];
            ok &= Expect(lostPlain > 0 && Math.Abs(lostMarked - lostPlain * 2) < 0.01f, "Hex should do double damage to an enemy with a status", report);
            p.Hp = p.Stats.MaxHp * 0.5f;
            float before = p.Hp;
            run.DamageEnemy(plain, 5, "basic", HitOpts.From(Data.Move("sap-bite").St));
            ok &= Expect(p.Hp > before, "Sap Bite should heal you for part of its damage", report);
            ok &= Expect(Math.Abs(HitOpts.From(Data.Move("pinpoint").St).CritBonus - 0.25f) < 0.001f, "Pinpoint should add 25% crit chance", report);
            var charge = new Move("flare-charge", Data.Move("flare-charge"));
            p.Hp = p.Stats.MaxHp;
            p.FacingX = 1; p.FacingZ = 0;
            ok &= Expect(Moves.Fire(run, charge), "Flare Charge should fire", report);
            ok &= Expect(Math.Abs(p.Hp - p.Stats.MaxHp * 0.97f) < 0.01f, "Flare Charge should cost a flat 3% of max HP", report);
            p.Hp = 1;
            p.SlideCd = 0; p.SlideT = 0;
            Moves.Fire(run, charge);
            ok &= Expect(p.Hp == 1, "recoil should never take you below 1 HP", report);
            report.AppendLine("--- Type design moves: 13 new moves, Drain, Exploit, Crit and flat recoil " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Each screen has its song: the title and menus, then each area's song loops until the next area.
        // Every song should loop without a click or a drop in level (user, 2026-12-10): the step from the last sample
        // to the loop point is no bigger than the song's own sharpest steps, and the half second either side of the
        // seam is about as loud.
        static bool CheckMusicLoops(StringBuilder report)
        {
            bool ok = true;
            var songs = new List<string> { Data.MenuMusic };
            foreach (Biome b in Data.Biomes) if (!songs.Contains(b.Music)) songs.Add(b.Music);
            foreach (string song in songs)
            {
                int ch, hz;
                short[] s;
                using (Stream stream = Music.Open(song))
                {
                    ok &= Expect(stream != null, song + " should be found", report);
                    if (stream == null) continue;
                    s = Music.ReadSong(stream, out ch, out hz);
                }
                float before = Music.LoudnessDb(s, ch, hz);
                Music.Level(s, ch, hz, Music.TargetFor(song));
                float after = Music.LoudnessDb(s, ch, hz);
                int top = 0;
                foreach (short v in s) top = Math.Max(top, Math.Abs((int)v));
                report.AppendLine("    " + song + " loudness " + before.ToString("0.0") + " dB -> " + after.ToString("0.0") + " dB, peak " + (top / 327.67f).ToString("0") + "%");
                ok &= Expect(Math.Abs(after - Music.TargetFor(song)) < 1.5f, song + " should be levelled to " + Music.TargetFor(song) + " dB", report);
                ok &= Expect(top <= Music.Ceiling * 32767 + 1, song + " should not clip after levelling", report);
                int start = Music.PrepareLoop(s, ch, hz), last = s.Length - ch;
                var steps = new List<int>();
                for (int i = ch; i < s.Length; i += ch * 5)
                    for (int c = 0; c < ch; c++) steps.Add(Math.Abs(s[i + c] - s[i - ch + c]));
                steps.Sort();
                int sharp = steps[steps.Count * 999 / 1000], seam = 0;
                for (int c = 0; c < ch; c++) seam = Math.Max(seam, Math.Abs(s[start + c] - s[last + c]));
                // Level: the second after the seam against the second before it, next to the song's own biggest
                // changes from one second to the next.
                int second = hz * ch, quarter = second / 4;
                double lowest = double.MaxValue, highest = 0;
                for (int at = second; at + second <= s.Length; at += quarter)
                {
                    double r = Rms(s, at, at + second) / Math.Max(1, Rms(s, at - second, at));
                    lowest = Math.Min(lowest, r);
                    highest = Math.Max(highest, r);
                }
                double ratio = Rms(s, start, start + second) / Math.Max(1, Rms(s, s.Length - second, s.Length));
                report.AppendLine(string.Format("    {0}: loops at {1:0.000} s, seam step {2} (sharpest 0.1% {3}), level after/before seam {4:0.00} (song's own range {5:0.00}-{6:0.00})", song, (double)start / ch / hz, seam, sharp, ratio, lowest, highest));
                ok &= Expect(seam <= sharp, song + " should not click where it loops", report);
                ok &= Expect(ratio >= lowest * 0.9 && ratio <= highest * 1.1, song + " should keep its level across the loop", report);
            }
            return ok;
        }

        static double Rms(short[] s, int from, int to)
        {
            double sum = 0;
            for (int i = from; i < to; i++) sum += (double)s[i] * s[i];
            return Math.Sqrt(sum / Math.Max(1, to - from));
        }

        static bool CheckMusic(StringBuilder report)
        {
            bool ok = true;
            string[,] want = { { "Crystal Caves", "the-crystal-caves.wav" }, { "Moss Vault", "jungle-on-da-remix.wav" }, { "Drowned Valley", "drowned-steps.wav" }, { "Arid Mesas", "badlands-trompin.wav" } };
            for (int k = 0; k < want.GetLength(0); k++)
            {
                Biome b = Array.Find(Data.Biomes, x => x.Name == want[k, 0]);
                ok &= Expect(b != null && b.Music == want[k, 1], want[k, 0] + " should play " + want[k, 1], report);
            }
            ok &= Expect(Data.MenuMusic == "castle-type-beat.wav", "the title and menus should play Castle type beat", report);
            var run = new Run();
            ok &= Expect(Music.Shared.Wanted == Data.MenuMusic, "a new run should start on the menu song", report);
            run.Start(Data.Partners[0]);
            string first = Music.Shared.Wanted;
            ok &= Expect(Array.Exists(Data.Biomes, x => x.Music == first) && first != Data.MenuMusic, "entering a zone should switch to that area's song", report);
            run.LoadZone(2);
            ok &= Expect(Music.Shared.Wanted != first, "the next zone should switch to the next area's song", report);

            // The WAV reader, on a tiny generated file.
            string path = Path.Combine(Path.GetTempPath(), "swarmfall-music-test-" + Guid.NewGuid().ToString("N") + ".wav");
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write("RIFF".ToCharArray()); w.Write(36 + 8); w.Write("WAVE".ToCharArray());
                w.Write("fmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(48000); w.Write(48000 * 4); w.Write((short)4); w.Write((short)16);
                w.Write("data".ToCharArray()); w.Write(8); w.Write((short)100); w.Write((short)-100); w.Write((short)200); w.Write((short)-200);
            }
            int ch, hz;
            short[] s = Music.ReadWav(path, out ch, out hz);
            File.Delete(path);
            ok &= Expect(ch == 2 && hz == 48000 && s.Length == 4 && s[2] == 200 && s[3] == -200, "the WAV reader should read 16-bit PCM", report);
            ok &= CheckMusicLoops(report);
            report.AppendLine("--- Music: menu and area songs, switching, WAV reader, loop seams, levels " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // At its level the slime takes the form of its most common move type. Each form is a real, different stage.
        static bool CheckSlimeForms(StringBuilder report)
        {
            bool ok = true;
            Partner slime = Array.Find(Data.Partners, x => x.Id == "slime-basic");
            ok &= Expect(slime != null && slime.Id == "slime-basic" && slime.Forms.Length == 9 && slime.Evolutions.Length == 0, "the slime should have 9 alternative forms", report);
            string[] elems = { "fire", "water", "leaf", "volt", "stone", "iron", "venom", "spirit", "sky" };
            Stage rodney = Array.Find(slime.Forms, x => x.Id == "slime-sky");
            ok &= Expect(rodney != null && rodney.Name == "Rodney" && rodney.Blurb != null && rodney.Blurb.Contains("many posable fins"), "Rodney should retain its authored description", report);
            var seen = new HashSet<string>();
            foreach (Stage form in slime.Forms)
            {
                seen.Add(form.Elem);
                var run = new Run();
                run.Start(slime);
                run.GodMode = true;
                Player p = run.Player;
                ok &= Expect(p.Elem == "basic", "a slime should start as Basic", report);
                ok &= Expect(run.Atlas.Frame(form.Id) >= 0, form.Name + " needs art", report);
                if (form.Id == "slime-sky") ok &= Expect(run.Atlas.IsDirectional(form.Id), "Rodney should load its authored directional sheet", report);
                p.Moves.Clear();
                p.Moves.Add(new Move("quick-jab", Data.Move("quick-jab")));
                MoveDef typed = Array.Find(Data.MoveList, d => d.Elem == form.Elem && d.Signature == null);
                p.Moves.Add(new Move(typed.Id, typed));
                p.Level = 24;
                Advance(run, 2);
                ok &= Expect(run.State == GameState.Play && p.StageIndex == 0, "the slime should not change before its level", report);
                p.Level = 25;
                Advance(run, 2);
                ok &= Expect(run.State == GameState.Choice && p.StageIndex == 0 && run.Hud.Opts.CloseLabel == "Stay Quilven", "Quilven should be able to delay its evolution", report);
                run.Hud.ChooseCard(0);
                ok &= Expect(p.Stage == form && p.Elem == form.Elem && p.SecondElem == null && p.StageIndex == 1, form.Name + " should replace its type", report);
                float bonus;
                p.ElemBonus.TryGetValue(form.Elem, out bonus);
                ok &= Expect(bonus >= 0.25f, form.Name + " should boost moves of its type", report);
                p.Level = 60;
                Advance(run, 3);
                ok &= Expect(run.State != GameState.Choice || !run.Hud.Opts.Title.EndsWith("changing"), "the slime should only change once", report);
                ok &= Expect(p.Stage == form, form.Name + " should have no later stage", report);
            }
            ok &= Expect(seen.Count == 9 && Array.TrueForAll(elems, seen.Contains), "the forms should cover all 9 evolution elements", report);
            // The most common type wins, a tie is random between the tied types, and Basic moves don't count.
            var picker = new Run();
            picker.Start(slime);
            Player pp = picker.Player;
            ok &= Expect(slime.FormLevel == 25 && Array.TrueForAll(slime.Forms, f => f.Level == 25), "all Quilven forms should unlock at level 25", report);
            foreach (string elem in Data.Elements.Keys)
            {
                int starters = 0;
                foreach (string id in slime.MovePool) if (Data.Move(id).Elem == elem) starters++;
                ok &= Expect(starters == 2, "Quilven should have two starter moves for " + elem, report);
            }
            ok &= Expect(!Upgrades.CanLearnMove(pp, Data.Move("sun-shot")) && !Upgrades.CanLearnMove(pp, Data.Move("hex-smite")) && !Upgrades.CanLearnMove(pp, Data.Move("mercuric-haze")), "base Quilven should not learn stronger or early signature moves", report);
            foreach (Stage form in slime.Forms)
            {
                picker.Player.Stages = new[] { slime.Stages()[0], form };
                picker.Player.StageIndex = 1;
                foreach (MoveDef move in Data.MoveList)
                    if (Upgrades.CanLearnMove(pp, move)) ok &= Expect(move.Elem == form.Elem, form.Name + " should only learn its own type", report);
                MoveDef strong = Array.Find(Data.MoveList, d => d.Elem == form.Elem && d.Signature == null && !d.QuilvenLineOnly);
                ok &= Expect(strong != null && Upgrades.CanLearnMove(pp, strong), form.Name + " should retain access to its type's shared attacks", report);
            }
            pp.Stages = slime.Stages(); pp.StageIndex = 0;
            Action<string[]> setMoves = ids => { pp.Moves.Clear(); foreach (string id in ids) pp.Moves.Add(new Move(id, Data.Move(id))); };
            setMoves(new[] { "ember-shot", "flame-claw", "droplet" });
            for (int k = 0; k < 40; k++) ok &= Expect(pp.PickForm().Name == "Bublava", "two flame moves to one tide should give Bublava", report);
            setMoves(new[] { "ember-shot", "droplet", "quick-jab" });
            var tie = new HashSet<string>();
            for (int k = 0; k < 80; k++) tie.Add(pp.PickForm().Name);
            ok &= Expect(tie.Count == 2 && tie.Contains("Bublava") && tie.Contains("Dewdrip"), "a flame-tide tie should give either one at random", report);
            setMoves(new[] { "quick-jab", "screech" });
            var any = new HashSet<string>();
            for (int k = 0; k < 120; k++) any.Add(pp.PickForm().Name);
            ok &= Expect(any.Count >= 6, "with only basic moves any form should come up", report);
            var reward = new Run();
            reward.Start(slime);
            reward.GodMode = true;
            Player baseSlime = reward.Player;
            baseSlime.Level = 49;
            Choice wait = baseSlime.EvolutionChoice();
            ok &= Expect(wait != null && baseSlime.StageIndex == 0 && !baseSlime.Moves.Exists(m => m.Id == "mercuric-haze"), "remaining base before level 50 should not award Haze", report);
            ok &= Expect(baseSlime.EvolutionChoice() == null, "declined form should not repeatedly prompt at same level", report);
            ok &= Expect(baseSlime.EvolutionChoice(true) != null && baseSlime.StageIndex == 0, "manual evolution should reopen at same level without evolving", report);
            ok &= Expect(baseSlime.EvolutionOptions().Count == 9, "all nine forms should be available with only Basic moves", report);
            while (baseSlime.Moves.Count < baseSlime.Stats.MoveSlots) baseSlime.Moves.Add(new Move("screech", Data.Move("screech")));
            int full = baseSlime.Moves.Count;
            baseSlime.Level = 50;
            baseSlime.EvolutionChoice();
            ok &= Expect(baseSlime.Moves.Count == full + 1 && baseSlime.Moves.FindAll(m => m.Id == "mercuric-haze").Count == 1, "level 50 should grant one Haze even with full slots", report);
            baseSlime.Level = 51;
            baseSlime.EvolutionChoice().Cards[0].Run();
            ok &= Expect(baseSlime.StageIndex == 1 && baseSlime.Moves.FindAll(m => m.Id == "mercuric-haze").Count == 1, "later evolution should retain Haze without duplicates", report);
            HitOpts all = Moves.HazeEffects(0, 0, 0), none = Moves.HazeEffects(0.25f, 0.25f, 0.25f), mixed = Moves.HazeEffects(0.1f, 0.9f, 0.2f);
            ok &= Expect(all.Burn > 0 && all.Slow > 0 && all.Stun > 0 && none.Burn == 0 && none.Slow == 0 && none.Stun == 0 && mixed.Burn > 0 && mixed.Slow == 0 && mixed.Stun > 0, "Haze effects should independently use strict 25 percent thresholds", report);
            var castElems = new HashSet<string>();
            Move haze = baseSlime.Moves.Find(m => m.Id == "mercuric-haze");
            for (int k = 0; k < 160; k++) { Moves.Fire(reward, haze); castElems.Add(haze.LastCastElem); }
            ok &= Expect(castElems.Count == Data.Elements.Count, "Haze should cast all supported random elements", report);
            report.AppendLine("--- Slime forms: 9 forms, picked by move types, ties random, one change " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Locked, then challenge done, then appears in the wild, then caught and playable.
        static bool CheckRoster(StringBuilder report)
        {
            bool ok = true;
            Profile profile = Profile.InMemory();
            profile.ChooseStarter(Data.Partners[0]);
            ok &= Expect(profile.OwnedCount() == 1, "only the chosen starter should begin on the roster", report);
            foreach (Partner p in Data.Partners)
            {
                if (p == Data.Partners[0]) continue;
                ok &= Expect(!profile.Owns(p) && !profile.ChallengeDone(p), p.Name + " should begin locked", report);
                ok &= Expect(p.ChallengeCounter != null && p.ChallengeTarget > 0, p.Name + " needs a challenge", report);
                Data.Move(p.Move);
            }
            Partner chichar = null;
            foreach (Partner p in Data.Partners) if (p.Id == "chichar") chichar = p;
            ok &= Expect(profile.NextTarget() == null, "nothing should be waiting before a challenge is done", report);

            var run = new Run(profile);
            run.Start(Data.Partners[0]);
            run.GodMode = true;
            Advance(run, 2);
            ok &= Expect(profile.Get("runs") == 1, "starting a run should count", report);

            profile.Add("kills", (int)chichar.ChallengeTarget);
            ok &= Expect(profile.Ready(chichar) && profile.NextTarget() == chichar, "completing a challenge should make it available", report);
            Advance(run, 70);
            while (run.State == GameState.Choice) { run.Hud.ChooseCard(0); Advance(run, 1); }
            ok &= Expect(run.RunNews.Count == 1, "completing a challenge should be announced", report);
            int news = run.RunNews.Count;
            Advance(run, 70);
            while (run.State == GameState.Choice) { run.Hud.ChooseCard(0); Advance(run, 1); }
            ok &= Expect(run.RunNews.Count == news, "it should only be announced once", report);

            // The director brings it out by itself.
            int guard = 0;
            while (run.Capture.State == CaptureState.None && guard++ < 60 * 200)
            {
                if (run.State == GameState.Choice) run.Hud.ChooseCard(0);
                Advance(run, 1);
            }
            ok &= Expect(run.Capture.WildName == chichar.Name, "the waiting creature should be the next wild one", report);

            // Weaken and catch it, retrying after any failed throw.
            guard = 0;
            while (!profile.Owns(chichar) && guard++ < 60 * 400)
            {
                if (run.State == GameState.Choice) run.Hud.ChooseCard(0);
                float wx, wz;
                if (run.Capture.State == CaptureState.Roaming && run.Capture.Locate(out wx, out wz))
                {
                    for (int i = 0; i < run.Enemies.Count; i++) if ((run.Enemies.Flags[i] & Flag.Wild) != 0) run.Enemies.Hit(i, 1e9f, null, default(HitOpts));
                    run.Player.X = wx + 2;
                    run.Player.Z = wz;
                }
                if (run.Capture.State == CaptureState.Downed)
                {
                    run.Input.Release(GameButton.E);
                    run.Input.Press(GameButton.E);
                }
                Advance(run, 1);
            }
            ok &= Expect(profile.Owns(chichar) && profile.OwnedCount() == 2, "catching it should add it to the roster", report);
            ok &= Expect(profile.NextTarget() != chichar && !profile.Ready(chichar), "it should no longer be waiting", report);
            ok &= Expect(run.RunNews.Exists(n => n.Contains("joined")), "the end screen should mention the new member", report);

            // A roster member can be played, with its own art and starting move.
            var second = new Run(profile);
            second.Start(chichar);
            ok &= Expect(second.Player.Moves[0].Id == chichar.Move && second.Player.Stage.Id == "chichar", "the new member should be playable", report);
            ok &= Expect(second.Atlas.Frame("chichar") >= 0 && second.Enemies.Kinds.Count == Data.Enemies.Length + Data.WildOnly.Length + Data.Bosses.Length + 1, "shared art should still register every enemy", report);

            report.AppendLine("--- Roster: locked, challenge, wild, catch, playable " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Weakening, a failed throw, a catch, the ally's bonus, full slots and fleeing.
        static bool CheckCapture(StringBuilder report)
        {
            bool ok = true;
            var run = new Run();
            run.Start(Data.Partners[0]);
            run.GodMode = true;
            Player p = run.Player;
            Capture c = run.Capture;
            EnemyDef wild = Array.Find(Data.Enemies, x => x.Elem == "stone");
            float armorBefore = p.Stats.Armor;

            Func<int> wildIndex = () =>
            {
                for (int i = 0; i < run.Enemies.Count; i++) if ((run.Enemies.Flags[i] & Flag.Wild) != 0 && !run.Enemies.Dead[i]) return i;
                return -1;
            };
            Action weaken = () =>
            {
                int i = wildIndex();
                run.Enemies.Hit(i, 1e9f, null, default(HitOpts));
                p.X = run.Enemies.X[i] + 2;
                p.Z = run.Enemies.Z[i];
            };
            // Level-up screens pause the game, so answer any that open while a check is waiting.
            Action answerLevelUps = () =>
            {
                while (run.State == GameState.Choice && run.Hud.Opts != null && !run.Hud.Opts.Title.StartsWith("Caught"))
                {
                    run.Hud.ChooseCard(0);
                    Advance(run, 1);
                }
            };
            Func<int> throwUntilDone = () =>
            {
                answerLevelUps();
                run.Input.Press(GameButton.E);
                Advance(run, 1);
                run.Input.Release(GameButton.E);
                int guard = 0;
                while ((c.State == CaptureState.Throwing || c.State == CaptureState.Wobbling) && guard++ < 300)
                {
                    answerLevelUps();
                    Advance(run, 1);
                }
                return guard;
            };

            c.SpawnWild(wild);
            ok &= Expect(c.State == CaptureState.Roaming, "a wild creature should be roaming", report);
            weaken();
            ok &= Expect(c.State == CaptureState.Downed, "beating it should weaken it", report);
            int downed = wildIndex();
            ok &= Expect(downed >= 0 && !run.Enemies.Dead[downed], "a weakened creature should not be knocked out", report);
            ok &= Expect(run.Enemies.Nearest(run.Enemies.X[downed], run.Enemies.Z[downed], 0.5f) != downed, "moves should not target a weakened creature", report);

            // Keep throwing, re-weakening after any failure, until it is caught.
            int tries = 0;
            float firstChance = c.Chance();
            while (c.Caught == 0 && tries++ < 40)
            {
                throwUntilDone();
                if (c.State == CaptureState.Roaming)
                {
                    ok &= Expect(c.Chance() > firstChance, "the next throw should be easier", report);
                    weaken();
                }
            }
            ok &= Expect(c.Caught == 1, "a catch should eventually happen", report);
            ok &= Expect(p.Allies().Count == 1, "the catch should join as an ally", report);
            ok &= Expect(M.Abs(p.Stats.Armor - armorBefore * 1.018f) < 0.01f, "a stone ally should give +1.8% armor", report);

            // Fill the slots, then a third catch must offer a replacement.
            p.AddAlly(Data.Enemies[0]);
            c.SpawnWild(Data.Enemies[2]);
            weaken();
            tries = 0;
            while (c.Caught == 1 && tries++ < 40)
            {
                throwUntilDone();
                if (c.State == CaptureState.Roaming) weaken();
            }
            Advance(run, 2);
            answerLevelUps();
            Advance(run, 2);
            ok &= Expect(run.State == GameState.Choice && run.Hud.Opts != null && run.Hud.Opts.Cards.Count == 2, "full slots should offer a replacement", report);
            float armorFull = p.Stats.Armor;
            run.Hud.ChooseCard(0);
            ok &= Expect(p.Allies().Count == 2, "replacing should keep 2 allies", report);
            ok &= Expect(M.Abs(p.Stats.Armor - armorFull / 1.018f) < 0.01f, "replacing should remove the old bonus", report);

            // A weakened creature that is left alone escapes.
            int caughtBefore = c.Caught;
            c.SpawnWild(wild);
            weaken();
            p.X += 30;
            for (int f = 0; f < 60 * 13; f++)
            {
                answerLevelUps();
                Advance(run, 1);
            }
            ok &= Expect(c.State != CaptureState.Downed && c.Caught == caughtBefore, "an ignored creature should escape", report);

            report.AppendLine("--- Capture: weaken, throw, ally bonus, full slots, escape " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        // Writes a sheet where every cell shows its direction and pose, for checking the pipeline by eye.
        public static void WriteDiagnosticSheet(string path)
        {
            string[] rows = { "F", "FR", "R", "BR", "B", "BL", "L", "FL" };
            string[] poses = { "idle", "w1", "w2", "w3", "w4", "air" };
            using (var bmp = new Bitmap(Atlas.Cell * Atlas.SheetColumns, Atlas.Cell * Atlas.SheetRows, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bmp))
            using (var big = new System.Drawing.Font("Arial", 18, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var little = new System.Drawing.Font("Arial", 11, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                g.Clear(Color.Transparent);
                for (int row = 0; row < Atlas.SheetRows; row++)
                {
                    for (int col = 0; col < Atlas.SheetColumns; col++)
                    {
                        int x = col * Atlas.Cell, y = row * Atlas.Cell;
                        using (var fill = new SolidBrush(Color.FromArgb(255, 60 + row * 25, 220 - row * 20, 90 + col * 30))) g.FillEllipse(fill, x + 4, y + 8, 56, 50);
                        g.DrawString(rows[row], big, Brushes.Black, x + 14, y + 16);
                        g.DrawString(poses[col], little, Brushes.White, x + 16, y + 38);
                    }
                }
                bmp.Save(path, ImageFormat.Png);
            }
        }

        static Stream SheetStream(int w, int h, bool transparentCell)
        {
            var ms = new MemoryStream();
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Red);
                if (transparentCell)
                {
                    g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                    using (var clear = new SolidBrush(Color.Transparent)) g.FillRectangle(clear, Atlas.Cell, Atlas.Cell, Atlas.Cell, Atlas.Cell);
                }
                bmp.Save(ms, ImageFormat.Png);
            }
            ms.Position = 0;
            return ms;
        }

        static bool Rejects(string needle, Action act, StringBuilder report)
        {
            try
            {
                act();
            }
            catch (InvalidDataException e)
            {
                if (e.Message.Contains(needle)) return true;
                report.AppendLine("  wrong error: " + e.Message);
                return false;
            }
            report.AppendLine("  a bad sheet was accepted, expected: " + needle);
            return false;
        }

        // Sheet loading, rejection of bad files, atlas paging, and direction and pose selection.
        static bool CheckSheets(StringBuilder report)
        {
            bool ok = true;
            var icons = new Atlas();
            using (Stream image = SheetStream(16, 16, false)) icons.LoadIcon("test-icon", image, "test-icon.png");
            byte[] iconPage = icons.Page(0);
            ok &= Expect(iconPage[(8 * Atlas.Size + 8) * 4] == 255 && iconPage[(8 * Atlas.Size + 8) * 4 + 3] == 255 && iconPage[3] == 0, "object icons should be centered, pixel-scaled and transparent outside their bounds", report);
            ok &= Expect(!icons.IsDirectional("test-icon"), "object icons must not become creature sheets", report);
            using (Stream image = SheetStream(64, 64, false)) icons.LoadIcon("detailed-icon", image, "detailed.png");
            int detailed = icons.Frame("detailed-icon");
            ok &= Expect(iconPage[(64 + 63 * Atlas.Size + 63) * 4 + 3] == 255 && !icons.IsDirectional("detailed-icon"), "detailed 64px props should retain their full cell without becoming directional", report);
            var largeChest = new Atlas();
            using (Stream image = SheetStream(16, 16, false)) largeChest.LoadIcon("chest", image, "chest.png");
            byte[] chestPage = largeChest.Page(0);
            ok &= Expect(chestPage[3] == 255 && chestPage[(63 * Atlas.Size + 63) * 4 + 3] == 255, "chest should fill a 64 x 64 cell", report);
            ok &= Expect(chestPage[((Atlas.LayerSize * Atlas.Size) + 64) * 4 + 3] == 0, "chest outline must not spill into the neighboring icon cell", report);
            using (Stream bad = SheetStream(32, 32, false)) ok &= Rejects("16 x 16", () => icons.LoadIcon("bad-icon", bad, "bad.png"), report);
            foreach (string id in new[] { "coin", "gem", "heart", "chest", "cursed" })
            {
                using (Stream asset = typeof(Atlas).Assembly.GetManifestResourceStream("icons/" + id + ".png"))
                    ok &= Expect(asset != null, "standalone build needs embedded object icon " + id, report);
                icons.AddIcon(id, "coin", 0xffffff, 0xffffff);
                ok &= Expect(!icons.IsDirectional(id), "dataset object must remain non-directional: " + id, report);
            }
            int fullW = Atlas.Cell * Atlas.SheetColumns, fullH = Atlas.Cell * Atlas.SheetRows;
            var atlas = new Atlas();
            atlas.AddIcon("disc", "disc", 0xffffff, 0xffffff);
            atlas.LoadSheet("a", SheetStream(fullW, fullH, false), "a.png");
            int start = atlas.Frame("a");
            ok &= atlas.IsDirectional("a");

            // Facing is relative to the camera: right, forward, and the row it should pick.
            float d = 0.7071f;
            float[,] cases = { { 0, -1, 0 }, { d, -d, 1 }, { 1, 0, 2 }, { d, d, 3 }, { 0, 1, 4 }, { -d, d, 5 }, { -1, 0, 6 }, { -d, -d, 7 } };
            bool flip;
            for (int i = 0; i < 8; i++)
            {
                int frame = atlas.CreatureFrame(start, cases[i, 0], cases[i, 1], 0, false, false, out flip);
                if (frame != start + (int)cases[i, 2] * Atlas.SheetColumns || flip)
                {
                    report.AppendLine("  wrong row for direction " + i + ": frame " + (frame - start));
                    ok = false;
                }
            }
            int walk0 = atlas.CreatureFrame(start, 0, -1, 0, true, false, out flip) - start;
            int walk3 = atlas.CreatureFrame(start, 0, -1, 3.5f, true, false, out flip) - start;
            int walk4 = atlas.CreatureFrame(start, 0, -1, 4, true, false, out flip) - start;
            int air = atlas.CreatureFrame(start, 0, -1, 2, true, true, out flip) - start;
            if (walk0 != 1 || walk3 != 4 || walk4 != 1 || air != 5)
            {
                report.AppendLine("  wrong poses: " + walk0 + " " + walk3 + " " + walk4 + " " + air);
                ok = false;
            }

            ok &= Rejects("must be 384 x 512", () => atlas.LoadSheet("b", SheetStream(100, 100, false), "b.png"), report);
            ok &= Rejects("empty cell at row 1, column 1", () => atlas.LoadSheet("c", SheetStream(fullW, fullH, true), "c.png"), report);
            ok &= Rejects("not a readable image", () => atlas.LoadSheet("d", new MemoryStream(new byte[] { 1, 2, 3 }), "d.png"), report);

            // More sheets than one page holds must spill to new pages without splitting a creature.
            var paged = new Atlas();
            for (int i = 0; i < 12; i++) paged.LoadSheet("s" + i, SheetStream(fullW, fullH, false), "s.png");
            for (int i = 0; i < 12; i++)
            {
                int first = paged.Frame("s" + i);
                if (Atlas.PageOf(first) != Atlas.PageOf(first + 47))
                {
                    report.AppendLine("  sheet " + i + " was split across pages");
                    ok = false;
                }
            }
            ok &= paged.PageCount > 1;
            report.AppendLine("--- Sprite sheets: directions, poses, bad files, paging (" + paged.PageCount + " pages for 12 sheets) " + (ok ? "ok" : "FAILED"));
            return ok;
        }

        static bool CheckFusions(StringBuilder report)
        {
            var run = new Run();
            run.Start(Array.Find(Data.Partners, x => x.Id == "golem-stage-i"));
            run.Player.StageIndex = 2;
            Player p = run.Player;
            p.Moves.Clear();
            foreach (string id in new[] { "razor-seed", "spore-cloud", "skyfall", "droplet" })
            {
                var m = new Move(id, Data.Move(id));
                m.Level = 8;
                p.Moves.Add(m);
            }
            List<FusionOption> options = Moves.FusionOptions(p);
            var names = new List<string>();
            foreach (FusionOption o in options) names.Add(o.A.Def.Name + "+" + o.B.Def.Name + "=" + o.Def.Name);
            report.AppendLine("--- Fusion rules: " + string.Join(", ", names));
            bool ok = names.Contains("Razor Seed+Spore Cloud=Verdant Gale") && names.Contains("Razor Seed+Droplet=Bloom Surge");
            ok &= Expect(options.TrueForAll(o => Upgrades.MoveMatchesType(p, o.Def)), "fusion offers must match current typing", report);
            if (options.Count == 0) return false;
            Moves.Fuse(p, options[0]);
            p.AddDrone();
            run.GodMode = true;
            for (int f = 0; f < 3000; f++)
            {
                if (run.State == GameState.Choice) run.Hud.ChooseCard(0);
                run.Frame(1 / 60f);
                run.Input.EndFrame();
            }
            // Revive check.
            run.GodMode = false;
            p.Stats.Revives = 1;
            p.Hp = 1;
            p.Iframes = 0;
            p.Hurt(50);
            bool revived = !p.IsDead && p.Hp > 1 && p.Stats.Revives == 0;
            report.AppendLine("  fusion fired kills=" + run.Kills + " revived=" + revived);
            return ok && revived && run.Kills > 0;
        }
    }

    interface IFrameScript
    {
        bool BeforeFrame();
        void AfterFrame(int w, int h);
    }

    static class ScreenGrab
    {
        public static Bitmap Screen(int w, int h)
        {
            var raw = new byte[w * h * 4];
            Gl.Finish();
            Gl.ReadPixels(0, 0, w, h, Gl.RGBA, Gl.UNSIGNED_BYTE, raw);
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            var flipped = new byte[raw.Length];
            for (int y = 0; y < h; y++)
            {
                int src = (h - 1 - y) * w * 4, dst = y * w * 4;
                for (int x = 0; x < w; x++)
                {
                    flipped[dst + x * 4] = raw[src + x * 4 + 2];
                    flipped[dst + x * 4 + 1] = raw[src + x * 4 + 1];
                    flipped[dst + x * 4 + 2] = raw[src + x * 4];
                    flipped[dst + x * 4 + 3] = 255;
                }
            }
            Marshal.Copy(flipped, 0, data.Scan0, flipped.Length);
            bmp.UnlockBits(data);
            return bmp;
        }
    }

    // Plays by itself in a real window and saves screenshots of each main screen, for testing the renderer.
    sealed class ShotScript : IFrameScript
    {
        readonly Run run;
        readonly string dir;
        readonly Bot bot;
        readonly Partner partner;
        int step, frames;
        string pendingShot;

        public ShotScript(Run run, string dir, Partner partner)
        {
            this.run = run;
            this.dir = dir;
            this.partner = partner;
            bot = new Bot(run, true);
            Directory.CreateDirectory(dir);
        }

        void Next(string shot = null)
        {
            if (shot != null) pendingShot = shot;
            step++;
            frames = 0;
        }

        // Returns true when the script is finished.
        public bool BeforeFrame()
        {
            frames++;
            switch (step)
            {
                case 0:
                    // Some progress, so the shot shows every kind of card.
                    if (frames == 1)
                    {
                        run.Profile.Add("kills", 320);
                        run.Profile.Add("runs", 3);
                        run.Profile.Best("bestLevel", 18);
                        run.Profile.Add("shards", 260);
                    }
                    int index = Array.IndexOf(Data.Partners, partner);
                    int mx, my;
                    if (frames == 8)
                    {
                        // A locked creature, to show its challenge in the details panel.
                        run.Hud.RosterPoint(Array.FindIndex(Data.Partners, x => x.Id == "skitter"), out mx, out my);
                        run.Input.MouseX = mx;
                        run.Input.MouseY = my;
                        run.Input.Clicked = true;
                    }
                    if (frames == 12) pendingShot = "0-menu-locked";
                    if (frames == 20) pendingShot = "1-menu";
                    if (frames == 24)
                    {
                        run.Hud.LabTabPoint(true, out mx, out my);
                        run.Input.MouseX = mx;
                        run.Input.MouseY = my;
                        run.Input.Clicked = true;
                    }
                    if (frames == 28)
                    {
                        run.Hud.LabCardPoint(0, out mx, out my);
                        run.Input.MouseX = mx;
                        run.Input.MouseY = my;
                        run.Input.Clicked = true;
                    }
                    if (frames == 32)
                    {
                        if (run.Profile.Level(Data.LabUpgrades[0]) != 1) throw new InvalidOperationException("Clicking a Lab card did not buy it.");
                        pendingShot = "1b-lab";
                    }
                    if (frames == 36)
                    {
                        run.Hud.LabTabPoint(false, out mx, out my);
                        run.Input.MouseX = mx;
                        run.Input.MouseY = my;
                        run.Input.Clicked = true;
                    }
                    if (frames == 40)
                    {
                        run.Hud.RosterPoint(index, out mx, out my);
                        run.Input.MouseX = mx;
                        run.Input.MouseY = my;
                        run.Input.Clicked = true;
                    }
                    if (frames == 44)
                    {
                        run.Hud.StartPoint(out mx, out my);
                        run.Input.MouseX = mx;
                        run.Input.MouseY = my;
                        run.Input.Clicked = true;
                    }
                    if (frames == 48)
                    {
                        if (run.State != GameState.Play || run.Player.Partner != partner) throw new InvalidOperationException("Clicking through the roster menu did not start the game.");
                        run.GodMode = true;
                        Next();
                    }
                    return false;
                case 1:
                    bot.Step();
                    if (run.Time > 45 && run.State == GameState.Play) Next("2-play");
                    return false;
                case 2:
                    if (run.State == GameState.Choice)
                    {
                        Next("3-levelup");
                        return false;
                    }
                    bot.Step();
                    return false;
                case 3:
                    if (frames < 2) return false;
                    run.Hud.ChooseCard(0);
                    run.Pause();
                    Next("4-pause");
                    return false;
                case 4:
                    if (frames < 2) return false;
                    run.Resume();
                    run.Director.SummonGuardian(false);
                    Next();
                    return false;
                case 5:
                    bot.Step();
                    if (frames == 240)
                    {
                        run.Player.Level = Math.Max(run.Player.Level, 10);
                        Next("5-boss");
                    }
                    return false;
                case 6:
                    // Pose checks, on the real player sprite in a real fight.
                    if (run.State == GameState.Choice) run.Hud.ChooseCard(0);
                    if (frames == 2)
                    {
                        run.Input.Release(GameButton.Space);
                        run.Input.Press(GameButton.Space);
                    }
                    if (frames == 16) Next("6-airborne");
                    return false;
                case 7:
                    if (run.State == GameState.Choice) run.Hud.ChooseCard(0);
                    if (frames == 40)
                    {
                        run.Input.Press(GameButton.W);
                        run.Player.FlashT = 1;
                        Next("7-hitflash");
                    }
                    return false;
                case 8:
                    if (run.State == GameState.Choice) run.Hud.ChooseCard(0);
                    if (frames == 6)
                    {
                        run.Input.Release(GameButton.Shift);
                        run.Input.Press(GameButton.Shift);
                    }
                    if (frames == 12) Next("8-slide");
                    return false;
                case 9:
                    // Put a tall pillar directly between the camera and the player.
                    if (frames == 1)
                    {
                        Collider pillar = run.Terrain.Colliders.Find(o => o.Tall);
                        run.Player.X = pillar.X + (pillar.R + 1.5f);
                        run.Player.Z = pillar.Z;
                        run.Player.Y = run.Terrain.HeightAt(run.Player.X, run.Player.Z);
                        run.CamTx = run.Player.X;
                        run.CamTz = run.Player.Z;
                        run.CamYaw = -M.Pi / 2;
                    }
                    if (run.State == GameState.Choice) run.Hud.ChooseCard(0);
                    if (frames == 30) Next("9-camera-pillar");
                    return false;
                case 10:
                    if (frames < 2) return false;
                    run.GodMode = false;
                    run.Player.Stats.Revives = 0;
                    run.Player.Hp = 1;
                    run.Player.Iframes = 0;
                    run.Player.Hurt(100);
                    Next();
                    return false;
                case 11:
                    if (frames == 5) pendingShot = "10-end";
                    return frames > 8;
            }
            return true;
        }

        public void AfterFrame(int w, int h)
        {
            if (pendingShot == null) return;
            using (Bitmap bmp = ScreenGrab.Screen(w, h)) bmp.Save(Path.Combine(dir, pendingShot + ".png"), ImageFormat.Png);
            pendingShot = null;
        }
    }

    // Walks through a wild encounter and both evolutions in a real window, saving each step.
    // Captures the mode and difficulty buttons, the Survival HUD, a pact choice, the see-through
    // sprite in front of the player, and the Survival results screen.
    // Clicks through the first-launch window as a player would, then shows a slime choosing its form.
    sealed class StarterShotScript : IFrameScript
    {
        readonly Run run;
        readonly string dir;
        int frames;
        string pendingShot;

        public StarterShotScript(Run run, string dir)
        {
            this.run = run;
            this.dir = dir;
            Directory.CreateDirectory(dir);
        }

        void Click(int x, int y)
        {
            run.Input.MouseX = x;
            run.Input.MouseY = y;
            run.Input.Clicked = true;
        }

        public bool BeforeFrame()
        {
            frames++;
            int x, y;
            if (frames == 8) pendingShot = "0-window";
            if (frames == 12)
            {
                run.Hud.StarterConfirmPoint(out x, out y);
                Click(x, y);
            }
            if (frames == 16 && !run.Profile.NeedsStarter) throw new InvalidOperationException("Confirming with nothing picked should do nothing.");
            if (frames == 20)
            {
                run.Hud.StarterPoint(2, out x, out y);
                Click(x, y);
            }
            if (frames == 26) pendingShot = "1-picked";
            if (frames == 30)
            {
                run.Hud.StarterConfirmPoint(out x, out y);
                Click(x, y);
            }
            if (frames == 36)
            {
                if (run.Profile.StarterChoice != "kitseki" || run.Profile.OwnedCount() != 1) throw new InvalidOperationException("Clicking through the window did not unlock only Kitseki.");
                pendingShot = "2-roster";
            }
            if (frames == 44)
            {
                Partner slime = Array.Find(Data.Partners, p => p.Id == "slime-basic");
                run.Start(slime);
                run.GodMode = true;
            }
            if (frames == 120) pendingShot = "3-slime";
            if (frames == 124)
            {
                if (run.State == GameState.Choice) run.Hud.ChooseCard(0);
                run.Player.Level = 10;
            }
            if (frames > 124 && frames < 140 && run.State == GameState.Choice && !run.Hud.Opts.Title.EndsWith("changing")) run.Hud.ChooseCard(0);
            if (frames == 140) pendingShot = "4-forms";
            if (frames == 146 && run.State == GameState.Choice) run.Hud.ChooseCard(0);
            if (frames == 200) pendingShot = "5-form";
            return frames > 206;
        }

        public void AfterFrame(int w, int h)
        {
            if (pendingShot == null) return;
            using (Bitmap bmp = ScreenGrab.Screen(w, h)) bmp.Save(Path.Combine(dir, pendingShot + ".png"), ImageFormat.Png);
            pendingShot = null;
        }
    }

    sealed class ModeShotScript : IFrameScript
    {
        readonly Run run;
        readonly string dir;
        int frames, pactFrame;
        string pendingShot;

        public ModeShotScript(Run run, string dir)
        {
            this.run = run;
            this.dir = dir;
            Directory.CreateDirectory(dir);
        }

        public bool BeforeFrame()
        {
            frames++;
            if (frames == 2) { run.Mode = GameMode.Survival; run.DifficultyIndex = 1; }
            bool onPact = run.State == GameState.Choice && run.Hud.Opts != null && run.Hud.Opts.Title == "Choose a pact";
            if (onPact && pactFrame == 0) { pactFrame = frames; pendingShot = "3-pact"; }
            if (run.State == GameState.Choice && !onPact && frames < 900) run.Hud.ChooseCard(0);
            if (frames == 10) pendingShot = "0-menu-survival-hard";
            if (frames == 20)
            {
                run.Start(Data.Partners[0]);
                run.GodMode = true;
            }
            if (frames == 200) pendingShot = "1-survival-hud";
            if (frames == 210)
            {
                // A chest directly between the camera and the player.
                run.CamYaw = 0;
                run.Encounters.DropChest(run.Player.X, run.Player.Z + 5);
            }
            if (frames == 225) pendingShot = "2-see-through";
            if (frames == 230) run.Director.NextBossT = 0;
            if (frames == 240)
            {
                int boss = run.Director.BossIndex();
                if (boss < 0) throw new InvalidOperationException("The milestone boss did not arrive.");
                run.Enemies.Hit(boss, 1e9f, null, default(HitOpts));
            }
            if (frames == 900 && pactFrame == 0) throw new InvalidOperationException("The pact screen never opened.");
            if (pactFrame > 0 && frames == pactFrame + 5)
            {
                run.Hud.CloseButton();
                run.Time = 754;
                run.GodMode = false;
                run.Player.Stats.Revives = 0;
                run.Player.Iframes = 0;
                run.Player.Hurt(1e7f);
            }
            if (pactFrame > 0 && frames == pactFrame + 15) pendingShot = "4-end";
            if (pactFrame > 0 && frames > pactFrame + 20) return true;
            return false;
        }

        public void AfterFrame(int w, int h)
        {
            if (pendingShot == null) return;
            using (Bitmap bmp = ScreenGrab.Screen(w, h)) bmp.Save(Path.Combine(dir, pendingShot + ".png"), ImageFormat.Png);
            pendingShot = null;
        }
    }

    sealed class EvolutionShotScript : IFrameScript
    {
        readonly Run run;
        readonly string dir;
        readonly Partner partner;
        readonly Bot bot;
        int step, frames;
        string pendingShot;

        public EvolutionShotScript(Run run, string dir, Partner partner)
        {
            this.run = run;
            this.dir = dir;
            this.partner = partner;
            bot = new Bot(run, false);
            Directory.CreateDirectory(dir);
        }

        void Next(string shot = null)
        {
            if (shot != null) pendingShot = shot;
            step++;
            frames = 0;
        }

        int WildIndex()
        {
            Enemies e = run.Enemies;
            for (int i = 0; i < e.Count; i++) if ((e.Flags[i] & Flag.Wild) != 0 && !e.Dead[i]) return i;
            return -1;
        }

        void WeakenWild()
        {
            int i = WildIndex();
            if (i < 0) return;
            run.Enemies.Hit(i, 1e9f, null, default(HitOpts));
            run.Player.X = run.Enemies.X[i] + 3;
            run.Player.Z = run.Enemies.Z[i] + 2;
            run.Player.Y = run.Terrain.HeightAt(run.Player.X, run.Player.Z);
        }

        public bool BeforeFrame()
        {
            frames++;
            if (run.State == GameState.Choice) run.Hud.ChooseCard(0);
            Capture c = run.Capture;
            switch (step)
            {
                case 0:
                    run.Start(partner);
                    run.GodMode = true;
                    Next();
                    return false;
                case 1:
                    bot.Step();
                    if (frames == 600)
                    {
                        run.Capture.SpawnWild(Data.Enemies[4]);
                        int i = WildIndex();
                        run.Enemies.X[i] = run.Player.X + 7;
                        run.Enemies.Z[i] = run.Player.Z - 7;
                        Next();
                    }
                    return false;
                case 2:
                    if (frames == 30) Next("1-wild");
                    return false;
                case 3:
                    if (frames == 2) WeakenWild();
                    if (frames == 30) Next("2-weakened");
                    return false;
                case 4:
                    if (c.State == CaptureState.Downed)
                    {
                        run.Input.Release(GameButton.E);
                        run.Input.Press(GameButton.E);
                    }
                    else if (c.State == CaptureState.Throwing && frames > 2)
                    {
                        run.Input.Release(GameButton.E);
                        if (c.Caught == 0 && frames >= 1) Next("3-throw");
                    }
                    return false;
                case 5:
                    if (c.State == CaptureState.Wobbling && frames > 20) Next("4-wobble");
                    return false;
                case 6:
                    // Retry until it is caught, showing a break-out the first time one happens.
                    if (c.Caught > 0)
                    {
                        Next();
                        return false;
                    }
                    if (c.State == CaptureState.Roaming)
                    {
                        WeakenWild();
                    }
                    else if (c.State == CaptureState.Downed)
                    {
                        run.Input.Release(GameButton.E);
                        run.Input.Press(GameButton.E);
                    }
                    return false;
                case 7:
                    if (frames == 40) Next("5-caught");
                    return false;
                case 8:
                    bot.Step();
                    if (frames == 300)
                    {
                        run.Player.Level = Math.Max(run.Player.Level, 10);
                        Next();
                    }
                    return false;
                case 9:
                    if (frames == 14) Next("6-evolve-stage2");
                    return false;
                case 10:
                    bot.Step();
                    if (frames == 600)
                    {
                        run.Player.Level = Math.Max(run.Player.Level, 22);
                        Next();
                    }
                    return false;
                case 11:
                    if (frames == 14) Next("7-evolve-stage3");
                    return false;
                case 12:
                    bot.Step();
                    if (frames == 400)
                    {
                        run.Pause();
                        Next("8-final-pause");
                    }
                    return false;
                case 13:
                    return frames > 3;
            }
            return true;
        }

        public void AfterFrame(int w, int h)
        {
            if (pendingShot == null) return;
            using (Bitmap bmp = ScreenGrab.Screen(w, h)) bmp.Save(Path.Combine(dir, pendingShot + ".png"), ImageFormat.Png);
            pendingShot = null;
        }
    }

    // Shows one creature in the real renderer in all 8 directions and all 6 poses, as one labelled image.
    // Use it with a diagnostic sheet to check directions, or with real art to review a creature.
    sealed class TurnaroundScript : IFrameScript
    {
        const int Crop = 420, Tile = 150;
        static readonly string[] Dirs = { "front", "front-right", "right", "back-right", "back", "back-left", "left", "front-left" };
        static readonly string[] Poses = { "idle", "walk 1", "walk 2", "walk 3", "walk 4", "air" };
        readonly Run run;
        readonly string path;
        readonly Partner partner;
        readonly int stage;
        readonly Bitmap sheet = new Bitmap(Tile * 8 + 60, Tile * 6 + 20, PixelFormat.Format32bppArgb);
        int dir, pose, wait;
        bool started;

        public TurnaroundScript(Run run, string path, Partner partner, int stage)
        {
            this.stage = stage;
            this.run = run;
            this.path = path;
            this.partner = partner;
        }

        public bool BeforeFrame()
        {
            if (!started)
            {
                started = true;
                run.Start(partner);
                if (partner.Forms != null && stage > 0) { List<Stage> every = partner.AllStages(); run.Player.Stages = new[] { run.Player.Stages[0], every[Math.Min(stage, every.Count - 1)] }; }
                run.Player.StageIndex = Math.Min(stage, run.Player.Stages.Length - 1);
                run.Encounters.Items.Clear();
                run.State = GameState.Choice;
                run.Hud.Hidden = true;
                run.CamYaw = 0;
                run.CamPitch = 0.42f;
                using (var g = Graphics.FromImage(sheet))
                using (var font = new System.Drawing.Font("Arial", 11, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    g.Clear(Color.FromArgb(30, 26, 48));
                    for (int i = 0; i < 8; i++) g.DrawString(Dirs[i], font, Brushes.White, 64 + i * Tile, 3);
                    for (int i = 0; i < 6; i++) g.DrawString(Poses[i], font, Brushes.White, 4, 20 + i * Tile + 60);
                }
            }
            if (dir >= 8) return true;
            Player p = run.Player;
            float a = dir * M.Pi / 4;
            p.FacingX = M.Sin(a);
            p.FacingZ = M.Cos(a);
            p.Moving = pose >= 1 && pose <= 4;
            p.Grounded = pose != 5;
            p.Anim = pose - 0.5f;
            return false;
        }

        public void AfterFrame(int w, int h)
        {
            if (dir >= 8 || wait++ < 2) return;
            wait = 0;
            using (Bitmap screen = ScreenGrab.Screen(w, h))
            using (var g = Graphics.FromImage(sheet))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                var src = new Rectangle((w - Crop) / 2, h / 2 - Crop / 2 - 40, Crop, Crop);
                g.DrawImage(screen, new Rectangle(60 + dir * Tile, 20 + pose * Tile, Tile, Tile), src, GraphicsUnit.Pixel);
            }
            if (++pose < 6) return;
            pose = 0;
            if (++dir >= 8)
            {
                sheet.Save(path, ImageFormat.Png);
                sheet.Dispose();
            }
        }
    }
}
