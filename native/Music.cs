using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Swarmfall
{
    // Background music (user, 2026-12-02): one looping WAV for the title and menus and one for each area, streamed on
    // its own thread through its own waveOut device, so sound effects keep their own mixer. Songs live in a "music"
    // folder next to the exe, or in assets/music when the exe sits in the repository; failing those, the exe's own
    // packed copy (Adpcm.cs, embedded by the build as music/<song>.swm). A missing song is silence.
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
        int pos, loopStart, channels, rate;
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

        // Platform.OpenMusic, when set (Android), gives a blocking writer per song format in place of waveOut.
        Action<short[]> writer;

        void Loop()
        {
            try
            {
                while (running)
                {
                    string want = Wanted;
                    if (want != playing && gain <= 0.0001f) Load(want);
                    if (writer != null)
                    {
                        writer(Mix(want));
                        continue;
                    }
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
            int ch, hz;
            short[] samples;
            try
            {
                Stream stream = Open(file);
                if (stream == null) return;
                using (stream) samples = ReadSong(stream, out ch, out hz);
            }
            catch (Exception)
            {
                return;
            }
            if (Platform.OpenMusic != null)
            {
                if (writer == null || ch != channels || hz != rate)
                {
                    writer = Platform.OpenMusic(ch, hz);
                    if (writer == null) return;
                    channels = ch;
                    rate = hz;
                    frames = hz / 10;
                }
                Level(samples, ch, hz, TargetFor(file));
                loopStart = PrepareLoop(samples, ch, hz);
                pcm = samples;
                return;
            }
            if (device == IntPtr.Zero || ch != channels || hz != rate)
            {
                CloseDevice();
                if (!OpenDevice(ch, hz)) return;
            }
            Level(samples, ch, hz, TargetFor(file));
            loopStart = PrepareLoop(samples, ch, hz);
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
            short[] output = Mix(want);
            Marshal.Copy(output, 0, target, output.Length);
        }

        short[] Mix(string want)
        {
            var output = new short[frames * channels];
            float goal = Muted || want != playing ? 0 : Volume * Settings.MusicGain;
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
                        if (pos >= pcm.Length) pos = loopStart;
                    }
                    output[f * channels + c] = (short)(s * gain);
                }
            }
            return output;
        }

        // Evens out the songs (user, 2026-12-10: some were far louder than others, Badlands Trompin very quiet).
        // Each song is turned up or down to the same loudness, TargetDb, and a song turned up past its peaks goes
        // through a limiter so nothing clips: the gain dips just before a loud peak and recovers over 80 ms.
        public const float TargetDb = -17, MaxBoostDb = 14, Ceiling = 0.95f;
        // Every song but Jungle On Da Remix sits a little lower (user, 2026-12-10).
        public const float QuieterDb = -2;
        public static float TargetFor(string file) { return file == "jungle-on-da-remix.wav" ? TargetDb : TargetDb + QuieterDb; }

        public static void Level(short[] samples, int channels, int rate, float targetDb = TargetDb)
        {
            if (samples == null || channels <= 0 || rate <= 0) return;
            float loud = LoudnessDb(samples, channels, rate);
            if (float.IsNegativeInfinity(loud)) return;
            float gain = (float)Math.Pow(10, Math.Min(MaxBoostDb, targetDb - loud) / 20);
            int total = samples.Length / channels;
            float limit = Ceiling * 32767;
            // How far each frame must be turned down so it stays under the ceiling.
            var g = new float[total];
            bool limiting = false;
            for (int f = 0; f < total; f++)
            {
                int peak = 0;
                for (int c = 0; c < channels; c++) peak = Math.Max(peak, Math.Abs((int)samples[f * channels + c]));
                float need = peak * gain > limit ? limit / (peak * gain) : 1;
                g[f] = need;
                if (need < 1) limiting = true;
            }
            if (limiting)
            {
                // Ramp down over 5 ms ahead of each peak, then let go over 80 ms.
                float attack = 1f / Math.Max(1, rate * 5 / 1000), release = 1f / (rate * 0.08f);
                for (int f = total - 2; f >= 0; f--) g[f] = Math.Min(g[f], g[f + 1] + attack);
                for (int f = 1; f < total; f++) g[f] = Math.Min(g[f], g[f - 1] + release);
            }
            for (int f = 0; f < total; f++)
            {
                float k = gain * g[f];
                for (int c = 0; c < channels; c++)
                {
                    int i = f * channels + c;
                    samples[i] = (short)Math.Max(-32768, Math.Min(32767, Math.Round(samples[i] * k)));
                }
            }
        }

        // A song's loudness in dB below full scale: its average power over 0.4 s windows, leaving out near-silent
        // windows (20 dB under the average) so quiet intros and gaps don't count.
        public static float LoudnessDb(short[] samples, int channels, int rate)
        {
            int win = Math.Max(1, rate * 4 / 10) * channels;
            var power = new List<double>();
            double sum = 0;
            for (int s = 0; s + win <= samples.Length; s += win)
            {
                double p = 0;
                int n = 0;
                for (int i = s; i < s + win; i += 3) { double x = samples[i] / 32768.0; p += x * x; n++; }
                p /= n;
                power.Add(p);
                sum += p;
            }
            if (power.Count == 0 || sum <= 0) return float.NegativeInfinity;
            double gate = sum / power.Count * 0.01, kept = 0;
            int count = 0;
            foreach (double p in power) if (p > gate) { kept += p; count++; }
            return (float)(10 * Math.Log10(kept / count));
        }

        // Smooths the jump from a song's end back to its start (user, 2026-12-10: some songs clicked or dropped out
        // there). The song's last stretch is mixed with its first stretch, the end fading out over it, and the loop
        // resumes just past that stretch, so the first play is untouched and every repeat is seamless. A song that
        // fades in (quiet first moments) keeps its own fade-in as the incoming half and overlaps for as long as the
        // fade lasts, up to 2.5 s; a song that starts at full volume gets a short 60 ms equal-power crossfade.
        // Returns the sample index the loop resumes at; changes the samples in place.
        public static int PrepareLoop(short[] samples, int channels, int rate)
        {
            if (samples == null || channels <= 0 || rate <= 0) return 0;
            int total = samples.Length / channels;
            int fadeIn = FadeInFrames(samples, channels, rate);
            bool ownFade = fadeIn > 0;
            int overlap = ownFade ? fadeIn : rate * 60 / 1000;
            if (overlap <= 0 || overlap * 3 > total) return 0;
            int tail = total - overlap;
            for (int f = 0; f < overlap; f++)
            {
                double t = (f + 0.5) / overlap;
                double outgoing = Math.Cos(t * Math.PI / 2), incoming = ownFade ? 1 : Math.Sin(t * Math.PI / 2);
                for (int c = 0; c < channels; c++)
                {
                    int i = (tail + f) * channels + c;
                    double v = samples[i] * outgoing + samples[f * channels + c] * incoming;
                    samples[i] = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(v)));
                }
            }
            return overlap * channels;
        }

        // How long the song takes to reach its usual loudness: 0 if it starts there. Loudness is measured over
        // half-second windows every 50 ms and compared with the song's median window; capped at 2.5 s.
        static int FadeInFrames(short[] samples, int channels, int rate)
        {
            int total = samples.Length / channels, window = rate / 2, hop = rate / 20;
            if (total < window * 4) return 0;
            var levels = new System.Collections.Generic.List<double>();
            for (int start = 0; start + window <= total; start += hop)
            {
                double sum = 0;
                for (int f = start; f < start + window; f += 4)
                    for (int c = 0; c < channels; c++) { double v = samples[f * channels + c]; sum += v * v; }
                levels.Add(sum);
            }
            var sorted = new System.Collections.Generic.List<double>(levels);
            sorted.Sort();
            double target = sorted[sorted.Count / 2] * 0.64; // 80 % of the median loudness, as power
            int cap = rate * 5 / 2;
            for (int k = 0; k < levels.Count; k++)
            {
                if (levels[k] < target) continue;
                // The window that reaches it starts here; the fade is done by the window's middle.
                int frames = k == 0 ? 0 : k * hop + window / 2;
                return Math.Min(frames, cap);
            }
            return 0;
        }

        internal static Stream Open(string file)
        {
            if (file == null) return null;
            if (Platform.OpenMusicFile != null) return Platform.OpenMusicFile(file);
            string path = Find(file);
            if (path != null) return File.OpenRead(path);
            return typeof(Music).Assembly.GetManifestResourceStream("music/" + Path.GetFileNameWithoutExtension(file) + ".swm");
        }

        // A WAV or a packed song, told apart by the first bytes. The stream must be seekable.
        public static short[] ReadSong(Stream stream, out int channels, out int rate)
        {
            var head = new byte[4];
            int got = stream.Read(head, 0, 4);
            if (got == 4 && head[0] == 'S' && head[1] == 'W' && head[2] == 'Z' && head[3] == '1')
            {
                using (var inflater = new System.IO.Compression.DeflateStream(stream, System.IO.Compression.CompressionMode.Decompress, true))
                using (var packed = new MemoryStream())
                {
                    inflater.CopyTo(packed); packed.Position = 0;
                    return Adpcm.Decode(packed, out channels, out rate);
                }
            }
            stream.Position -= got;
            if (Adpcm.IsPacked(head)) return Adpcm.Decode(stream, out channels, out rate);
            return ReadWav(stream, out channels, out rate);
        }

        static string Find(string file)
        {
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
            using (Stream s = File.OpenRead(path)) return ReadWav(s, out channels, out rate);
        }

        // The stream must be seekable (asset streams are copied into memory first).
        public static short[] ReadWav(Stream stream, out int channels, out int rate)
        {
            using (var r = new BinaryReader(stream))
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
