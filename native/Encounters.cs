using System;
using System.Collections.Generic;

namespace Swarmfall
{
    enum EncKind { Chest, Cursed, TradeAltar, Risk, Charge, Fossil, Pod, Merchant, Machine, Stone, Bounty }

    sealed class Encounter
    {
        public EncKind Type;
        public float X, Y, Z, ChargeT, Markup = 1;
        public int Cost;
        public bool Used;
        public Trade[] Trades;
    }

    // Everything worth walking to on the map. Each zone scatters a fresh set.
    sealed class Encounters
    {
        const float Reach = 3.2f;
        const float ChargeRadius = 5;
        const float ChargeTime = 7;
        const float PodRadius = 13;
        readonly Run run;
        public readonly List<Encounter> Items = new List<Encounter>();
        // How many came from the zone's own layout; later ones (dropped chests) are added during play.
        public int Placed;

        public Encounters(Run run) { this.run = run; }

        Encounter Place(EncKind type, SeededRandom rng, float inner = 14, float outer = Terrain.ArenaRadius - 8)
        {
            for (int tries = 0; tries < (run.Terrain.LayoutVersion>0?180:40); tries++)
            {
                float a = rng.Next() * M.Tau;
                float d = inner + M.Sqrt(rng.Next()) * (outer - inner);
                float x = M.Cos(a) * d;
                float z = M.Sin(a) * d;
                run.Terrain.PushOut(ref x, ref z, 2);
                if(run.Terrain.LayoutVersion>0 && !run.Terrain.ValidPlacement(x,z,2.5f))continue;
                bool blocked = false;
                foreach (Encounter o in Items) if (M.Hypot(o.X - x, o.Z - z) < 12) blocked = true;
                if (blocked) continue;
                var e = new Encounter { Type = type, X = x, Z = z, Y = run.Terrain.HeightAt(x, z) };
                Items.Add(e);
                return e;
            }
            return null;
        }

        public void Populate(int zone, uint seed)
        {
            var rng = new SeededRandom(seed ^ 0x9e37);
            Items.Clear();
            if (run.Arena)
            {
                PopulateArena(rng);
                return;
            }
            for (int k = 0; k < 6; k++)
            {
                Encounter c = Place(EncKind.Chest, rng);
                if (c != null) c.Cost = (int)Math.Round((12 + zone * 6) * (1 + rng.Next() * 0.3f));
            }
            for (int k = 0; k < 3; k++) Place(EncKind.Cursed, rng);
            for (int k = 0; k < 2; k++)
            {
                Encounter t = Place(EncKind.TradeAltar, rng);
                if (t != null) t.Trades = new[] { M.Pick(Data.Trades), M.Pick(Data.Trades), M.Pick(Data.Trades) };
            }
            Place(EncKind.Risk, rng);
            for (int k = 0; k < 3; k++) Place(EncKind.Charge, rng);
            Place(EncKind.Fossil, rng);
            for (int k = 0; k < 5; k++) Place(EncKind.Pod, rng);
            Place(EncKind.Merchant, rng, 18, 60);
            Place(EncKind.Machine, rng, 18, 60);
            Place(EncKind.Stone, rng, 45, Terrain.ArenaRadius - 10);
            // One free chest close by, so the first thing you find pays off.
            Place(EncKind.Chest, rng, 8, 14);
        }

        public void MarkStoneUsed()
        {
            foreach (Encounter o in Items) if (o.Type == EncKind.Stone) o.Used = true;
        }

        void PopulateArena(SeededRandom rng)
        {
            Items.Add(new Encounter { Type = EncKind.Stone, Y = run.Terrain.HeightAt(0,0) });
            // The inner ring stays clear of biome hazards. Seeded positions keep save indices stable.
            EncKind[] stations = { EncKind.Charge, EncKind.Fossil, EncKind.Risk, EncKind.Merchant, EncKind.Machine };
            int count = 4 + (run.Zone % 2 == 0 ? 1 : 0);
            float angle = rng.Next() * M.Tau;
            for (int k = 0; k < count; k++)
            {
                float a = angle + M.Tau * k / count;
                float x = M.Cos(a) * 12, z = M.Sin(a) * 12;
                EncKind type = k < 3 ? EncKind.Chest : stations[(run.Zone - 1 + k - 3) % stations.Length];
                Items.Add(new Encounter { Type = type, X = x, Z = z, Y = run.Terrain.HeightAt(x,z),
                    Cost = type == EncKind.Chest && k > 0 ? 4 + run.Zone * 2 : 0 });
            }
        }

