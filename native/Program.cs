using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Swarmfall
{
    // The game window. It owns the OpenGL context and turns Windows events into game input.
    sealed class GameWindow : Form
    {
        const int PFD_DRAW_TO_WINDOW = 4, PFD_SUPPORT_OPENGL = 32, PFD_DOUBLEBUFFER = 1;
        IntPtr dc, rc;
        public GameInput Target;
        bool fullscreen;
        FormBorderStyle savedStyle;
        FormWindowState savedState;
        public bool Closed_;
        bool cursorHidden;

        public GameWindow()
        {
            Text = "Swarmfall Tower";
            ClientSize = new Size(1280, 760);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.Black;
            SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
            KeyPreview = true;
            FormClosed += (s, e) => Closed_ = true;
        }

        public void InitGl()
        {
            dc = Native.GetDC(Handle);
            var pfd = new PixelFormatDescriptor
            {
                nSize = (ushort)Marshal.SizeOf(typeof(PixelFormatDescriptor)),
                nVersion = 1,
                dwFlags = PFD_DRAW_TO_WINDOW | PFD_SUPPORT_OPENGL | PFD_DOUBLEBUFFER,
                cColorBits = 32,
                cDepthBits = 24,
                cAlphaBits = 8,
            };
            int format = Native.ChoosePixelFormat(dc, ref pfd);
            if (format == 0 || !Native.SetPixelFormat(dc, format, ref pfd)) throw new InvalidOperationException("This PC's graphics driver did not offer a usable OpenGL mode.");
            rc = Gl.WglCreateContext(dc);
            if (rc == IntPtr.Zero || !Gl.WglMakeCurrent(dc, rc)) throw new InvalidOperationException("Could not start OpenGL.");
            IntPtr swap = Gl.WglGetProcAddress("wglSwapIntervalEXT");
            if (swap != IntPtr.Zero) ((Native.SwapInterval)Marshal.GetDelegateForFunctionPointer(swap, typeof(Native.SwapInterval)))(1);
        }

        public void Present() { Native.SwapBuffers(dc); }

        static GameButton MapKey(Keys key)
        {
            switch (key)
            {
                case Keys.A: return GameButton.A;
                case Keys.D: return GameButton.D;
                case Keys.W: return GameButton.W;
                case Keys.S: return GameButton.S;
                case Keys.Left: return GameButton.Left;
                case Keys.Right: return GameButton.Right;
                case Keys.Up: return GameButton.Up;
                case Keys.Down: return GameButton.Down;
                case Keys.ShiftKey: return GameButton.Shift;
                case Keys.ControlKey: return GameButton.Control;
                case Keys.Space: return GameButton.Space;
                case Keys.R: return GameButton.R;
                case Keys.E: return GameButton.E;
                case Keys.Q: return GameButton.Q;
                case Keys.C: return GameButton.C;
                case Keys.Escape: return GameButton.Escape;
                case Keys.P: return GameButton.P;
                case Keys.M: return GameButton.M;
                case Keys.D1: return GameButton.D1;
                case Keys.D2: return GameButton.D2;
                case Keys.D3: return GameButton.D3;
                case Keys.D4: return GameButton.D4;
                case Keys.X: return GameButton.X;
                case Keys.B: return GameButton.B;
                default: return GameButton.None;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F11)
            {
                ToggleFullscreen();
                Settings.Save();
            }
            else if (Target != null)
            {
                Target.Press(MapKey(e.KeyCode));
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (Target != null) Target.Release(MapKey(e.KeyCode));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (Target == null) return;
            Target.MouseX = e.X;
            Target.MouseY = e.Y;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Target == null || e.Button != MouseButtons.Left) return;
            Target.MouseX = e.X;
            Target.MouseY = e.Y;
            Target.Clicked = true;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Target != null) Target.ScrollY -= e.Delta * 0.6f;
        }

        protected override void OnDeactivate(EventArgs e)
        {
            if (Target != null) Target.Clear();
            base.OnDeactivate(e);
        }

        // Options and F11: a window of this client size, or fullscreen.
        public void ApplyDisplay(int width, int height, bool full)
        {
            if (full != fullscreen) ToggleFullscreen();
            if (full || width <= 0 || height <= 0) return;
            if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
            ClientSize = new Size(width, height);
            Rectangle area = Screen.FromControl(this).WorkingArea;
            Location = new Point(area.Left + Math.Max(0, (area.Width - Width) / 2), area.Top + Math.Max(0, (area.Height - Height) / 2));
        }

        // Common window sizes whose whole window (borders included) fits on this screen.
        public int[][] FittingSizes()
        {
            int[][] all = { new[] { 1280, 720 }, new[] { 1280, 760 }, new[] { 1366, 768 }, new[] { 1600, 900 }, new[] { 1920, 1080 }, new[] { 2560, 1440 }, new[] { 3840, 2160 } };
            Rectangle area = Screen.FromControl(this).WorkingArea;
            int borderW = Width - ClientSize.Width, borderH = Height - ClientSize.Height;
            var fit = new System.Collections.Generic.List<int[]>();
            foreach (int[] s in all) if (s[0] + borderW <= area.Width && s[1] + borderH <= area.Height) fit.Add(s);
            if (fit.Count == 0) fit.Add(all[0]);
            return fit.ToArray();
        }

        void ToggleFullscreen()
        {
            fullscreen = !fullscreen;
            Settings.Fullscreen = fullscreen;
            if (fullscreen)
            {
                savedStyle = FormBorderStyle;
                savedState = WindowState;
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Maximized;
            }
            else
            {
                FormBorderStyle = savedStyle;
                WindowState = savedState;
            }
        }

        // While playing, the cursor is hidden and held at the window centre so the mouse only turns the camera.
        public void UpdateMouseLook(Run run)
        {
            bool look = run.WantsMouseLook && Form.ActiveForm == this && WindowState != FormWindowState.Minimized;
            if (look != cursorHidden)
            {
                cursorHidden = look;
                if (look)
                {
                    Cursor.Hide();
                    Cursor.Position = PointToScreen(new Point(ClientSize.Width / 2, ClientSize.Height / 2));
                }
                else
                {
                    Cursor.Show();
                }
                return;
            }
            if (!look) return;
            Point center = PointToScreen(new Point(ClientSize.Width / 2, ClientSize.Height / 2));
            Point now = Cursor.Position;
            run.Input.LookX += now.X - center.X;
            run.Input.LookY += now.Y - center.Y;
            Cursor.Position = center;
        }
    }

    static class Program
    {
        static bool Restart { get { return Platform.Restart; } set { Platform.Restart = value; } }

        [STAThread]
        static int Main(string[] args)
        {
            DesktopPlatform.Install();
            try
            {
                // Updates: --update-source points at another copy of the release files, for testing.
                if (Arg(args, "--update-source") != null) Updater.Source = Arg(args, "--update-source");
                Updater.JustUpdated = Array.IndexOf(args, "--updated") >= 0;
                Updater.CleanUpAfterUpdate();
                if (Array.IndexOf(args, "--update") >= 0) return RunUpdate(Array.IndexOf(args, "--quiet") >= 0);
                int generationTest=Array.IndexOf(args,"--generation-test");
                if(generationTest>=0)return SelfTest.RunGeneration(args[generationTest+1]);
                int test = Array.IndexOf(args, "--selftest");
                if (test >= 0) return SelfTest.Run_(args[test + 1]);
                int balance = Array.IndexOf(args, "--balance");
                if (balance >= 0) return SelfTest.RunBalance(args[balance + 1]);
                int level100 = Array.IndexOf(args, "--level100");
                if (level100 >= 0) return SelfTest.RunLevel100(args[level100 + 1]);
                int sheet = Array.IndexOf(args, "--diagnostic-sheet");
                if (sheet >= 0)
                {
                    SelfTest.WriteDiagnosticSheet(args[sheet + 1]);
                    return 0;
                }
                PlayGame(args);
                return 0;
            }
            catch (Exception e)
            {
                string log = Path.Combine(Path.GetTempPath(), "swarmfall-crash.txt");
                File.WriteAllText(log, e.ToString());
                MessageBox.Show("Swarmfall Tower hit a problem and has to close.\n\n" + e.Message + "\n\nDetails were saved to:\n" + log, "Swarmfall Tower", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        // Swarmfall.exe --update: update without opening the game, then start the new version.
        // --quiet skips the message boxes and the restart, for testing. Exit code 0 updated, 2 up to date, 1 failed.
        static int RunUpdate(bool quiet)
        {
            int result = Updater.RunHeadless(!quiet);
            if (!quiet)
            {
                if (result == 2) MessageBox.Show("Swarmfall Tower is up to date (Release " + Updater.Release + ").", "Swarmfall Tower", MessageBoxButtons.OK, MessageBoxIcon.Information);
                else if (result == 1) MessageBox.Show("The update didn't work.\n\n" + Updater.Error, "Swarmfall Tower", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return result;
        }

        static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static Partner PartnerArg(string[] args)
        {
            string id = Arg(args, "--partner");
            foreach (Partner p in Data.Partners) if (p.Id == id) return p;
            return Data.Partners[0];
        }

        // --shots and --turnaround are for testing: the game plays itself, saves images, then exits.
        static void PlayGame(string[] args)

        {
            Application.EnableVisualStyles();
            using (var window = new GameWindow())
            {
                window.Show();
                window.InitGl();
                // Test scripts get a throwaway profile, so they can never change the player's real save.
                bool scripted = Arg(args,"--arena-shots") != null || Arg(args,"--generation-shots") != null || Arg(args, "--portal-shots") != null || Arg(args, "--guardian-stone-shots") != null || Arg(args, "--sunset-shots") != null || Arg(args, "--fusion-pedestal-shots") != null || Arg(args, "--edge-shots") != null || Arg(args, "--valley-shots") != null || Arg(args, "--mesa-shots") != null || Arg(args, "--crystal-shots") != null || Arg(args, "--moss-shots") != null || Arg(args, "--shots") != null || Arg(args, "--turnaround") != null || Arg(args, "--evolution-shots") != null || Arg(args, "--mode-shots") != null || Arg(args, "--starter-shots") != null;
                if (!scripted) Music.Shared.Start();
                string savePath = Arg(args, "--save") ?? Profile.DefaultPath();
                Profile profile = scripted ? Profile.InMemory() : Profile.Load(savePath);
                // Options and the run left to continue live beside the save. Scripts use neither, and skip the title.
                Platform.SkipTitle = scripted;
                if (!scripted)
                {
                    string dir = Path.GetDirectoryName(Path.GetFullPath(savePath));
                    Settings.Load(Path.Combine(dir, "settings.txt"));
                    RunSave.Path = Path.Combine(dir, "run.txt");
                    Platform.DefaultWidth = window.ClientSize.Width;
                    Platform.DefaultHeight = window.ClientSize.Height;
                    Platform.DisplaySizes = window.FittingSizes();
                    Platform.SetDisplay = window.ApplyDisplay;
                    Platform.Quit = window.Close;
                    window.ApplyDisplay(Settings.Width, Settings.Height, Settings.Fullscreen);
                }
                // Other scripts skip the first-launch window and can show any starter.
                if (scripted && Arg(args, "--starter-shots") == null)
                {
                    profile.ChooseStarter(Data.Partners[0]);
                    foreach (Partner p in Data.Partners) if (p.Starter) profile.AddToRoster(p);
                    profile.AddToRoster(PartnerArg(args));
                }
                do
                {
                    Restart = false;
                    PlayOnce(window, args, profile);
                } while (Restart && !window.Closed_);
                Music.Shared.Dispose();
            }
        }

        static void PlayOnce(GameWindow window, string[] args, Profile profile)
        {
            var run = new Run(profile);
            var renderer = new Renderer(run);
            run.Hud.InitGraphics(renderer);
            window.Target = run.Input;
            string shots = Arg(args, "--shots"), turnaround = Arg(args, "--turnaround"), evolution = Arg(args, "--evolution-shots");
            string modeShots = Arg(args, "--mode-shots"), starterShots = Arg(args, "--starter-shots");
            IFrameScript script = Arg(args,"--arena-shots") != null ? (IFrameScript)new ArenaReviewScript(run,Arg(args,"--arena-shots"))
                : Arg(args,"--generation-shots") != null ? (IFrameScript)new GenerationReviewScript(run,Arg(args,"--generation-shots"))
                : Arg(args,"--portal-shots") != null ? (IFrameScript)new PortalReviewScript(run,Arg(args,"--portal-shots"))
                : Arg(args,"--guardian-stone-shots") != null ? (IFrameScript)new GuardianStoneReviewScript(run,Arg(args,"--guardian-stone-shots"))
                : Arg(args,"--sunset-shots") != null ? (IFrameScript)new SunsetReviewScript(run,Arg(args,"--sunset-shots"))
                : Arg(args,"--fusion-pedestal-shots") != null ? (IFrameScript)new FusionPedestalReviewScript(run,Arg(args,"--fusion-pedestal-shots"))
                : Arg(args,"--edge-shots") != null ? (IFrameScript)new EdgeReviewScript(run,Arg(args,"--edge-shots"))
                : Arg(args,"--valley-shots") != null ? (IFrameScript)new ValleyReviewScript(run,Arg(args,"--valley-shots"))
                : Arg(args,"--mesa-shots") != null ? (IFrameScript)new MesaReviewScript(run,Arg(args,"--mesa-shots"))
                : Arg(args,"--crystal-shots") != null ? (IFrameScript)new CrystalReviewScript(run,Arg(args,"--crystal-shots"))
                : Arg(args,"--moss-shots") != null ? (IFrameScript)new MossReviewScript(run,Arg(args,"--moss-shots"))
                : starterShots != null ? new StarterShotScript(run, starterShots)
                : modeShots != null ? (IFrameScript)new ModeShotScript(run, modeShots)
                : shots != null ? (IFrameScript)new ShotScript(run, shots, PartnerArg(args))
                : evolution != null ? (IFrameScript)new EvolutionShotScript(run, evolution, PartnerArg(args))
                : turnaround != null ? (IFrameScript)new TurnaroundScript(run, turnaround, PartnerArg(args), int.Parse(Arg(args, "--stage") ?? "0"))
                : null;
            if (script == null) run.Audio.Start();
            if(script==null && Array.IndexOf(args,"--moss-vault")>=0) run.StartInBiome(PartnerArg(args),1);
            if(script==null && Array.IndexOf(args,"--crystal-caves")>=0) run.StartInBiome(PartnerArg(args),0);
            if(script==null && Array.IndexOf(args,"--arid-mesas")>=0) run.StartInBiome(PartnerArg(args),3);
            if(script==null && Array.IndexOf(args,"--drowned-valley")>=0)run.StartInBiome(PartnerArg(args),2);


            var clock = Stopwatch.StartNew();
            double last = 0;
            while (!window.Closed_ && !Restart)
            {
                Application.DoEvents();
                if (window.Closed_) break;
                if (window.WindowState == FormWindowState.Minimized)
                {
                    if (run.State == GameState.Play) run.Pause();
                    Thread.Sleep(30);
                    last = clock.Elapsed.TotalSeconds;
                    continue;
                }
                double now = clock.Elapsed.TotalSeconds;
                float dt = (float)(now - last);
                last = now;
                if (script != null)
                {
                    dt = 1 / 60f;
                    if (script.BeforeFrame()) window.Close();
                }
                else
                {
                    window.UpdateMouseLook(run);
                    if (Form.ActiveForm != window && run.State == GameState.Play) run.Pause();
                }

                run.Frame(dt);
                renderer.Width = window.ClientSize.Width;
                renderer.Height = window.ClientSize.Height;
                renderer.Render();
                run.Hud.Draw(renderer.Width, renderer.Height);
                if (script != null) script.AfterFrame(renderer.Width, renderer.Height);
                window.Present();
                run.Input.EndFrame();
            }
            // Closing the window or quitting to the menu mid-run keeps the run for Continue Run.
            if (script == null) RunSave.Save(run);
            run.Audio.Dispose();
            run.Hud.ReleaseGraphics();
            renderer.Release();
            profile.Save();
            if (window.Visible) Cursor.Show();
        }
    }
}
