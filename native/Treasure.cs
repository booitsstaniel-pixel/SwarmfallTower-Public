using System;

namespace Swarmfall
{
    // The rare Porkcelin (user, 2026-12-11). Once in each zone (and every few minutes in Survival) there is a small
    // chance, raised by luck, that a Porkcelin hops out. It runs from you and never attacks. Break it before it gets
    // away for a shower of gold; the first one ever broken shows its box on the roster.
    sealed class Treasure
    {
        public const string Id = "porkcelin";
        const float Chance = 0.025f;
        const float Window = 240;
        const float Life = 30;
        const float HpScale = 6;
        const float SpeedScale = 1.8f;
        const int GoldCoins = 30;

        readonly Run run;
        float windowT, rollAt, lifeT;
        bool rolled;
        int uid;

        public Treasure(Run run)
        {
            this.run = run;
            Reset();
        }

        public void Reset()
        {
            windowT = 0;
            rollAt = M.Range(40, 200);
            rolled = false;
            uid = 0;
        }

        // Chance per zone, with luck: +1 luck doubles it.
        public float ChanceNow { get { return Chance * (1 + M.Max(0, run.Player.Stats.Luck)); } }

        public bool Active { get { return Index() >= 0; } }

        int Index()
        {
            if (uid == 0) return -1;
            Enemies e = run.Enemies;
            for (int i = 0; i < e.Count; i++) if (e.Uid[i] == uid && !e.Dead[i]) return i;
            return -1;
        }

        public void Update(float dt)
        {
            if (uid != 0)
            {
                int i = Index();
                if (i < 0) { uid = 0; return; }
                lifeT -= dt;
                if (lifeT <= 0)
                {
                    Enemies e = run.Enemies;
                    run.Vfx.Burst(e.X[i], e.Y[i] + 1, e.Z[i], 0xffd24a, 20, 6, 0.4f, 0.5f);
                    e.Dead[i] = true;
                    uid = 0;
                    run.Hud.Toast("The Porkcelin got away");
                }
                return;
            }
            if (!run.Director.WildsAllowed) return;
            windowT += dt;
            if (!rolled && windowT >= rollAt)
            {
                rolled = true;
                if (M.Rand() < ChanceNow) Spawn();
            }
            if (windowT >= Window) Reset();
        }

        public void Spawn()
        {
            float x, z;
            run.Director.RingPoint(out x, out z);
            int i = run.Enemies.Spawn(Id, x, z, run.Director.CurrentHpMult * HpScale, run.Director.CurrentDmgMult, Flag.Treasure);
            if (i < 0) return;
            run.Enemies.Speed[i] *= SpeedScale;
            uid = run.Enemies.Uid[i];
            lifeT = Life;
            bool known = run.Profile.Get("porkcelinBroken") > 0;
            run.Hud.Banner("A " + (known ? "Porkcelin" : "porcelain pig") + " appeared!", "Break it before it gets away");
            run.Audio.Alarm();
        }

        // Called by Run when it breaks.
        public void OnBroken(float x, float y, float z)
        {
            uid = 0;
            bool first = run.Profile.Get("porkcelinBroken") == 0;
            run.Profile.Add("porkcelinBroken");
            for (int k = 0; k < GoldCoins; k++) run.Pickups.Spawn(Pickups.Coin, x, y + 0.5f, z, 2 + run.Zone * 2);
            run.Vfx.Burst(x, y + 1, z, 0xffd24a, 50, 10, 0.5f, 0.8f);
            run.Audio.Coin();
            run.RunNews.Add("Broke a Porkcelin");
            if (first) run.Hud.Banner("You broke a Porkcelin!", "A new box has appeared on your roster");
            else run.Hud.Banner("Porkcelin broken!", "Gold everywhere");
        }
    }
}
