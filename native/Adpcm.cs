using System;
using System.IO;

namespace Swarmfall
{
    // The songs embedded in the exe (user, 2026-12-09: ship the music to public players). Each is IMA ADPCM,
    // 4 bits a sample, a quarter of the WAV, decoded once when the song loads. The build packs them with
    // Encode; the game reads them with Decode.
    // File: "SWM1", channels (int16), rate (int32), samples (int32, interleaved count), then one nibble a
    // sample in interleaved order, low nibble first. Every channel starts at predictor 0, step index 0.
    static class Adpcm
    {
        static readonly int[] Steps =
        {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97,
            107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724,
            796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026,
            4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500,
            20350, 22385, 24623, 27086, 29794, 32767
        };
        static readonly int[] IndexMoves = { -1, -1, -1, -1, 2, 4, 6, 8 };
        const string Magic = "SWM1";

        public static bool IsPacked(byte[] head)
        {
            return head.Length >= 4 && head[0] == 'S' && head[1] == 'W' && head[2] == 'M' && head[3] == '1';
        }

        // Applies one code to a channel's state and returns the new sample. Encoder and decoder share it, so
        // they can never drift apart.
        static int Step(int code, ref int predictor, ref int index)
        {
            int step = Steps[index];
            int delta = step >> 3;
            if ((code & 4) != 0) delta += step;
            if ((code & 2) != 0) delta += step >> 1;
            if ((code & 1) != 0) delta += step >> 2;
            predictor += (code & 8) != 0 ? -delta : delta;
            if (predictor > 32767) predictor = 32767;
            else if (predictor < -32768) predictor = -32768;
            index += IndexMoves[code & 7];
            if (index < 0) index = 0;
            else if (index > 88) index = 88;
            return predictor;
        }

        public static void Encode(short[] samples, int channels, int rate, Stream output)
        {
            var w = new BinaryWriter(output);
            w.Write(Magic.ToCharArray());
            w.Write((short)channels);
            w.Write(rate);
            w.Write(samples.Length);
            var predictor = new int[channels];
            var index = new int[channels];
            var packed = new byte[(samples.Length + 1) / 2];
            for (int i = 0; i < samples.Length; i++)
            {
                int c = i % channels;
                // Tries every code and keeps the closest: a little better than the usual greedy choice.
                int best = 0, bestError = int.MaxValue;
                for (int code = 0; code < 16; code++)
                {
                    int p = predictor[c], x = index[c];
                    int error = Math.Abs(Step(code, ref p, ref x) - samples[i]);
                    if (error < bestError) { bestError = error; best = code; }
                }
                Step(best, ref predictor[c], ref index[c]);
                packed[i >> 1] |= (byte)((i & 1) == 0 ? best : best << 4);
            }
            w.Write(packed);
            w.Flush();
        }

        public static short[] Decode(Stream input, out int channels, out int rate)
        {
            var r = new BinaryReader(input);
            if (new string(r.ReadChars(4)) != Magic) throw new InvalidDataException("not a packed song");
            channels = r.ReadInt16();
            rate = r.ReadInt32();
            int count = r.ReadInt32();
            if (channels < 1 || channels > 2 || count < 0) throw new InvalidDataException("bad packed song");
            byte[] packed = r.ReadBytes((count + 1) / 2);
            if (packed.Length < (count + 1) / 2) throw new InvalidDataException("packed song is cut short");
            var predictor = new int[channels];
            var index = new int[channels];
            var samples = new short[count];
            for (int i = 0; i < count; i++)
            {
                int code = (i & 1) == 0 ? packed[i >> 1] & 15 : packed[i >> 1] >> 4;
                int c = i % channels;
                samples[i] = (short)Step(code, ref predictor[c], ref index[c]);
            }
            return samples;
        }
    }
}