        public bool AtGate { get { Encounter o = Nearest(); return o != null && o.Type == EncKind.Stone; } }

        public void CloseArena()
        {
            for (int i = 0; i < Placed; i++) Items[i].Used = true;
        }

        public void DropBounty(float x, float z)
        {
            // Flying foes can die over pits. The portal must have its own interaction space.
            if (!run.Terrain.ValidPlacement(x,z,2) || M.Hypot(x,z) < 6)
            {
                x = 7;
                z = 0;
            }
            Items.Add(new Encounter { Type = EncKind.Bounty, X = x, Z = z, Y = run.Terrain.HeightAt(x,z) });
            run.Vfx.RingFx(x,run.Terrain.HeightAt(x,z),z,2,0xffd24a,0.8f,0.18f);
        }

        public void DropChest(float x, float z)
        {
            Items.Add(new Encounter { Type = EncKind.Chest, X = x, Z = z, Y = run.Terrain.HeightAt(x, z) });
        }

        public Encounter Nearest()
        {
            Player p = run.Player;
            Encounter best = null;
            float bestD = Reach;
            foreach (Encounter o in Items)
            {
                if (o.Used || o.Type == EncKind.Charge || o.Type == EncKind.Pod) continue;
                float d = M.Hypot(o.X - p.X, o.Z - p.Z);
                if (d < bestD)
                {
                    bestD = d;
                    best = o;
                }
            }
            return best;
        }

        public string Prompt()
        {
            Player p = run.Player;
            foreach (Encounter o in Items)
            {
                if (o.Type == EncKind.Charge && !o.Used && M.Hypot(o.X - p.X, o.Z - p.Z) < ChargeRadius)
                    return "Stay in the circle: " + (int)Math.Round(o.ChargeT * 100) + "%";
            }
            Encounter n = Nearest();
            if (n == null) return "";
            switch (n.Type)
            {
                case EncKind.Chest: return n.Cost > 0 ? "E: open chest (" + n.Cost + " gold, you have " + run.Money + ")" : "E: open chest (free)";
                case EncKind.Cursed: return "E: open cursed chest (free... are you sure?)";
                case EncKind.TradeAltar: return "E: trade one stat for another";
                case EncKind.Risk: return "E: Greed Altar - raise difficulty for more XP and loot";
                case EncKind.Fossil: return "E: explore the Dig Site (costs max HP)";
                case EncKind.Merchant: return "E: browse Boarder's stall";
                case EncKind.Machine: return "E: Fusion Pedestal - fuse two max-level moves";
                case EncKind.Bounty: return "E: collect boss item";
                case EncKind.Stone: return run.Arena ? "E: Gate Obelisk - end looting and summon now" : "E: Guardian Stone - challenge the guardian now";
                default: return "";
            }
        }

