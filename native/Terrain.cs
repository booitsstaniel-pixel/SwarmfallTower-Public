using System;
using System.Collections.Generic;

namespace Swarmfall
{
    sealed class Collider
    {
        public float X, Z, R, Top, Base;
        public bool Tall;
        public bool Scenery;
        public int Sides;
        public float EdgeRadius(float dx,float dz)
        {
            if(Sides<3)return R;
            float sector=M.Tau/Sides,angle=(float)Math.Atan2(dz,dx);
            float local=((angle%sector)+sector)%sector-sector*0.5f;
            return R*M.Cos(sector*0.5f)/M.Cos(local);
        }
        public bool Contains(float x,float z,float inset=0)
        {
            float dx=x-X,dz=z-Z,d2=dx*dx+dz*dz;if(d2>R*R)return false;
            float edge=M.Max(0,EdgeRadius(dx,dz)-inset);return d2<edge*edge;
        }
    }

    sealed class Prop
    {
        public float X, Y, Z, S, H, Yaw;
        public bool Glow;
    }

    class GroundPatch
    {
        public float X, Z, Radius;
        public float Edge(float angle) { return Radius*(1+0.07f*M.Sin(angle*3)+0.04f*M.Sin(angle*5+1.3f)); }
        public bool Contains(float x,float z) { float dx=x-X,dz=z-Z;return M.Hypot(dx,dz)<Edge((float)Math.Atan2(dz,dx)); }
    }

    sealed class Quicksand : GroundPatch { }

    // A walled bowl: heightfield ground plus round pillars (tall) and plinths (jumpable).
    // Holds only the data, so the simulation can run without a window. Renderer.cs turns it into geometry.
    sealed partial class Terrain
    {
        public const int Half = 124;
        public const int Step = 2;
        public const int GridSize = Half * 2 / Step + 1;
        public const float ArenaRadius = 112;

        public readonly float[] Heights = new float[GridSize * GridSize];
        public readonly float[] Shades = new float[GridSize * GridSize];
        public readonly List<Collider> Colliders = new List<Collider>();
        public readonly List<Prop> Props = new List<Prop>();
        public readonly List<Quicksand> Sand = new List<Quicksand>();
        public bool IsMoss { get { return Biome.Name == "Moss Vault"; } }
        public bool IsCrystal { get { return Biome.Name == "Crystal Caves"; } }
        public bool IsMesa { get { return Biome.Name == "Arid Mesas"; } }
        public bool IsValley { get { return Biome.Name == "Drowned Valley"; } }
        public const float RushRadius = 32;
        public readonly bool Compact;
        public float PlayableRadius { get { return Compact ? RushRadius : IsCrystal ? 96 : ArenaRadius; } }
        public readonly List<GroundPatch> Ice = new List<GroundPatch>();
        public bool OnIce(float x,float z)
        {
            foreach(GroundPatch p in Ice) if(p.Contains(x,z)) return true;
            return false;
        }

        // The same radius is used by the ground mesh and movement test. No persistent status.
        public float GroundSpeed(float x, float z)
        {
            if(IsValley && CanalDepth(x,z)>1.4f)return 0.52f;
            foreach (Quicksand q in Sand)
                if (q.Contains(x,z)) return 0.48f;
            return 1;
        }
        public readonly Biome Biome;

