using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Swarmfall
{
    // Options from the title screen (user, 2026-12-10): volume, music and sound effect levels, and on desktop the
    // window size and fullscreen. Kept in settings.txt beside the save, one "name value" pair per line. Path stays
    // null for tests and scripted runs, so they never read or change the player's settings.
    static class Settings
    {
        public static string Path;
        // 0 to 1. Volume scales everything; Music and Effects scale their own part on top.
        public static float Volume = 1, MusicLevel = 1, EffectsLevel = 1;
        // Desktop window size in pixels; 0 keeps the game's default. Fullscreen covers the whole screen instead.
        public static int Width, Height;
        public static bool Fullscreen;
        // What a level-up does (user, 2026-12-14): 0 asks, 1 auto-picks past level 100, 2 takes gold past level 100,
        // 3 always auto-picks, 4 always takes gold. Useful once runs overlevel and picks pile up.
        public static int LevelUps;
        public static readonly string[] LevelUpNames = { "Choose", "Auto-pick past 100", "Gold past 100", "Always auto-pick", "Always gold" };

        public static float MusicGain { get { return Volume * MusicLevel; } }
        public static float EffectsGain { get { return Volume * EffectsLevel; } }

        public static void Reset()
        {
            Volume = MusicLevel = EffectsLevel = 1;
            Width = Height = 0;
            Fullscreen = false;
            LevelUps = 0;
        }

        public static void Load(string path)
        {
            Path = path;
            Reset();
            if (path == null || !File.Exists(path)) return;
            try
            {
                foreach (string line in File.ReadAllLines(path)) Parse(line);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static void Parse(string line)
        {
            string[] parts = line.Trim().Split(' ');
            if (parts.Length != 2) return;
            float v;
            if (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out v) || float.IsNaN(v)) return;
            switch (parts[0])
            {
                case "volume": Volume = M.Clamp(v, 0, 1); break;
                case "music": MusicLevel = M.Clamp(v, 0, 1); break;
                case "effects": EffectsLevel = M.Clamp(v, 0, 1); break;
                case "width": Width = Math.Max(0, (int)v); break;
                case "height": Height = Math.Max(0, (int)v); break;
                case "fullscreen": Fullscreen = v != 0; break;
                case "levelups": LevelUps = Math.Max(0, Math.Min(LevelUpNames.Length - 1, (int)v)); break;
            }
        }

        public static string Text()
        {
            var s = new StringBuilder();
            CultureInfo c = CultureInfo.InvariantCulture;
            s.AppendLine("volume " + Volume.ToString("0.###", c));
            s.AppendLine("music " + MusicLevel.ToString("0.###", c));
            s.AppendLine("effects " + EffectsLevel.ToString("0.###", c));
            s.AppendLine("width " + Width.ToString(c));
            s.AppendLine("height " + Height.ToString(c));
            s.AppendLine("fullscreen " + (Fullscreen ? 1 : 0));
            s.AppendLine("levelups " + LevelUps.ToString(c));
            return s.ToString();
        }

        public static void Save()
        {
            if (Path == null) return;
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
                File.WriteAllText(Path, Text());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