        public void Interact()
        {
            Encounter o = Nearest();
            if (o == null) return;
            Hud hud = run.Hud;
            IGameAudio audio = run.Audio;
            Vfx vfx = run.Vfx;
            switch (o.Type)
            {
                case EncKind.Bounty:
                    o.Used = true;
                    var rewards = Upgrades.RollItemCards(run.Player, 1, 1);
                    if (rewards.Count == 0) rewards = Upgrades.RollItemCards(run.Player, 1, 0);
                    if (rewards.Count > 0)
                    {
                        rewards[0].Run();
                        hud.Toast(rewards[0].Title + " - " + rewards[0].Tag);
                    }
                    else
                    {
                        run.Money += 30;
                        hud.Toast("All items at maximum: +30 gold");
                    }
                    audio.LevelUp();
                    vfx.Burst(o.X, o.Y + 1, o.Z, 0xffd24a, 26, 7);
                    break;
                case EncKind.Chest:
                    if (run.Money < o.Cost)
                    {
                        hud.Toast("You need " + o.Cost + " gold to open this");
                        audio.Denied();
                        return;
                    }
                    run.Money -= o.Cost;
                    o.Used = true;
                    vfx.Burst(o.X, o.Y + 1, o.Z, 0xffd24a, 26, 7);
                    audio.Coin();
                    QueueItemChoice("You found items", "Pick one", 0);
                    break;
                case EncKind.Cursed:
                    o.Used = true;
                    vfx.Burst(o.X, o.Y + 1, o.Z, 0xb98cff, 30, 8);
                    hud.Toast("It was a trap");
                    audio.Alarm();
                    run.Director.SummonAdds(o.X, o.Z, 8 + run.Zone * 4);
                    QueueItemChoice("The curse pays out", "Pick one", 1);
                    break;
                case EncKind.TradeAltar:
                    OpenTrade(o);
                    break;
                case EncKind.Risk:
                    o.Used = true;
                    run.Heat += 0.2f;
                    run.Player.Stats.XpGain *= 1.25f;
                    run.LootMult *= 1.25f;
                    hud.Banner("Greed Altar awakened", "+20% difficulty, +25% XP and loot");
                    audio.Alarm();
                    vfx.RingFx(o.X, o.Y, o.Z, 8, 0xff4a5e, 0.6f);
                    break;
                case EncKind.Fossil:
                    OpenFossil(o);
                    break;
                case EncKind.Merchant:
                    OpenShop(o);
                    break;
                case EncKind.Machine:
                    OpenMachine();
                    break;
                case EncKind.Stone:
                    run.Director.SummonGuardian(true);
                    break;
            }
        }

        public void QueueItemChoice(string title, string sub, int minTier)
        {
            int sell = 12 + run.Zone * 6;
            run.QueueChoice(() => new Choice
            {
                Title = title,
                Sub = sub,
                Cards = Upgrades.RollItemCards(run.Player, 3, minTier),
                CloseLabel = "Take gold instead (+" + sell + ")",
                OnClose = () => run.Money += sell,
            });
        }

        void OpenTrade(Encounter o)
        {
            run.QueueChoice(() =>
            {
                var cards = new List<Card>();
                foreach (Trade t in o.Trades)
                {
                    Trade trade = t;
                    cards.Add(new Card
                    {
                        Key = "trade",
                        Title = trade.UpText,
                        Tag = "Trade",
                        Color = 0x49e0c8,
                        Desc = trade.DownText,
                        Run = () =>
                        {
                            o.Used = true;
                            run.Player.AddStat(trade.Up.Stat, trade.Up.Mul, trade.Up.Value);
                            run.Player.AddStat(trade.Down.Stat, trade.Down.Mul, trade.Down.Value);
                        },
                    });
                }
                return new Choice { Title = "Trade altar", Sub = "One stat rises and another falls for the rest of the run. It answers only once.", CloseLabel = "Not now", Cards = cards };
            });
        }

        void OpenFossil(Encounter o)
        {
            Player player = run.Player;
            Func<float, Action, Action> cost = (share, then) => () =>
            {
                o.Used = true;
                player.AddStat("maxHp", true, -share);
                then();
            };
            run.QueueChoice(() => new Choice
            {
                Title = "Dig Site",
                Sub = "Choose a find to excavate. It grants power, but costs max HP for the rest of the run.",
                CloseLabel = "Not now",
                Cards = new List<Card>
                {
                    new Card { Key = "f1", Title = "Treasure", Tag = "Item", Color = 0xc88cff, Desc = "Choose between 2 epic or better items. -15% max HP.",
                        Run = cost(0.15f, () => run.QueueChoice(() => new Choice { Title = "Excavated Treasure", Sub = "Pick one", Cards = Upgrades.RollItemCards(player, 2, 2) })) },
                    new Card { Key = "f2", Title = "Relic", Tag = "Blessing", Color = 0xffc53b, Desc = "Choose a strong blessing. -20% max HP.", Run = cost(0.2f, () => QueueBlessing(2)) },
                    new Card { Key = "f3", Title = "Fossil", Tag = "Partner", Color = 0x49c8ff, Desc = "An ancient flyer fights beside you for the rest of the run. -25% max HP.", Run = cost(0.25f, player.AddDrone) },
                },
            });
        }

        void QueueBlessing(float strength)
        {
            run.QueueChoice(() => new Choice { Title = "Blessing", Sub = "Choose one for this run", Cards = Upgrades.RollBlessings(run.Player, strength) });
        }