        public Terrain(uint seed, Biome biome,int layoutVersion=1, bool compact=false)
        {
            Biome = biome;Seed=seed;LayoutVersion=layoutVersion;Compact=compact;
            PlanLayout(seed);MesaPits=layoutVersion==0?LegacyMesaPits:plannedPits.ToArray();
            var noise = new Noise(seed);
            var rng = new SeededRandom(seed ^ 0x51f15e);
            for (int z = 0; z < GridSize; z++)
            {
                for (int x = 0; x < GridSize; x++)
                {
                    float wx = x * Step - Half;
                    float wz = z * Step - Half;
                    float r = M.Hypot(wx, wz);
                    // Terraced hills: flat ledges joined by short steep banks, so the map has high ground to find.
                    float raw = (noise.Fbm(wx * 0.019f + 11, wz * 0.019f + 7, 3) - 0.42f) * 30;
                    float band = (float)Math.Floor(raw / 3.2f);
                    float terraced = (band + M.Smoothstep(0.3f, 0.7f, raw / 3.2f - band)) * 3.2f;
                    float hills = terraced * M.Smoothstep(12, 38, r) * (IsCrystal ? 0.4f : 1);
                    float rim = M.Smoothstep(ArenaRadius - 2, ArenaRadius + 8, r) * 16;
                    Heights[z * GridSize + x] = hills + rim;
                    if(IsMesa) Heights[z*GridSize+x] = MesaClearance(wx,wz)>=0 ? MesaTop(wx,wz) : -72;
                    if(IsValley) Heights[z*GridSize+x] = ValleyFloor(wx,wz);
                    if(IsCrystal && LayoutVersion>0)Heights[z*GridSize+x]+=6*M.Smoothstep(0,4,-LayoutClearance(wx,wz));
                    Shades[z * GridSize + x] = 0.72f + noise.Fbm(wx * 0.09f, wz * 0.09f, 2) * 0.6f;
                }
            }
            if(!IsMesa)ApplyLowRims();
            if(IsCrystal) FrozenWater();
            ScatterColliders(rng);
            ScatterProps(rng);
            if(IsCrystal) CrystalMine();
            if(IsMesa) BuildMesas();
            if(IsValley) BuildValley();
            if(IsMoss && LayoutVersion>0)BuildJungle(rng);
            if (IsMoss && LayoutVersion==0)
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = i * M.Tau / 12 + 0.18f;
                    float d = 24 + (i % 3) * 24;
                    float x = M.Cos(a)*d, z = M.Sin(a)*d, radius = 3.8f + (i%3)*0.7f;
                    bool blocked = false;
                    foreach (Collider c in Colliders) if (M.Hypot(c.X-x,c.Z-z)<c.R+radius+2) blocked=true;
                    if (!blocked) Sand.Add(new Quicksand { X=x, Z=z, Radius=radius });
                }
                // One clear, predictable trap near the starting clearing, away from the spawn.
                Sand.Add(new Quicksand { X=9, Z=-10, Radius=3.6f });
                for (int i=Colliders.Count-1;i>=0;i--)
                    if (M.Hypot(Colliders[i].X-9,Colliders[i].Z+10)<Colliders[i].R+6) Colliders.RemoveAt(i);
                // Three broken courtyard walls: spaced blocks leave multiple routes through each ruin.
                for(int ruin=0;ruin<3;ruin++)
                {
                    float cx=ruin==0?0:ruin==1?-48:48,cz=ruin==0?-30:28;
                    Colliders.RemoveAll(c => M.Hypot(c.X-cx,c.Z-cz)<22);
                    for(int j=-4;j<=4;j++)
                    {
                        if(j==0) continue;
                        float x=cx+j*4,z=cz;
                        float h=Math.Abs(j)==1?8.5f:2.0f+(j*j%3)*0.7f;
                        float y=HeightAt(x,z);
                        Colliders.Add(new Collider { X=x,Z=z,R=2.6f,Base=y,Top=y+h,Tall=false });
                    }
                }
                // Keep all hazards out of ruin solids (also makes resumed seeded maps deterministic).
                Sand.RemoveAll(q => Colliders.Exists(c => M.Hypot(c.X-q.X,c.Z-q.Z)<c.R+q.Radius+0.5f));
                // A denser forest belt leaves the center open while enclosing the arena in canopy.
                for(int i=0;i<36;i++)
                {
                    float a=i*M.Tau/36,x=M.Cos(a)*99,z=M.Sin(a)*99,y=HeightAt(x,z);
                    if(!Colliders.Exists(c=>M.Hypot(c.X-x,c.Z-z)<c.R+5))
                        Colliders.Add(new Collider { X=x,Z=z,R=3,Base=y,Top=y+19,Tall=true });
                }
                for(int i=0;i<1100;i++)
                {
                    float a=rng.Next()*M.Tau,d=18+M.Sqrt(rng.Next())*86;
                    float x=M.Cos(a)*d,z=M.Sin(a)*d;
                    if(Math.Abs(x)<5 || Math.Abs(z+30)<4 || Colliders.Exists(c=>M.Hypot(c.X-x,c.Z-z)<c.R+1)) continue;
                    Props.Add(new Prop { X=x,Z=z,Y=HeightAt(x,z),S=0.25f+rng.Next()*0.4f });
                }
                foreach (Prop p in Props) p.Glow=false;
            }
            if (Compact)
            {
                // Keep the guaranteed chest ring, spawn points and portal usable on every seed.
                Colliders.RemoveAll(o => M.Hypot(o.X,o.Z) < 17 + o.R);
                Props.RemoveAll(p => M.Hypot(p.X,p.Z) < 15);
            }
            if(!IsMesa)Props.RemoveAll(p=>M.Hypot(p.X,p.Z)>BoundaryStart-3);
        }

        void FrozenWater()
        {
            if(LayoutVersion>0){BuildMineIce();return;}
            Ice.Add(new GroundPatch { X=10,Z=-11,Radius=6 });
            for(int i=0;i<9;i++)
            {
                float a=i*M.Tau/9+0.4f,d=36+(i%3)*19;
                Ice.Add(new GroundPatch { X=M.Cos(a)*d,Z=M.Sin(a)*d,Radius=5.5f+(i%3) });
            }
            foreach(GroundPatch p in Ice)
            {
                float level=HeightAt(p.X,p.Z)-0.12f;
                for(int z=0;z<GridSize;z++) for(int x=0;x<GridSize;x++)
                {
                    float wx=x*Step-Half,wz=z*Step-Half;
                    float distance=M.Hypot(wx-p.X,wz-p.Z);
                    float mix=1-M.Smoothstep(p.Radius*0.85f,p.Radius*1.35f,distance);
                    int at=z*GridSize+x;Heights[at]=M.Lerp(Heights[at],level,mix);
                }
            }
        }

        void CrystalMine()
        {
            if(LayoutVersion>0){BuildMineWalls();return;}
            // Frozen pools and the three timber-framed passageways stay clear of solid pillars.
            Colliders.RemoveAll(c => Ice.Exists(p=>M.Hypot(c.X-p.X,c.Z-p.Z)<c.R+p.Radius*1.12f+1)
                || (Math.Abs(c.X)<9 && c.Z < -20 && c.Z > -74));
            foreach(Prop p in Props) p.Glow=false;
            for(int i=0;i<64;i++)
            {
                float a=i*M.Tau/64,x=M.Cos(a)*104,z=M.Sin(a)*104,y=HeightAt(x,z);
                Colliders.Add(new Collider { X=x,Z=z,R=5.8f,Base=y,Top=y+25,Tall=true });
            }
        }

        void ScatterColliders(SeededRandom rng)
        {
            int tries = 0;
            while (Colliders.Count < 90 && tries++ < 1500)
            {
                float angle = rng.Next() * M.Tau;
                float dist = 16 + M.Sqrt(rng.Next()) * (ArenaRadius - 22);
                float x = M.Cos(angle) * dist;
                float z = M.Sin(angle) * dist;
                bool tall = rng.Next() < 0.45f;
                float r = tall ? 1.5f + rng.Next() : 2.2f + rng.Next() * 2.2f;
                bool blocked = false;
                foreach (Collider o in Colliders) if (M.Hypot(o.X - x, o.Z - z) < o.R + r + 3.5f) blocked = true;
                if (blocked) continue;
                float baseY = HeightAt(x, z);
                Colliders.Add(new Collider { X = x, Z = z, R = r, Base = baseY, Top = baseY + (tall ? 18 : 1.2f + rng.Next() * 1.2f), Tall = tall });
            }
        }

        void ScatterProps(SeededRandom rng)
        {
            for (int i = 0; i < 760; i++)
            {
                float angle = rng.Next() * M.Tau;
                float dist = 7 + M.Sqrt(rng.Next()) * (ArenaRadius - 6);
                float x = M.Cos(angle) * dist;
                float z = M.Sin(angle) * dist;
                float s = 0.2f + rng.Next() * rng.Next() * 1.1f;
                Props.Add(new Prop { X = x, Z = z, Y = HeightAt(x, z) + s * 0.1f, S = s, H = s * (0.5f + rng.Next()), Yaw = rng.Next() * M.Tau, Glow = rng.Next() < 0.16f });
            }
        }

        // Ground height with bilinear lookup. Cheap enough to call per enemy, per frame.
        public float HeightAt(float x, float z)
        {
            if(IsMesa) return MesaClearance(x,z)>=0 ? MesaTop(x,z) : -72;
            return SampleHeight(Heights,x,z);
        }
        static float SampleHeight(float[] h,float x,float z)
        {
            float gx = M.Clamp((x + Half) / Step, 0, GridSize - 1.001f);
            float gz = M.Clamp((z + Half) / Step, 0, GridSize - 1.001f);
            int ix = (int)gx;
            int iz = (int)gz;
            float fx = gx - ix;
            float fz = gz - iz;
            int i = iz * GridSize + ix;
            return (h[i] * (1 - fx) + h[i + 1] * fx) * (1 - fz) + (h[i + GridSize] * (1 - fx) + h[i + GridSize + 1] * fx) * fz;
        }

        // Where something at height y would land: the ground, or a plinth it is above.
        public float Surface(float x, float z, float y)
        {
            float top = HeightAt(x, z);
            if(IsValley && CanalDepth(x,z)>1.4f)top=M.Max(top,-0.45f);
            for (int k = 0; k < Colliders.Count; k++)
            {
                Collider o = Colliders[k];
                float dx = x - o.X;
                float dz = z - o.Z;
                if (o.Contains(x,z) && o.Top <= y + 0.7f && o.Top > top) top = o.Top;
            }
            return top;
        }

        // The height the camera must stay above: the ground, or the top of a low plinth. Tall pillars don't count.
        public float CameraFloor(float x, float z)
        {
            float top = HeightAt(x, z);
            for (int k = 0; k < Colliders.Count; k++)
            {
                Collider o = Colliders[k];
                float dx = x - o.X;
                float dz = z - o.Z;
                if ((!o.Tall || o.Scenery) && o.Top > top && o.Contains(x,z)) top = o.Top;
            }
            return top;
        }

        public bool InBounds(float x, float z, float margin)
        {
            if(IsMesa) return MesaClearance(x,z)>margin+2.5f;
            float r = PlayableRadius - margin;
            return x * x + z * z < r * r;
        }

        // Slide a circle out of any collider it overlaps and back inside the arena.
        public void PushOut(ref float x, ref float z, float radius, float y = float.NegativeInfinity, bool allowDrop = false)
        {
            for (int k = 0; k < Colliders.Count; k++)
            {
                Collider o = Colliders[k];
                if (y >= o.Top - 0.7f) continue;
                float dx = x - o.X;
                float dz = z - o.Z;
                float min = o.R + radius;
                float d2 = dx * dx + dz * dz;
                if(d2<min*min && o.Sides>=3)min=o.EdgeRadius(dx,dz)+radius;
                if (d2 < min * min)
                {
                    float d = M.Sqrt(d2);
                    if (d < 0.001f) { dx=1;dz=0;d=1; }
                    x = o.X + dx / d * min;
                    z = o.Z + dz / d * min;
                }
            }
            if (Compact && !IsMesa)
            {
                float d = M.Hypot(x,z), limit = RushRadius - radius;
                if (d > limit) { x *= limit/d; z *= limit/d; }
            }
            if(IsMesa) { if(!allowDrop) ClampToMesa(ref x,ref z,radius);return; }
            // Spawn placement stays at the foot of the visible rim. Actual movement collides with its slope.
            if(float.IsNegativeInfinity(y))
            {
                if(IsValley && LayoutVersion>0)PlaceOnBank(ref x,ref z,radius);
                if(IsCrystal && LayoutVersion>0)ProjectToLayout(ref x,ref z,radius+2);
                PlaceInsideRim(ref x,ref z,radius);
            }
        }

        public bool BlocksShot(float x, float y, float z)
        {
            for (int k = 0; k < Colliders.Count; k++)
            {
                Collider o = Colliders[k];
                float dx = x - o.X;
                float dz = z - o.Z;
                if (y < o.Top && y>=o.Base-1 && o.Contains(x,z)) return true;
            }
            return y < HeightAt(x, z);
        }
    }
}
