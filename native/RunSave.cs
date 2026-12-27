using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Swarmfall
{
    // One line per value: a key, then its values separated by spaces. Floats use the invariant culture.
    sealed class SaveWriter
    {
        readonly StringBuilder text = new StringBuilder();

        public void Put(string key, params object[] values)
        {
            text.Append(key);
            foreach (object v in values)
            {
                text.Append(' ');
                if (v is float) text.Append(((float)v).ToString("R", CultureInfo.InvariantCulture));
                else if (v is bool) text.Append((bool)v ? "1" : "0");
                else text.Append(Convert.ToString(v, CultureInfo.InvariantCulture));
            }
            text.Append('\n');
        }

        public override string ToString() { return text.ToString(); }
    }

    sealed class SaveReader
    {
        readonly Dictionary<string, List<string[]>> lines = new Dictionary<string, List<string[]>>();

        public SaveReader(string text)
        {
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                string[] parts = line.Split(' ');
                List<string[]> list;
                if (!lines.TryGetValue(parts[0], out list)) lines[parts[0]] = list = new List<string[]>();
                var args = new string[parts.Length - 1];
                Array.Copy(parts, 1, args, 0, args.Length);
                list.Add(args);
            }
        }

        public bool Has(string key) { return lines.ContainsKey(key); }

        public List<string[]> All(string key)
        {
            List<string[]> list;
            return lines.TryGetValue(key, out list) ? list : new List<string[]>();
        }

        public string[] One(string key)
        {
            List<string[]> list;
            if (!lines.TryGetValue(key, out list) || list.Count == 0) throw new FormatException("The saved run has no " + key + ".");
            return list[0];
        }

        public string S(string key) { string[] a = One(key); return a.Length > 0 ? a[0] : ""; }
        public float F(string key) { return Num(S(key)); }
        public int I(string key) { return (int)Num(S(key)); }
        public bool B(string key) { return S(key) == "1"; }

        public static float Num(string s)
        {
            float v;
            if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || float.IsNaN(v) || float.IsInfinity(v)) throw new FormatException("The saved run has a bad number: " + s);
            return v;
        }
    }

    // "Continue Run" on the title (user, 2026-12-10). A run left early (Quit to menu, closing the window, or Android
    // sending the app away) is kept in run.txt beside the save. Continuing brings back the whole build (creature
    // and evolutions, level, stats, moves, vitamins, items, allies, gold) at the start of the zone it was left in,
    // with that zone's clock and the chests and altars already used. Enemies and pickups on the ground are not kept.
    // Classic advances past an open portal. Arena floors keep their exits, unclaimed rewards and defeated boss slots.
    // The file goes when the run ends (win or loss) or a new run starts.
    static class RunSave
    {
        const string Header = "swarmfall-run 1", EndMarker = "end";
        public static string Path;
        // Whether a run is waiting, and a one-line description of it; refreshed when the menu opens or the file changes.
        public static bool Available { get; private set; }
        public static string Summary { get; private set; }

        public static bool InProgress(Run run)
        {
            return run.Player != null && !run.Player.IsDead && (run.State == GameState.Play || run.State == GameState.Paused || run.State == GameState.Choice);
        }

        public static string Write(Run run)
        {
            var w = new SaveWriter();
            w.Put("swarmfall-run", 1);
            run.WriteSave(w);
            w.Put(EndMarker);
            return w.ToString();
        }

        // Rebuilds the run from saved text. The run must be fresh, on the menu.
        public static void Restore(Run run, string text)
        {
            if (!text.StartsWith(Header + "\n")) throw new FormatException("The saved run has no valid header.");
            if (!text.TrimEnd().EndsWith("\n" + EndMarker)) throw new FormatException("The saved run is cut off.");
            run.ReadSave(new SaveReader(text));
        }

        public static void Save(Run run)
        {
            if (Path == null || !InProgress(run)) return;
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
                string temp = Path + ".tmp";
                File.WriteAllText(temp, Write(run));
                if (File.Exists(Path)) File.Delete(Path);
                File.Move(temp, Path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            Refresh();
        }

        public static void Delete()
        {
            if (Path == null) return;
            try
            {
                if (File.Exists(Path)) File.Delete(Path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            Refresh();
        }

        public static void Refresh()
        {
            Available = false;
            Summary = null;
            if (Path == null || !File.Exists(Path)) return;
            try
            {
                string text = File.ReadAllText(Path);
                if (!text.StartsWith(Header + "\n") || !text.TrimEnd().EndsWith("\n" + EndMarker)) return;
                var r = new SaveReader(text);
                string stage = r.S("stage-name").Replace('_', ' ');
                Summary = stage + " · Level " + r.I("level") + " · " + (r.I("mode") == (int)GameMode.ArenaRush ? "Arena floor " + r.I("zone") : r.I("mode") == (int)GameMode.Survival ? "Survival" : "Zone " + r.I("zone") + " of " + Data.ZoneCount) + " · " + Clock(r.F("time"));
                Available = true;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (FormatException) { }
        }

        // Loads the waiting run into this fresh run. A save that can't be read is set aside, never used half-way.
        public static bool Continue(Run run, out string error)
        {
            error = null;
            if (Path == null || !File.Exists(Path)) { error = "There is no run to continue."; return false; }
            try
            {
                Restore(run, File.ReadAllText(Path));
                return true;
            }
            catch (Exception e)
            {
                if (!(e is FormatException || e is ArgumentException || e is IOException || e is KeyNotFoundException || e is IndexOutOfRangeException)) throw;
                error = "The saved run couldn't be loaded, so it was set aside. " + e.Message;
                try { File.Move(Path, Path + ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                Refresh();
                return false;
            }
        }

        static string Clock(float t)
        {
            int s = (int)t;
            return (s / 60) + ":" + (s % 60).ToString("00");
        }
    }
}