        void OpenShop(Encounter o)
        {
            run.QueueChoice(() =>
            {
                List<Card> cards = Upgrades.RollItemCards(run.Player, 3, 0);
                foreach (Card card in cards)
                {
                    Card c = card;
                    int price = (int)Math.Round(run.ShopPrice(c.Tier) * o.Markup);
                    Action give = c.Run;
                    c.Tag += " - " + price + " gold";
                    c.Disabled = run.Money < price;
                    c.Run = () =>
                    {
                        run.Money -= price;
                        // Lifetime spending at the stall unlocks Porkcelin (user, 2026-12-11).
                        run.Profile.Add("boarderSpent", price);
                        o.Markup *= 1.2f;
                        run.Audio.Coin();
                        give();
                    };
                }
                return new Choice { Title = "Boarder's Stall", Sub = "You have " + run.Money + " gold", Cards = cards, CloseLabel = "Leave" };
            });
        }

        void OpenMachine()
        {
            List<FusionOption> options = Moves.FusionOptions(run.Player);
            if (options.Count == 0)
            {
                run.Hud.Toast("You need two moves at max level");
                run.Audio.Denied();
                return;
            }
            run.QueueChoice(() =>
            {
                var cards = new List<Card>();
                foreach (FusionOption option in options)
                {
                    FusionOption opt = option;
                    if (cards.Count >= 4) break;
                    // A fusion rolls a rarity like everything else: +15% damage per step above Common (user, 2026-12-11).
                    Rarity rarity = Upgrades.Roll(run.Player);
                    int step = Array.IndexOf(Data.Rarities, rarity);
                    float bonus = 1 + 0.15f * step;
                    cards.Add(new Card
                    {
                        Key = "fuse",
                        Title = opt.Def.Name,
                        Tag = (step > 0 ? rarity.Label + " " : "") + opt.Def.Tag,
                        Color = step > 0 ? rarity.Color : 0xffc53bu,
                        Desc = opt.A.Def.Name + " + " + opt.B.Def.Name + ". " + opt.Def.Desc + (step > 0 ? " +" + (15 * step) + "% damage." : ""),
                        Run = () =>
                        {
                            Moves.Fuse(run.Player, opt, bonus);
                            run.Hud.Banner(opt.Def.Name, opt.Def.Tag);
                            run.Audio.LevelUp();
                            run.AddTrauma(0.3f);
                        },
                    });
                }
                return new Choice { Title = "Fusion Pedestal", Sub = "Both moves are replaced by one, which frees a slot.", CloseLabel = "Not now", Cards = cards };
            });
        }

        public void Update(float dt)
        {
            Player p = run.Player;
            // Interacting can add a chest while this runs, so loop by index.
            for (int k = 0; k < Items.Count; k++)
            {
                Encounter o = Items[k];
                if (o.Used) continue;
                float d = M.Hypot(o.X - p.X, o.Z - p.Z);
                if (o.Type == EncKind.Pod && d < 2.2f)
                {
                    o.Used = true;
                    float dmg = p.Attack(40 * (1 + run.Zone), true);
                    run.Blast(o.X, o.Y + 0.5f, o.Z, PodRadius, dmg, "volt", 0xffd93b, 14, new Status(0, 0, 0.6f), 0, null, true);
                    run.AddTrauma(0.4f);
                    run.Hud.Toast("Pod detonated");
                }
                else if (o.Type == EncKind.Charge)
                {
                    if (d < ChargeRadius)
                    {
                        o.ChargeT += dt / ChargeTime;
                        if (M.Rand() < dt * 14) run.Vfx.Trail(o.X + M.Range(-1.5f, 1.5f), o.Y + M.Range(0, 3), o.Z + M.Range(-1.5f, 1.5f), 0xffd24a, 0.5f, 0.5f);
                        if (o.ChargeT >= 1)
                        {
                            o.Used = true;
                            run.Vfx.RingFx(o.X, o.Y, o.Z, ChargeRadius * 2, 0xffd24a, 0.6f);
                            run.Audio.LevelUp();
                            QueueBlessing(1);
                        }
                    }
                    else
                    {
                        o.ChargeT = M.Max(0, o.ChargeT - dt / 14);
                    }
                }
            }
        }

        public static float ChargeRingRadius { get { return ChargeRadius; } }
    }
}


