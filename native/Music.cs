using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Swarmfall
{
    // Background music (user, 2026-12-02): one looping WAV for the title and menus and one for each area, streamed on
    // its own thread through its own waveOut device, so sound effects keep their own mixer. Songs live in a "music"
    // folder next to the exe, or in assets/music when the exe sits in the repository. A missing file is silence.
    sealed class Music : IDisposable
    {
        public static readonly Music Shared = new Music();

        const float Volume = 0.55f, FadeSeconds = 0.8f;
        const int BufferCount = 4, HeaderSize = 48, FlagsOffset = 24;
        const uint WHDR_DONE = 1;

        [StructLayout(LayoutKind.Sequential)]
        struct WaveHdr
        {
            public IntPtr lpData;
            public uint dwBufferLength, dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags, dwLoops;
            public IntPtr lpNext, reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WaveFormat
        {
            public ushort wFormatTag, nChannels;
            public uint nSamplesPerSec, nAvgBytesPerSec;
            public ushort nBlockAlign, wBitsPerSample, cbSize;
        }

        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, uint device, ref WaveFormat f, IntPtr cb, IntPtr inst, uint flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);

        readonly object gate = new object();
        string wanted;
        volatile bool running;
        Thread thread;
        public volatile bool Muted;

        // Used by the music thread only.
        string playing;
        short[] pcm;
        int pos, channels, rate;
        float gain;
        IntPtr device = IntPtr.Zero;
        IntPtr[] headers, data;
        int frames;

        // The song asked for last, whether or not it has started.
        public string Wanted { get { lock (gate) return wanted; } }

        public void Start()
        {
            if (running) return;
            running = true;
            thread = new Thread(Loop) { IsBackground = true, Name = "Music" };
            thread.Start();
        }

        // Switches to this song (a file name), fading the old one out. The same song keeps playing where it is.
        public void Play(string file)
        {
            lock (gate) wanted = file;
        }

        void Loop()
        {
            try
            {
                while (running)
                {
                    string want = Wanted;
                    if (want != playing && gain <= 0.0001f) Load(want);
                    if (device == IntPtr.Zero)
                    {
                        Thread.Sleep(30);
                        continue;
                    }
                    bool wrote = false;
                    for (int i = 0; i < BufferCount; i++)
                    {
                        if (((uint)Marshal.ReadInt32(headers[i], FlagsOffset) & WHDR_DONE) == 0) continue;
                        Fill(data[i], want);
                        waveOutWrite(device, headers[i], HeaderSize);
                        wrote = true;
                    }
                    if (!wrote) Thread.Sleep(10);
                }
            }
            catch (DllNotFoundException)
            {
                // No audio on this machine: stay silent.
            }
            CloseDevice();
        }

        void Load(string file)
        {
            playing = file;
            pcm = null;
            pos = 0;
            string path = Find(file);
            if (path == null) return;
            int ch, hz;
            short[] samples;
            try
            {
                samples = ReadWav(path, out ch, out hz);
            }
            catch (Exception)
            {
                return;
            }
            if (device == IntPtr.Zero || ch != channels || hz != rate)
            {
                CloseDevice();
                if (!OpenDevice(ch, hz)) return;
            }
            pcm = samples;
        }

        bool OpenDevice(int ch, int hz)
        {
            var format = new WaveFormat { wFormatTag = 1, nChannels = (ushort)ch, nSamplesPerSec = (uint)hz, nAvgBytesPerSec = (uint)(hz * ch * 2), nBlockAlign = (ushort)(ch * 2), wBitsPerSample = 16 };
            if (waveOutOpen(out device, 0xFFFFFFFF, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0)
            {
                device = IntPtr.Zero;
                return false;
            }
            channels = ch;
            rate = hz;
            frames = hz / 10;
            headers = new IntPtr[BufferCount];
            data = new IntPtr[BufferCount];
            for (int i = 0; i < BufferCount; i++)
            {
                data[i] = Marshal.AllocHGlobal(frames * ch * 2);
                headers[i] = Marshal.AllocHGlobal(HeaderSize);
                // Marked done so the loop fills it straight away.
                Marshal.StructureToPtr(new WaveHdr { lpData = data[i], dwBufferLength = (uint)(frames * ch * 2) }, headers[i], false);
                waveOutPrepareHeader(device, headers[i], HeaderSize);
                Marshal.WriteInt32(headers[i], FlagsOffset, Marshal.ReadInt32(headers[i], FlagsOffset) | (int)WHDR_DONE);
            }
            return true;
        }

        void CloseDevice()
        {
            if (device == IntPtr.Zero) return;
            waveOutReset(device);
            for (int i = 0; i < BufferCount; i++)
            {
                waveOutUnprepareHeader(device, headers[i], HeaderSize);
                Marshal.FreeHGlobal(headers[i]);
                Marshal.FreeHGlobal(data[i]);
            }
            waveOutClose(device);
            device = IntPtr.Zero;
        }

        // Fades towards full volume while this song is the one wanted, and to silence when another one is waiting.
        void Fill(IntPtr target, string want)
        {
            var output = new short[frames * channels];
            float goal = Muted || want != playing ? 0 : Volume;
            float step = Volume / (FadeSeconds * rate);
            for (int f = 0; f < frames; f++)
            {
                gain = gain < goal ? Math.Min(goal, gain + step) : Math.Max(goal, gain - step);
                for (int c = 0; c < channels; c++)
                {
                    short s = 0;
                    if (pcm != null && pcm.Length > 0)
                    {
                        s = pcm[pos];
                        pos++;
                        if (pos >= pcm.Length) pos = 0;
                    }
                    output[f * channels + c] = (short)(s * gain);
                }
            }
            Marshal.Copy(output, 0, target, output.Length);
        }

        static string Find(string file)
        {
            if (file == null) return null;
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            foreach (string folder in new[] { Path.Combine(dir, "music"), Path.Combine(dir, Path.Combine("assets", "music")) })
            {
                string path = Path.Combine(folder, file);
                if (File.Exists(path)) return path;
            }
            return null;
        }

        // Reads a 16-bit PCM WAV into interleaved samples.
        public static short[] ReadWav(string path, out int channels, out int rate)
        {
            using (var r = new BinaryReader(File.OpenRead(path)))
            {
                if (new string(r.ReadChars(4)) != "RIFF") throw new InvalidDataException("not a RIFF file");
                r.ReadInt32();
                if (new string(r.ReadChars(4)) != "WAVE") throw new InvalidDataException("not a WAVE file");
                channels = 0;
                rate = 0;
                while (r.BaseStream.Position + 8 <= r.BaseStream.Length)
                {
                    string id = new string(r.ReadChars(4));
                    int size = r.ReadInt32();
                    long next = r.BaseStream.Position + size + (size & 1);
                    if (id == "fmt ")
                    {
                        int tag = r.ReadInt16();
                        channels = r.ReadInt16();
                        rate = r.ReadInt32();
                        r.ReadInt32();
                        r.ReadInt16();
                        int bits = r.ReadInt16();
                        if ((tag != 1 && tag != -2) || bits != 16) throw new InvalidDataException("only 16-bit PCM is supported");
                    }
                    else if (id == "data")
                    {
                        if (channels == 0) throw new InvalidDataException("data before fmt");
                        int count = (int)Math.Min(size, r.BaseStream.Length - r.BaseStream.Position) / 2;
                        byte[] bytes = r.ReadBytes(count * 2);
                        var samples = new short[count];
                        Buffer.BlockCopy(bytes, 0, samples, 0, count * 2);
                        return samples;
                    }
                    r.BaseStream.Position = next;
                }
                throw new InvalidDataException("no data chunk");
            }
        }

        public void Dispose()
        {
            running = false;
            if (thread != null) thread.Join(500);
        }
    }
}
