using System;
using System.Collections.Generic;
using System.IO;

namespace Swarmfall
{
    // Lossless GPU layout only: the authored 6x8 sheet remains the source for
    // editing, UI and masks. Every alpha value is retained; no resampling.
    sealed class PackedPaintedAtlas
    {
        internal struct Frame
        {
            public int X, Y, Width, Height, Left, Top;
            public void Placement(bool flip, out float left, out float bottom, out float right, out float top)
            {
                left = (flip ? 128 - Left - Width : Left) / 128f - .5f;
                right = left + Width / 128f;
                bottom = (128 - Top - Height) / 128f;
                top = (128 - Top) / 128f;
            }
        }
        struct Rect
        {
            public int X, Y, W, H;
            public Rect(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
        }
        sealed class Tile
        {
            public int W, H, Index;
            public uint[] Pixels;
            public ulong Hash;
        }
        public int Width, Height, UniqueFrames;
        public byte[] Rgba;
        public Frame[] Frames;
        const int Cell = 128, Gutter = 2;
        static int Align(int n) { return (n + 15) & ~15; }
        static bool Contains(Rect a, Rect b) { return b.X >= a.X && b.Y >= a.Y && b.X + b.W <= a.X + a.W && b.Y + b.H <= a.Y + a.H; }
        static bool Same(Tile a, Tile b)
        {
            if (a.W != b.W || a.H != b.H || a.Hash != b.Hash) return false;
            for (int i = 0; i < a.Pixels.Length; i++) if (a.Pixels[i] != b.Pixels[i]) return false;
            return true;
        }
        static Rect[] Pack(List<Tile> tiles, int width, out int usedW, out int usedH)
        {
            var free = new List<Rect>(); free.Add(new Rect(0, 0, width, 1024));
            var placed = new Rect[tiles.Count]; usedW = usedH = 0;
            foreach (Tile tile in tiles)
            {
                int w = tile.W + Gutter * 2, h = tile.H + Gutter * 2, pick = -1, shortSide = int.MaxValue, longSide = int.MaxValue;
                for (int i = 0; i < free.Count; i++)
                {
                    Rect f = free[i]; if (w > f.W || h > f.H) continue;
                    int small = Math.Min(f.W - w, f.H - h), large = Math.Max(f.W - w, f.H - h);
                    if (small < shortSide || (small == shortSide && large < longSide)) { pick = i; shortSide = small; longSide = large; }
                }
                if (pick < 0) return null;
                Rect at = new Rect(free[pick].X, free[pick].Y, w, h); placed[tile.Index] = at;
                usedW = Math.Max(usedW, at.X + w); usedH = Math.Max(usedH, at.Y + h);
                var next = new List<Rect>();
                foreach (Rect f in free)
                {
                    if (at.X >= f.X + f.W || at.Y >= f.Y + f.H || at.X + at.W <= f.X || at.Y + at.H <= f.Y) { next.Add(f); continue; }
                    if (at.X > f.X) next.Add(new Rect(f.X, f.Y, at.X - f.X, f.H));
                    if (at.X + at.W < f.X + f.W) next.Add(new Rect(at.X + at.W, f.Y, f.X + f.W - at.X - at.W, f.H));
                    if (at.Y > f.Y) next.Add(new Rect(f.X, f.Y, f.W, at.Y - f.Y));
                    if (at.Y + at.H < f.Y + f.H) next.Add(new Rect(f.X, at.Y + at.H, f.W, f.Y + f.H - at.Y - at.H));
                }
                for (int i = next.Count - 1; i >= 0; i--)
                    for (int j = 0; j < next.Count; j++)
                        if (i != j && Contains(next[j], next[i])) { next.RemoveAt(i); break; }
                free = next;
            }
            return placed;
        }
        public static PackedPaintedAtlas Build(Pixels source)
        {
            if (source.Width != 768 || source.Height != 1024) throw new InvalidDataException("Packed HD source must have 48 cells of 128 pixels.");
            var frames = new Frame[48]; var aliases = new int[48]; var tiles = new List<Tile>();
            for (int frame = 0; frame < 48; frame++)
            {
                int sx = frame % 6 * Cell, sy = frame / 6 * Cell, left = Cell, top = Cell, right = 0, bottom = 0;
                for (int y = 0; y < Cell; y++) for (int x = 0; x < Cell; x++)
                    if (Pixels.A(source.Get(sx + x, sy + y)) != 0)
                    {
                        // Edge-touching future art may intentionally sample its
                        // neighbour under LINEAR filtering. Preserve that sheet.
                        if (x == 0 || y == 0 || x == Cell - 1 || y == Cell - 1) return Unpacked(source);
                        left = Math.Min(left, x); top = Math.Min(top, y); right = Math.Max(right, x + 1); bottom = Math.Max(bottom, y + 1);
                    }
                if (left == Cell) { left = top = 0; right = bottom = 1; }
                // Retain original transparent edge RGB for identical LINEAR filtering.
                // Compact rims extend four HD pixels beyond the opaque image.
                // Include them so every coplanar layer uses identical vertices.
                left = Math.Max(0, left - 6); top = Math.Max(0, top - 6); right = Math.Min(Cell, right + 6); bottom = Math.Min(Cell, bottom + 6);
                var tile = new Tile { W = right - left, H = bottom - top, Index = tiles.Count, Hash = 14695981039346656037UL };
                tile.Pixels = new uint[tile.W * tile.H];
                for (int y = 0; y < tile.H; y++) for (int x = 0; x < tile.W; x++)
                {
                    uint c = source.Get(sx + left + x, sy + top + y); tile.Pixels[y * tile.W + x] = c;
                    unchecked { tile.Hash = (tile.Hash ^ c) * 1099511628211UL; }
                }
                int alias = -1;
                foreach (Tile old in tiles) if (Same(tile, old)) { alias = old.Index; break; }
                if (alias < 0) { alias = tile.Index; tiles.Add(tile); }
                aliases[frame] = alias;
                frames[frame] = new Frame { Width = tile.W, Height = tile.H, Left = left, Top = top };
            }
            tiles.Sort(delegate(Tile a, Tile b) { int c = (b.W * b.H).CompareTo(a.W * a.H); return c != 0 ? c : a.Index.CompareTo(b.Index); });
            Rect[] best = null; int bestW = 768, bestH = 1024;
            for (int width = 128; width <= 1024; width += 32)
            {
                int w, h; Rect[] layout = Pack(tiles, width, out w, out h); if (layout == null) continue;
                w = Align(w); h = Align(h);
                if (w * h < bestW * bestH) { best = layout; bestW = w; bestH = h; }
            }
            // Never turn a pathological sheet into a larger GPU texture.
            if (best == null) return Unpacked(source);
            var result = new PackedPaintedAtlas { Width = bestW, Height = bestH, UniqueFrames = tiles.Count, Rgba = new byte[bestW * bestH * 4], Frames = frames };
            foreach (Tile tile in tiles)
            {
                Rect at = best[tile.Index];
                for (int y = 0; y < tile.H; y++) for (int x = 0; x < tile.W; x++)
                {
                    uint c = tile.Pixels[y * tile.W + x]; int i = ((at.Y + Gutter + y) * bestW + at.X + Gutter + x) * 4;
                    result.Rgba[i] = (byte)Pixels.R(c); result.Rgba[i + 1] = (byte)Pixels.G(c); result.Rgba[i + 2] = (byte)Pixels.B(c); result.Rgba[i + 3] = (byte)Pixels.A(c);
                }
            }
            for (int i = 0; i < frames.Length; i++) { Rect at = best[aliases[i]]; frames[i].X = at.X + Gutter; frames[i].Y = at.Y + Gutter; }
            return result;
        }
        public static PackedPaintedAtlas Unpacked(Pixels source)
        {
            var result = new PackedPaintedAtlas { Width = source.Width, Height = source.Height, UniqueFrames = 48, Rgba = new byte[source.Width * source.Height * 4], Frames = new Frame[48] };
            for (int i = 0; i < source.Argb.Length; i++)
            {
                uint c = source.Argb[i]; result.Rgba[i * 4] = (byte)Pixels.R(c); result.Rgba[i * 4 + 1] = (byte)Pixels.G(c); result.Rgba[i * 4 + 2] = (byte)Pixels.B(c); result.Rgba[i * 4 + 3] = (byte)Pixels.A(c);
            }
            for (int i = 0; i < 48; i++) result.Frames[i] = new Frame { X = i % 6 * Cell, Y = i / 6 * Cell, Width = Cell, Height = Cell };
            return result;
        }
    }
}
