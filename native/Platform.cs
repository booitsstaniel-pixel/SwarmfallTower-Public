using System;
using System.IO;

namespace Swarmfall
{
    // Decoded image pixels as 0xAARRGGBB, rows from the top.
    sealed class Pixels
    {
        public int Width, Height;
        public uint[] Argb;
        public uint Get(int x, int y) { return Argb[y * Width + x]; }
        public static int A(uint c) { return (int)(c >> 24); }
        public static int R(uint c) { return (int)(c >> 16) & 255; }
        public static int G(uint c) { return (int)(c >> 8) & 255; }
        public static int B(uint c) { return (int)c & 255; }
    }

    // One square sheet drawn with the platform's font engine. UiFont decides where every glyph goes, so the
    // layout is the same everywhere; the platform only measures and draws white text.
    interface IFontRaster : IDisposable
    {
        float LineHeight { get; }
        float Measure(string text);
        void Draw(string text, float x, float y);
        // The sheet's coverage, one byte per pixel, rows from the top.
        byte[] Alpha();
    }

    // The few things the game needs from the operating system beyond OpenGL. Windows fills these in at
    // start-up (DesktopPlatform.cs); Android fills them in from its activity.
    static class Platform
    {
        public static Func<Stream, Pixels> DecodeImage;
        // family, pixel size, bold, sheet size
        public static Func<string, float, bool, int, IFontRaster> CreateFont;
        // False where the game can't replace its own executable (Android updates through its store or a new APK).
        public static bool CanSelfUpdate = true;
        // The controls line under the menu.
        public static string ControlsHint = "WASD move  ·  Mouse camera  ·  Space jump  ·  Shift slide, or dive in the air  ·  R ultimate  ·  E interact  ·  Esc pause  ·  M mute  ·  F11 fullscreen";
        // Where sound effects go when the platform has its own output (Android's AudioTrack): given the sample
        // rate, returns a writer for mono 16-bit buffers that blocks while the device is full, or null for
        // silence. Left null on desktop, which uses waveOut.
        public static Func<int, Action<short[]>> OpenSound;
        // Music output for (channels, rate), and the song files: null on Windows, where Music.cs uses waveOut and the
        // "music" folder. The writer blocks while the output buffer is full.
        public static Func<int, int, Action<short[]>> OpenMusic;
        public static Func<string, System.IO.Stream> OpenMusicFile;
        // Set by "Quit to menu": the shell throws the run away and starts a fresh one on the menu.
        public static bool Restart;
        // The title screen's Quit (user, 2026-12-10): closes the window, or finishes the Android activity.
        public static Action Quit;
        // Window size and fullscreen for Options: (width, height, fullscreen). Null where there are no windows (Android),
        // which hides those options. DisplaySizes lists the window sizes that fit this screen.
        public static Action<int, int, bool> SetDisplay;
        public static int[][] DisplaySizes = new int[0][];
        public static int DefaultWidth = 1280, DefaultHeight = 760;
        // The next menu opens on the roster rather than the title (after a run ends). SkipTitle keeps the title away
        // for test scripts.
        public static bool OpenRoster, SkipTitle;

        public static Pixels Decode(Stream data, string source)
        {
            if (DecodeImage == null) throw new InvalidOperationException("No image decoder is set up.");
            Pixels p;
            try
            {
                p = DecodeImage(data);
            }
            catch (ArgumentException)
            {
                p = null;
            }
            if (p == null) throw new InvalidDataException(source + " is not a readable image.");
            return p;
        }
    }
}
