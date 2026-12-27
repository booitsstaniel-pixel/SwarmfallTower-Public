using System;
using System.Collections.Generic;

namespace Swarmfall
{
    sealed partial class Terrain
    {
        // Keep the center and the approach to each pickup open. The existing biome
        // builders supply the ruins, walls, ledges and surface effects around them.
        void PlanArena()
        {
            LayoutMood = "Arena Rush";
            Rooms.Add(new LayoutRoom { R = RushRadius, Dry = true });
            float x = M.Cos(layoutAngle) * 23, z = M.Sin(layoutAngle) * 23;
            if (IsValley)
            {
                FloodPools.Add(new GroundPatch { X = x, Z = z, Radius = 7 });
                FloodPools.Add(new GroundPatch { X = -x, Z = -z, Radius = 7 });
                Mark(4, 8, -8, 5, 5);
            }
            else if (IsMesa)
            {
                plannedPits.Add(new GroundPatch { X = x, Z = z, Radius = 3 });
                plannedPits.Add(new GroundPatch { X = -x, Z = -z, Radius = 3 });
                Mark(4, -z, x, 12, 9);
            }
            else if (IsCrystal)
            {
                Ice.Add(new GroundPatch { X = x, Z = z, Radius = 6 });
                Ice.Add(new GroundPatch { X = -x, Z = -z, Radius = 6 });
                Mark(3, -z, x, 9, 8);
            }
            else if (IsMoss)
            {
                Sand.Add(new Quicksand { X = x, Z = z, Radius = 4 });
                Sand.Add(new Quicksand { X = -x, Z = -z, Radius = 4 });
            }
        }
    }

    sealed partial class Director
    {
        public const int ArenaSeconds = 30;
        // Track spawn slots separately from enemy array indices, which change on every sweep.
        readonly Dictionary<int, int> arenaSlots = new Dictionary<int, int>();
        readonly HashSet<int> defeatedSlots = new HashSet<int>();
        // Reserve the normal horde budget and room for wilds even on very deep floors.
        public int ArenaBossCount
        {
            get { return Math.Min(run.Enemies.Capacity - LiveCap - 2, 1 + (run.Zone - 1) / Data.Biomes.Length); }
        }
        public int BossesLeft { get { return ArenaBossCount - defeatedSlots.Count; } }

        void RestoreArena(SaveReader reader, Phase saved)
        {
            foreach (string[] a in reader.All("defeated-slot"))
            {
                int slot = (int)SaveReader.Num(a[0]);
                if (slot >= 0 && slot < ArenaBossCount) defeatedSlots.Add(slot);
            }
            if (saved == Phase.Cleared)
            {
                Phase = Phase.Cleared;
                run.Pickups.SpawnPortal(0, 0);
                run.Hud.Banner("Floor clear", "Collect the gold chests and enter the center portal.");
            }
            else if (saved == Phase.Guardian)
            {
                BeginArenaFight();
            }
        }

        void BeginArenaFight()
        {
            Phase = Phase.Guardian;
            T = 0;
            run.Encounters.CloseArena();
            int count = ArenaBossCount;
            // Every other slot is a giant. The same floor seed always restores the same foes.
            float start = M.Hypot(run.Player.X, run.Player.Z) < 1
                ? -M.Tau / 4 - run.CamYaw
                : M.Atan2(-run.Player.Z, -run.Player.X);
            for (int slot = 0; slot < count; slot++)
            {
                if (defeatedSlots.Contains(slot)) continue;
                int turn = run.Zone - 1 + slot;
                bool giant = turn % 2 == 0;
                EnemyDef def = giant
                    ? run.Roster.Enemies[(int)((run.Terrain.Seed + (uint)slot) % run.Roster.Enemies.Length)]
                    : run.Roster.Bosses[(turn / 2) % run.Roster.Bosses.Length];
                // The first pair flanks the gate instead of spawning between the camera and player.
                float angle = start + (count == 2 ? (slot == 0 ? -0.88f : 0.88f) : M.Tau * slot / count);
                float x = M.Cos(angle) * 14, z = M.Sin(angle) * 14;
                // Keep the warning distance even when the player waits on the perimeter.
                if (M.Hypot(x - run.Player.X, z - run.Player.Z) < 9)
                {
                    x = M.Cos(angle) * 24;
                    z = M.Sin(angle) * 24;
                    if (M.Hypot(x-run.Player.X,z-run.Player.Z) < 9 || !run.Terrain.ValidPlacement(x,z,3))
                    {
                        x = M.Cos(angle) * 4;
                        z = M.Sin(angle) * 4;
                    }
                }
                float hp = (500 + 250 * (run.Zone - 1)) * (1 + run.Heat * 0.5f) * run.Diff.Hp;
                int i = run.Enemies.Spawn(def.Id, x, z, hp / def.Hp, DmgMult, giant ? Flag.Boss | Flag.Giant : Flag.Boss);
                if (i < 0) throw new InvalidOperationException("No enemy slot for the arena boss.");
                arenaSlots.Add(run.Enemies.Uid[i], slot);
                run.Vfx.RingFx(x, run.Terrain.HeightAt(x,z), z, 3, 0xff5da2, 0.8f, 0.12f);
            }
            FocusArenaBoss();
            run.Hud.Banner(BossesLeft == 1 ? "Boss summoned" : BossesLeft + " bosses summoned", "Each boss drops an item. Defeat them all to open the gate.");
            run.Audio.Boom(1.2f);
            run.AddTrauma(0.4f);
        }

        void FocusArenaBoss()
        {
            Enemies e = run.Enemies;
            for (int i = 0; i < e.Count; i++)
            {
                if (e.Dead[i] || !arenaSlots.ContainsKey(e.Uid[i])) continue;
                BossUid = e.Uid[i];
                BossDef = e.Kinds[e.Kind[i]];
                run.Hud.ShowBoss((e.Flags[i] & Flag.Giant) != 0 ? "Giant " + BossDef.Name : BossDef.Name);
                return;
            }
        }

        public void ArenaBossKilled(int uid, float x, float z)
        {
            int slot;
            if (!arenaSlots.TryGetValue(uid, out slot)) return;
            arenaSlots.Remove(uid);
            defeatedSlots.Add(slot);
            run.Encounters.DropBounty(x,z);
            run.Profile.Add("guardians");
            run.Earn(GuardianShards);
            if (BossesLeft > 0)
            {
                FocusArenaBoss();
                run.Hud.Toast("Boss item dropped! " + BossesLeft + " remaining");
                return;
            }
            Phase = Phase.Cleared;
            BossUid = 0;
            BossDef = null;
            run.Profile.Best("arenaBest", run.Zone);
            run.Hud.Toast("Portal open at the center");
            run.Hud.HideBoss();
            run.Audio.LevelUp();
            run.Pickups.Vacuum();
            run.Pickups.SpawnPortal(0, 0);
            run.Hud.Banner("Floor " + run.Zone + " clear", "Claim your gold chests. The center portal leads to floor " + (run.Zone + 1) + ".");
        }
    }
}
