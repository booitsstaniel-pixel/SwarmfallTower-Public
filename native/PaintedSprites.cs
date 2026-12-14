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
            public int Width, Height;
            public PackedPaintedAtlas.Frame[] Frames;
        }
        readonly Dictionary<string, PaintedSlot> painted = new Dictionary<string, PaintedSlot>();
        readonly HashSet<string> noPainted = new HashSet<string>();
        int paintedTick;
        void BeginPainted()
        {
            paintedTick++;
            foreach (var slot in painted.Values) slot.Batch.Reset();
        }
        bool GetPaintedSlot(int frame, out PaintedSlot slot, out int local)
        {
            slot = null; string name;
            if (!run.Atlas.PaintedSheet(frame, out name, out local) || noPainted.Contains(name)) return false;
            if (!painted.TryGetValue(name, out slot))
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "creatures-hd", name + ".png");
                using (Stream input = File.Exists(path) ? File.OpenRead(path) : Assembly.GetExecutingAssembly().GetManifestResourceStream("creatures-hd/" + name + ".png"))
                {
                    if (input == null) { noPainted.Add(name); return false; }
                    Pixels p = Platform.Decode(input, path);
                    if (p.Width != 768 || p.Height != 1024) throw new InvalidDataException(path + " must have 6 by 8 cells of 128 pixels.");
                    bool pack = Environment.GetEnvironmentVariable("SWARMFALL_UNPACKED_HD") != "1";
                    PackedPaintedAtlas layout = pack ? PackedPaintedAtlas.Build(p) : PackedPaintedAtlas.Unpacked(p);
                    slot = new PaintedSlot();
                    slot.Width = layout.Width; slot.Height = layout.Height;
                    slot.Frames = pack ? layout.Frames : null;
                    slot.Texture = UploadTexture(layout.Rgba, layout.Width, layout.Height, Gl.LINEAR, Gl.CLAMP);
                    painted.Add(name, slot);
                }
            }
            slot.Used = paintedTick;
            return true;
        }
        bool PaintedSprite(float x, float y, float z, float w, float h, int frame, bool flip, float r, float g, float b)
        {
            PaintedSlot slot; int local;
            if (!GetPaintedSlot(frame, out slot, out local)) return false;
            if (slot.Frames == null) Billboard(slot.Batch, x, y, z, w, h, local, 0, 0, flip, r, g, b, 1, true);
            else PackedBillboard(slot, x, y, z, w, h, local, flip, r, g, b);
            return true;
        }
        void PackedBillboard(PaintedSlot slot, float x, float y, float z, float w, float h, int frame, bool flip, float r, float g, float b)
        {
            PackedPaintedAtlas.Frame f = slot.Frames[frame];
            float u0 = f.X / (float)slot.Width, u1 = (f.X + f.Width) / (float)slot.Width;
            float v0 = f.Y / (float)slot.Height, v1 = (f.Y + f.Height) / (float)slot.Height;
            if (flip) { float swap = u0; u0 = u1; u1 = swap; }
            CroppedQuad(slot.Batch, f, x, y, z, w, h, flip, u0, v0, u1, v1, r, g, b, 1);
        }
        bool AlignedPaintedLayer(Batch batch, float x, float y, float z, float w, float h, int frame, bool flip,
            float u0, float v0, float u1, float v1, float r, float g, float b, float alpha)
        {
            PaintedSlot slot; int local;
            if (!GetPaintedSlot(frame, out slot, out local) || slot.Frames == null) return false;
            var f = slot.Frames[local];
            float s0 = (flip ? 128 - f.Left - f.Width : f.Left) / 128f, s1 = s0 + f.Width / 128f;
            float t0 = f.Top / 128f, t1 = (f.Top + f.Height) / 128f;
            CroppedQuad(batch, f, x, y, z, w, h, flip, u0 + (u1 - u0) * s0, v0 + (v1 - v0) * t0,
                u0 + (u1 - u0) * s1, v0 + (v1 - v0) * t1, r, g, b, alpha);
            return true;
        }
        void CroppedQuad(Batch batch, PackedPaintedAtlas.Frame f, float x, float y, float z, float w, float h, bool flip,
            float u0, float v0, float u1, float v1, float r, float g, float b, float alpha)
        {
            float left, bottom, right, top; f.Placement(flip, out left, out bottom, out right, out top);
            // The same depth pull as Billboard, so packed sprites don't clip into slopes either.
            float s = DepthPullScale(x, y, z, w, h);
            x = eyeX + (x - eyeX) * s; y = eyeY + (y - eyeY) * s; z = eyeZ + (z - eyeZ) * s;
            left *= w * s; right *= w * s; bottom *= h * s; top *= h * s;
            batch.Quad(
                x + rightX * left + upX * bottom, y + rightY * left + upY * bottom, z + rightZ * left + upZ * bottom,
                x + rightX * right + upX * bottom, y + rightY * right + upY * bottom, z + rightZ * right + upZ * bottom,
                x + rightX * right + upX * top, y + rightY * right + upY * top, z + rightZ * right + upZ * top,
                x + rightX * left + upX * top, y + rightY * left + upY * top, z + rightZ * left + upZ * top,
                u0, v0, u1, v1, r, g, b, alpha);
        }
        void DrawPainted()
        {
            Gl.Enable(Gl.BLEND);
            Gl.AlphaFunc(Gl.GREATER, 0.01f);
            var expired = new List<string>();
            // Two passes (user, 2026-12-11: no sprite art clipping in play). The solid core writes depth, so nearer
            // creatures hide farther ones; the soft fringe is then blended without writing depth, so a nearby
            // creature's faint edge can no longer cut a notch out of one standing behind it.
            Gl.AlphaFunc(Gl.GREATER, 0.5f);
            foreach (var item in painted)
                if (item.Value.Used == paintedTick) { Gl.BindTexture(Gl.TEXTURE_2D, item.Value.Texture); item.Value.Batch.Draw(); }
            Gl.DepthMask(0);
            Gl.AlphaFunc(Gl.LEQUAL, 0.5f);
            foreach (var item in painted)
                if (item.Value.Used == paintedTick) { Gl.BindTexture(Gl.TEXTURE_2D, item.Value.Texture); item.Value.Batch.Draw(); }
            Gl.DepthMask(1);
            foreach (var item in painted)
            {
                PaintedSlot slot = item.Value;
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
