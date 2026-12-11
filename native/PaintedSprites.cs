using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace Swarmfall
{
    // Painted sheets stay separate from the compact icon/silhouette atlas. Only recently visible
    // species keep GPU textures; decoded CPU images are released immediately after upload.
    sealed partial class Renderer
    {
        sealed class PaintedSlot
        {
            public uint Texture;
            public Batch Batch = new Batch(2400);
            public int Used;
        }
        readonly Dictionary<string, PaintedSlot> painted = new Dictionary<string, PaintedSlot>();
        readonly HashSet<string> noPainted = new HashSet<string>();
        int paintedTick;
        void BeginPainted()
        {
            paintedTick++;
            foreach (var slot in painted.Values) slot.Batch.Reset();
        }
        bool PaintedSprite(float x, float y, float z, float w, float h, int frame, bool flip, float r, float g, float b)
        {
            string name; int local;
            if (!run.Atlas.PaintedSheet(frame, out name, out local) || noPainted.Contains(name)) return false;
            PaintedSlot slot;
            if (!painted.TryGetValue(name, out slot))
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "creatures-hd", name + ".png");
                using (Stream input = File.Exists(path) ? File.OpenRead(path) : Assembly.GetExecutingAssembly().GetManifestResourceStream("creatures-hd/" + name + ".png"))
                {
                    if (input == null) { noPainted.Add(name); return false; }
                    Pixels p = Platform.Decode(input, path);
                    if (p.Width != 768 || p.Height != 1024) throw new InvalidDataException(path + " must have 6 by 8 cells of 128 pixels.");
                    byte[] rgba = new byte[p.Width * p.Height * 4];
                    for (int i = 0; i < p.Argb.Length; i++) { uint c = p.Argb[i]; rgba[i * 4] = (byte)Pixels.R(c); rgba[i * 4 + 1] = (byte)Pixels.G(c); rgba[i * 4 + 2] = (byte)Pixels.B(c); rgba[i * 4 + 3] = (byte)Pixels.A(c); }
                    slot = new PaintedSlot();
                    slot.Texture = UploadTexture(rgba, p.Width, p.Height, Gl.LINEAR, Gl.CLAMP);
                    painted.Add(name, slot);
                }
            }
            slot.Used = paintedTick;
            Billboard(slot.Batch, x, y, z, w, h, local, 0, 0, flip, r, g, b, 1, true);
            return true;
        }
        void DrawPainted()
        {
            Gl.Enable(Gl.BLEND);
            Gl.AlphaFunc(Gl.GREATER, 0.01f);
            var expired = new List<string>();
            foreach (var item in painted)
            {
                PaintedSlot slot = item.Value;
                if (slot.Used == paintedTick) { Gl.BindTexture(Gl.TEXTURE_2D, slot.Texture); slot.Batch.Draw(); }
                // Keep two seconds at 60fps to avoid decoding on brief camera turns, then evict.
                if (paintedTick - slot.Used > 120) { Gl.DeleteTextures(1, ref slot.Texture); slot.Batch.Free(); expired.Add(item.Key); }
            }
            foreach (string name in expired) painted.Remove(name);
            Gl.Disable(Gl.BLEND);
            Gl.AlphaFunc(Gl.GREATER, 0.5f);
        }
        void ReleasePainted(bool contextLost)
        {
            foreach (var slot in painted.Values) { if (!contextLost) Gl.DeleteTextures(1, ref slot.Texture); slot.Batch.Free(); }
            painted.Clear(); noPainted.Clear();
        }
    }
}
