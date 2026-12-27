using System;
using System.Collections.Generic;

namespace Swarmfall
{
    // All tuning lives here, so new creatures, moves and floors need no engine changes.
    static class Flag
    {
        public const int Flying = 1, Shooter = 2, Charger = 4, Elite = 8, Boss = 16, Wild = 32, Downed = 64, Captive = 128, Treasure = 256, Giant = 512;
    }

    enum Kind { Bolt, Barrage, Boomerang, Nova, Cone, Beam, Lob, Smite, Vortex, Orbit, Aura, Fusion, Lance, Charge }

    struct Status
    {
        public float Burn, Slow, Stun;
        // Added with the type designs (2026-12-09). Drain: heals you for this share of the damage dealt.
        // Exploit: damage multiplier against an enemy already burning, slowed, stunned or wet. Crit: extra crit chance.
        public float Drain, Exploit, Crit;
        public Status(float burn, float slow, float stun) { Burn = burn; Slow = slow; Stun = stun; Drain = Exploit = Crit = 0; }
    }

    sealed class Element
    {
        public string Name;
        public uint Color;
        public string[] Strong = new string[0], Weak = new string[0], Immune = new string[0];
    }

    sealed class Art
    {
        public float BodyX, BodyY, Head;
        public string Ears;
        public bool Tail, Wings;
        public int Legs = 2;
        public uint Main, Accent;
        public uint Belly;
        public bool Angry;
    }

    // One form in an evolution line. Stage 0 is the partner itself.
    sealed class Stage
    {
        public string Id, Name;
        public string Blurb;
        public string[] MoveElements;
        public int Level;
        public float Scale = 1;
        public string Gain;
        // A second type gained at this stage. Keeps the first one.
        public string AddElem;
        // Replaces the first type at this stage, for branching forms.
        public string Elem;
        public StatChange[] Stats = new StatChange[0];
        public Art Art;
        // For a branching form: the stat ("focus", "might" or "armor") whose growth picks it, and the stages that follow it.
        public string Trigger;
        public Stage[] Next = new Stage[0];
        // A stage reached by eating a creature with this ID, caught as an ally or beaten as an elite this run. You're asked first;
        // an ally is used up for the run, but the creature stays on your roster.
        public string Consumes;
        // Evolving to this stage also costs this much gold from the run (user, 2026-12-11: the Porkcelin line).
        public int GoldCost;
    }

    sealed class Temperament
    {
        public readonly string Id, Name, Up, Down;
        public Temperament(string id, string name, string up, string down) { Id = id; Name = name; Up = up; Down = down; }
        public string Effect { get { return Up == null ? "no stat changes" : "+10% " + Data.StatName(Up) + ", -10% " + Data.StatName(Down); } }
    }

    sealed class AllyBonus
    {
        public StatChange Stat;
        public string Text;
    }

    sealed class Partner
    {
        public string Id, Name, Role, Blurb, Elem, Elem2, Move;
        public string[] MovePool;
        // Might and Armor cover physical moves and hits, Focus and Will cover special ones (see MoveDef.Special).
        public float Might = 60, Focus = 60, MaxHp = 100, Armor = 45, Will = 45, Regen, Magnet = 4.5f;
        public Art Art;
        public Stage[] Evolutions = new Stage[0];
        // Starters are offered in the first-launch window. You pick one, and every other creature
        // has a challenge and must then be caught in the wild.
        public bool Starter;
        // Alternative second stages. Eligible branches are offered at FormLevel; evolution can be deferred.
        public Stage[] Forms;
        public int FormLevel;
        public string ChallengeCounter, ChallengeText;
        public long ChallengeTarget;
        // A hidden creature isn't shown on the roster until RevealCounter is above zero (user, 2026-12-11).
        public bool Hidden;
        public string RevealCounter;
        // Joins the roster as soon as its challenge is done, with no wild catch.
        public bool JoinsOnChallenge;
        // Extra luck and gold gain from the start, and more each level (added to Stats.Luck and Stats.GoldGain).
        public float Luck, GoldGain, LuckPerLevel, GoldPerLevel;

        // The stage that adds a second type, or null if this line only ever has one.
        public Stage DualStage()
        {
            foreach (Stage s in Evolutions) if (s.AddElem != null) return s;
            return null;
        }

        // Stage 0 comes first, built from the partner's own name and art.
        // Every stage this creature can ever reach, including all its forms.
        public List<Stage> AllStages()
        {
            var all = new List<Stage>(Stages());
            if (Forms != null) foreach (Stage f in Forms) { all.Add(f); all.AddRange(f.Next); }
            return all;
        }

        // How the type reads on menus, including any later change.
        public string TypeLine()
        {
            string first = Data.Elements[Elem].Name.ToUpper();
            if (Forms != null && Forms[0].Consumes != null) return first + " · EATS TO EVOLVE AT LV " + FormLevel;
            if (Forms != null) return first + " · " + Forms.Length + (Forms[0].Trigger != null ? " BRANCHES AT LV " : " FORMS AT LV ") + FormLevel;
            Stage dual = DualStage();
            if (dual != null && Elem2 != null) return first + " / " + Data.Elements[Elem2].Name.ToUpper() + " · " + Data.Elements[dual.AddElem].Name.ToUpper() + " AT LV " + dual.Level;
            if (dual != null) return first + " · + " + Data.Elements[dual.AddElem].Name.ToUpper() + " AT LV " + dual.Level;
            return Elem2 != null ? first + " / " + Data.Elements[Elem2].Name.ToUpper() : first;
        }

        public Stage[] Stages()
        {
            var all = new Stage[Evolutions.Length + 1];
            all[0] = new Stage { Id = Id, Name = Name, Art = Art };
            Array.Copy(Evolutions, 0, all, 1, Evolutions.Length);
            return all;
        }
    }

    sealed class EnemyDef
    {
        public string Id, Name, Elem, Elem2, SpriteId;
        public float Hp, Speed, Dmg, Size, Xp, Cost = 1, Tier = 1;
        // Base stats, on the same scale as creatures'. Dmg is the power of its attacks.
        public float Might = 55, Focus = 55, Armor = 45, Will = 45;
        public int Flags;
        public Art Art;
    }

    sealed class MoveDef
    {
        public string Id, Name, Elem, Desc, Tag;
        // Any type can be either. Each move picks by theme and function: physical moves (Might) are things that
        // strike, cut or crush; special moves (Focus) are energy, elements, sound and curses.
        public bool Special;
        public Kind Kind;
        public float Cd, Dmg, Range, Radius, Speed, Knock, Arc, Width, Dur, Spin, Spread;
        public int Count = 1, Pierce;
        public bool SpreadAll, Glitch;
        public Status St;
        public MoveDef[] Parts;
        // Only this stage can be offered this signature move. Null means anyone can learn it.
        public string Signature;
        public int LearnLevel;
        public bool QuilvenLineOnly;
        // Level-up upgrades this move can roll, in place of the usual ones for its kind (see Upgrades.PoolOf).
        public string[] Pool;
        // Flat recoil: each cast costs you this share of your max HP, however hard it hits (user, 2026-12-08). Never below 1 HP.
        public float Recoil;
        // Each shot jumps to this many more enemies after a hit (MoveMods.Bounce adds more).
        public int Bounce;
        // Hits can knock gold loose (Spare Change).
        public bool Coins;
    }

    sealed class PassiveDef
    {
        public string Id, Name, Stat, Unit, Desc;
        public bool Mul;
        public float Value;
    }

    sealed class StatChange
    {
        public string Stat;
        public bool Mul;
        public float Value;
        public StatChange(string stat, bool mul, float value) { Stat = stat; Mul = mul; Value = value; }
    }

    sealed class ItemDef
    {
        public string Id, Name, Tier, Desc;
        public int Max;
        public StatChange[] Stats;
        // Rolled items take a rarity when offered, like vitamins: their stats are times the rarity's Mult, and {0}
        // in Desc shows the first stat's rolled amount (user, 2026-12-10).
        public bool Rolled;
    }

    // A permanent upgrade bought in the Lab with Shards. Stat is a Stats field, or a run tool handled in Player.ApplyUpgrades.
    sealed class UpgradeDef
    {
        public string Id, Name, Desc, Stat;
        public int Max, BaseCost;
        public float Growth = 1.5f, Per;
        public bool Mul;
    }

    enum GameMode { Classic, Survival, ArenaRush }

    sealed class Difficulty
    {
        public string Name, Desc, WinCounter;
        public float Hp, Dmg, Credits, Shards;
    }

    // Offered after beating a Survival milestone: power now, in exchange for a harder horde.
    sealed class Pact
    {
        public string Name, Desc;
        public StatChange Gain;
        public float Heat;
    }

    sealed class Rarity
    {
        public string Id, Label;
        public float Mult, Weight;
        public uint Color;
    }

    sealed class Trade
    {
        public StatChange Up, Down;
        public string UpText, DownText;
    }

    sealed class Biome
    {
        public string Name;
        // The song that loops in this area (see Music.cs).
        public string Music;
        public uint Sky, Fog, FloorA, FloorB, Rim, Pillar, Plinth, Prop, Glow, HemiTop, HemiBot, Sun, Sprite;
    }

    sealed class SignatureFusion
    {
        public string A, B;
        public MoveDef Def;
    }

    static class Data
    {
        public const int ZoneCount = 3;
        const int SlimeFormLevel = 25;
        public const float ZoneTime = 240;

        public static readonly Dictionary<string, Element> Elements = new Dictionary<string, Element>
        {
            // Every type resists itself except Basic (user, 2026-12-01).
            // Venom is shown as Toxic (user, 2026-12-09); the internal ID stays "venom" so saves and moves keep working.
            { "fire", new Element { Name = "Flame", Color = 0xff7a3c, Strong = new[] { "leaf", "iron", "venom" }, Weak = new[] { "fire", "water", "stone" } } },
            { "water", new Element { Name = "Tide", Color = 0x46b8ff, Strong = new[] { "fire", "stone", "spirit" }, Weak = new[] { "water", "leaf", "sky", "venom" } } },
            { "leaf", new Element { Name = "Bloom", Color = 0x6fdc5a, Strong = new[] { "water", "stone", "volt" }, Weak = new[] { "fire", "leaf", "iron", "sky", "venom" } } },
            { "volt", new Element { Name = "Volt", Color = 0xffd93b, Strong = new[] { "water", "iron", "sky" }, Weak = new[] { "volt", "spirit" }, Immune = new[] { "stone" } } },
            { "stone", new Element { Name = "Stone", Color = 0xc9a06a, Strong = new[] { "fire", "volt", "venom", "sky" }, Weak = new[] { "leaf", "stone", "water" }, Immune = new[] { "spirit" } } },
            { "iron", new Element { Name = "Iron", Color = 0x9fb4c8, Strong = new[] { "leaf", "stone", "spirit" }, Weak = new[] { "fire", "volt", "iron" } } },
            { "venom", new Element { Name = "Toxic", Color = 0xb04fd0, Strong = new[] { "water", "leaf", "basic" }, Weak = new[] { "stone", "venom", "sky" }, Immune = new[] { "iron", "spirit" } } },
            { "spirit", new Element { Name = "Spirit", Color = 0xb98cff, Strong = new[] { "volt", "basic" }, Weak = new[] { "iron", "spirit", "water" } } },
            { "basic", new Element { Name = "Basic", Color = 0xcfc9b8, Weak = new[] { "stone", "iron" }, Immune = new[] { "spirit" } } },
            // Sky (user, 2026-12-01): wind and wings beat plants and venomous critters, but
            // lightning and thrown rock bring fliers down, and storms, rock and steel shrug off wind.
            { "sky", new Element { Name = "Sky", Color = 0xa8dcff, Strong = new[] { "leaf", "venom", "water" }, Weak = new[] { "volt", "stone", "iron", "sky" } } },
        };

        public static uint ElemColor(string elem)
        {
            Element e;
            return elem != null && Elements.TryGetValue(elem, out e) ? e.Color : 0xffffff;
        }

        // A creature with two types uses whichever works better against this target.
        public static string BestElem(string first, string second, string defender, string defender2 = null)
        {
            if (second == null) return first;
            return Effectiveness(second, defender, defender2) > Effectiveness(first, defender, defender2) ? second : first;
        }

        public static float Effectiveness(string attacker, string defender)
        {
            Element a;
            if (attacker == null || defender == null || !Elements.TryGetValue(attacker, out a)) return 1;
            if (Array.IndexOf(a.Immune, defender) >= 0) return 0;
            if (Array.IndexOf(a.Strong, defender) >= 0) return 2;
            if (Array.IndexOf(a.Weak, defender) >= 0) return 0.5f;
            return 1;
        }

        // A dual-type defender multiplies both matchups, giving 4x, 1/4 or 0.
        public static float Effectiveness(string attacker, string defender, string defender2)
        {
            return Effectiveness(attacker, defender) * Effectiveness(attacker, defender2);
        }

        // Level-based damage (user, 2026-11-09):
        //   Damage = ((2 x Level / 5 + 2) x Power x Attack / Defense / 50 + 2) x Modifiers
        // Attack is Might or Focus and Defense is Armor or Will, picked by the move's category. A move's Power is its Dmg
        // number times PowerScale. Modifiers are type matchups, crits, reactions, move level and upgrades.
        public const float PowerScale = 20;
        public static float LevelFactor(float level) { return 2 * level / 5 + 2; }
        // The attacker's half, worked out before the target is known.
        public static float Attack(float level, float power, float attack) { return LevelFactor(level) * power * PowerScale * attack; }
        // The defender's half: what that attack does against this Armor or Will.
        public static float Defend(float attack, float defense) { return attack / Math.Max(1, defense) / 50 + 2; }
        // Enemies don't level up like you; their level follows the director's damage scaling instead.
        public static float EnemyLevel(float dmgMult) { return Math.Max(1, (LevelFactor(1) * dmgMult - 2) * 2.5f); }

        // Bosses are never fully immune and never fully ignored, so no partner can be stuck against one.
        public const float BossImmunityFloor = 0.25f;
        // A boss's hits are already huge, so a 4x weakness counts as 2x against it.
        public const float BossAttackCap = 2;
        // The first-launch window offers these, in this order (user, 2026-11-05).
        static readonly Partner[] Starters =
        {
            new Partner { Id = "coanitzo", Name = "Coanitzo", ChallengeCounter = "kills", ChallengeTarget = 300,
                ChallengeText = "Get 300 knockouts in total.", Role = "Cloud leaper",
                Blurb = "Its fluffy coat traps air, letting it float briefly after a jump.",
                Elem = "sky", Move = "wind-blade", MaxHp = 95, Might = 48, Focus = 76, Armor = 42, Will = 50,
                Art = new Art { BodyX = 5, BodyY = 4, Head = 5, Ears = "point", Legs = 4, Tail = true,
                    Main = 0xf6eee2, Accent = 0xc5bfce, Belly = 0xfff8ed },
                Evolutions = new[]
                {
                    new Stage { Id = "rafagato", Name = "Rafagato", Level = 16, Scale = 1.2f,
                        Blurb = "Charcoal bands darken its rising cloud fur as it grows into a stronger leaper.",
                        Gain = "+25 max HP, +5 armor, +5 will, +6 focus and +5% attack speed",
                        Stats = new[] { S("maxHp", 25), S("armor", 5), S("will", 5), S("focus", 6), X("haste", 0.05f) },
                        Art = new Art { BodyX = 6, BodyY = 5, Head = 5, Ears = "point", Legs = 4, Tail = true,
                            Main = 0xf2e9dc, Accent = 0x56525d, Belly = 0xfff6e9 } },
                    new Stage { Id = "borrasccoa", Name = "Borrasccoa", Level = 36, Scale = 1.5f, AddElem = "volt",
                        Blurb = "Lightning lights the tips of its black storm coat as it bounds through open air.",
                        Gain = "Gains Volt type, +50 max HP, +10 armor, +10 will, +6 focus and +9 might",
                        Stats = new[] { S("maxHp", 50), S("armor", 10), S("will", 10), S("focus", 6), S("might", 9) },
                        Art = new Art { BodyX = 8, BodyY = 6, Head = 6, Ears = "point", Legs = 4, Tail = true,
                            Main = 0x28272b, Accent = 0xf2d994, Belly = 0x3b383b, Angry = true } },
                } },
            new Partner { Id = "fugiri", Name = "Fugiri", ChallengeCounter = "guardians", ChallengeTarget = 2, ChallengeText = "Beat 2 guardians.", Role = "Drifter", Blurb = "Timid little puffer fish that hardens into a spiked metal sphere.", Elem = "water", Move = "droplet", MaxHp = 100, Might = 44, Focus = 58, Armor = 64, Will = 50,
                Art = new Art { BodyX = 8, BodyY = 7, Head = 6, Legs = 0, Tail = true, Main = 0x2c2c6e, Accent = 0xf0c040, Belly = 0xf0e8c8 },
                Evolutions = new[]
                {
                    new Stage { Id = "yugiri", Name = "Yugiri", Level = 16, Scale = 1.25f, Gain = "+30 max HP, +15 armor, +10 will and +3 focus", Stats = new[] { S("maxHp", 30), S("armor", 15), S("will", 10), S("focus", 3) },
                        Art = new Art { BodyX = 10, BodyY = 8, Head = 7, Ears = "horn", Legs = 0, Tail = true, Main = 0x3a3a44, Accent = 0xe8d9b0, Belly = 0xf0c040 } },
                    new Stage { Id = "yuninjo", Name = "Yuninjo", Level = 36, Scale = 1.6f, AddElem = "iron", Gain = "Gains Iron type, +60 max HP, +30 armor, +20 will, +6 focus and +6 might, but -10% speed", Stats = new[] { S("maxHp", 60), S("armor", 30), S("will", 20), S("focus", 6), S("might", 6), X("speed", -0.1f) },
                        Art = new Art { BodyX = 12, BodyY = 10, Head = 7, Ears = "horn", Legs = 0, Main = 0x2a1a3a, Accent = 0x5a3a70, Belly = 0x2a1a3a, Angry = true } },
                } },
            new Partner { Id = "kitseki", Name = "Kitseki", ChallengeCounter = "evolutions", ChallengeTarget = 3, ChallengeText = "Evolve 3 times.", Role = "Sealed spirit", Blurb = "A three-tailed stone fox that imprisons a spectral flame. As its stone prison cracks, the sealed spirit emerges.", Elem = "stone", Move = "pebble-shot", MaxHp = 110, Might = 56, Focus = 66, Armor = 52, Will = 50,
                Art = new Art { BodyX = 6, BodyY = 5, Head = 5, Ears = "point", Legs = 4, Tail = true, Main = 0x29263e, Accent = 0x686072, Belly = 0xb8b5b0 },
                Evolutions = new[] {
                    new Stage { Id = "nogiseki", Name = "Nogiseki", Level = 16, Scale = 1.25f, Gain = "+30 max HP, +10 armor, +10 will and +6 focus", Blurb = "Indigo fire escapes narrow cracks in its stone prison. Two stone tails stand between three spectral flame tails.", Stats = new[] { S("maxHp", 30), S("armor", 10), S("will", 10), S("focus", 6) },
                        Art = new Art { BodyX = 8, BodyY = 6, Head = 6, Ears = "point", Legs = 4, Tail = true, Main = 0x29263e, Accent = 0x6555e0, Belly = 0xb8b5b0 } },
                    new Stage { Id = "kyubishi", Name = "Kyubishi", Level = 36, Scale = 1.5f, AddElem = "spirit", Gain = "Gains Spirit type, +50 max HP, +15 armor, +20 will and +12 focus", Blurb = "Nine spectral tails fan from its rump. Escaping foxfire forms a winter cloak and gathers into a bright orb at its chest.", Stats = new[] { S("maxHp", 50), S("armor", 15), S("will", 20), S("focus", 12) },
                        Art = new Art { BodyX = 10, BodyY = 7, Head = 7, Ears = "point", Legs = 4, Tail = true, Main = 0x29263e, Accent = 0x6555e0, Belly = 0xb8b5b0 } },
                } },
        };

            // Names, types and sprites approved by the user; drawn sheets from Codex. Stats, move, challenge and
            // signature fusion were proposed by Claude and approved by the user on 2026-11-05.
        static readonly Partner Chichar =
            new Partner { Id = "chichar", Name = "Chichar", ChallengeCounter = "kills", ChallengeTarget = 300, ChallengeText = "Get 300 knockouts in total.", Role = "Trickster", Blurb = "A tiny fan-eared marmoset that grows into a lean, fanged loris.", Elem = "volt", Move = "skyfall", MaxHp = 95, Might = 48, Focus = 76, Armor = 42, Will = 50,
                Art = new Art { BodyX = 4, BodyY = 4, Head = 5, Ears = "round", Tail = true, Main = 0xe2c27a, Accent = 0x7a4ab0, Belly = 0xf0dcae },
                Evolutions = new[]
                {
                    new Stage { Id = "bijiban", Name = "Bijiban", Level = 16, Scale = 1.2f, Gain = "+25 max HP, +5 armor, +5 will, +6 focus and +5% attack speed", Stats = new[] { S("maxHp", 25), S("armor", 5), S("will", 5), S("focus", 6), X("haste", 0.05f) },
                        Art = new Art { BodyX = 5, BodyY = 6, Head = 5, Ears = "round", Tail = true, Main = 0xd8b46a, Accent = 0x7a4ab0, Belly = 0xecd4a0 } },
                    new Stage { Id = "chamzahar", Name = "Chamzahar", Level = 36, Scale = 1.5f, AddElem = "venom", Gain = "Gains Toxic type, +50 max HP, +10 armor, +10 will, +6 focus and +9 might", Stats = new[] { S("maxHp", 50), S("armor", 10), S("will", 10), S("focus", 6), S("might", 9) },
                        Art = new Art { BodyX = 6, BodyY = 8, Head = 6, Ears = "round", Tail = true, Main = 0xc8a060, Accent = 0x6a3aa0, Belly = 0xe0c890, Angry = true } },
                } };

        static readonly Partner Toyat =
            new Partner { Id = "golem-stage-i", Name = "Toyat", ChallengeCounter = "evolutions", ChallengeTarget = 3, ChallengeText = "Evolve 3 times.", Role = "Guardian", Blurb = "A little stone sprite bound by vines that grows into a living temple.", Elem = "stone", Move = "pebble-shot", MaxHp = 115, Might = 58, Focus = 44, Armor = 64, Will = 50, Regen = 0.6f,
                Art = new Art { BodyX = 6, BodyY = 6, Head = 6, Ears = "leaf", Main = 0xb0a68c, Accent = 0x6fdc5a, Belly = 0x8a8068 },
                Evolutions = new[]
                {
                    new Stage { Id = "golem-stage-ii", Name = "Eytetl", Level = 16, Scale = 1.25f, Gain = "+30 max HP, +10 armor, +5 will and +0.4 HP regen", Stats = new[] { S("maxHp", 30), S("armor", 10), S("will", 5), S("regen", 0.4f) },
                        Art = new Art { BodyX = 9, BodyY = 8, Head = 6, Main = 0xb0a68c, Accent = 0x5aa83c, Belly = 0x8a8068 } },
                    new Stage { Id = "golem-stage-iii", Name = "Xutetl", Level = 36, Scale = 1.6f, AddElem = "leaf", Gain = "Gains Bloom type, +60 max HP, +20 armor, +15 will and +6 might, but -10% speed", Stats = new[] { S("maxHp", 60), S("armor", 20), S("will", 15), S("regen", 0.6f), S("might", 6), X("speed", -0.1f) },
                        Art = new Art { BodyX = 12, BodyY = 9, Head = 8, Ears = "round", Tail = true, Main = 0x4a7a34, Accent = 0xb0a68c, Belly = 0x3a5a2a } },
                } };

        // A starter until 2026-11-05, when Chichar took its place. Now earned like other creatures, but saves that
        // picked it as their starter keep it (see FormerStarters). Drawn sprites from Codex under these older IDs;
        // keep the IDs, because saves use them.
        static readonly Partner Furrowkit =
            new Partner { Id = "burrowkit", Name = "Furrowkit", ChallengeCounter = "runs", ChallengeTarget = 5, ChallengeText = "Play 5 runs.", Role = "Digger", Blurb = "Quick little digger that grows into a huge rock-clawed tunneller.", Elem = "fire", Move = "ember-shot", MaxHp = 105, Might = 64, Focus = 58, Armor = 50, Will = 44,
                Art = new Art { BodyX = 5, BodyY = 4, Head = 5, Ears = "point", Tail = true, Main = 0xe08a3c, Accent = 0xb09e86, Belly = 0xecd9b2 },
                Evolutions = new[]
                {
                    new Stage { Id = "burrower", Name = "Burrowbat", Level = 16, Scale = 1.2f, Gain = "+25 max HP, +10 armor, +10 will and +6 focus", Stats = new[] { S("maxHp", 25), S("armor", 10), S("will", 10), S("focus", 6) },
                        Art = new Art { BodyX = 7, BodyY = 5, Head = 6, Ears = "point", Tail = true, Main = 0xc8562b, Accent = 0xb09e86, Belly = 0xebd7b0 } },
                    new Stage { Id = "stonehog", Name = "Borrog", Level = 36, Scale = 1.5f, AddElem = "stone", Gain = "Gains Stone type, +60 max HP, +20 armor, +10 will, +6 focus and +9 might, but -10% move speed", Stats = new[] { S("maxHp", 60), S("armor", 20), S("will", 10), S("focus", 6), S("might", 9), X("speed", -0.1f) },
                        Art = new Art { BodyX = 10, BodyY = 8, Head = 7, Ears = "horn", Main = 0x3a2c2b, Accent = 0xb09e86, Belly = 0xc8532a } },
                } };

        // Names, types and drawn sheets approved by the user (sheets from Codex). Two stages only, and Volt replaces
        // Iron at Dealeach instead of becoming a third type. Stats, move, challenge, evolve level and signature fusion
        // were proposed by Claude on 2026-11-05 and are not yet approved.
        static readonly Partner Sleach =
            new Partner { Id = "sleach", Name = "Sleach", Elem2 = "iron", ChallengeCounter = "guardians", ChallengeTarget = 4, ChallengeText = "Beat 4 guardians.", Role = "Lancer", Blurb = "A hunched seaweed kelpie with a steel harpoon horn that becomes a gold-masked sea serpent.", Elem = "basic", Move = "harpoon-lance", MaxHp = 105, Might = 70, Focus = 44, Armor = 58, Will = 44,
                Art = new Art { BodyX = 6, BodyY = 5, Head = 5, Ears = "horn", Tail = true, Main = 0x7aa89a, Accent = 0x9fb4c8, Belly = 0xb8d0c4 },
                Evolutions = new[]
                {
                    new Stage { Id = "dealeach", Name = "Dealeach", Level = 28, Scale = 1.4f, AddElem = "volt", Gain = "Volt type replaces Iron, Lightning Charge can be learned, +45 max HP, +5 armor, +10 will, +9 might, +6 focus and +10% move speed", Stats = new[] { S("maxHp", 45), S("armor", 5), S("will", 10), S("might", 9), S("focus", 6), X("speed", 0.1f) },
                        Art = new Art { BodyX = 8, BodyY = 6, Head = 6, Ears = "horn", Tail = true, Main = 0x9ee8d0, Accent = 0xe0b040, Belly = 0xc8f4e0, Angry = true } },
                } };

        // Names, types and drawn sheets approved by the user (sheets from Codex). At level 16 Guwug branches by
        // whichever of Focus, Might or Armor is highest (user, 2026-11-09; 2026-12-11: its actual stats, from an even
        // base, so only how it's trained decides), then each branch carries on
        // along its own line. Stats, move, levels and challenge are proposals by Claude, not yet approved.
        static readonly Partner Guwug =
            new Partner { Id = "guwug", Name = "Guwug", ChallengeCounter = "caught", ChallengeTarget = 6, ChallengeText = "Catch 6 wild creatures.", Role = "Vessel", Blurb = "A sealed, rope-bound clay jar that grows into whatever it trains to be.", Elem = "basic", Move = "quick-jab", MaxHp = 100, Might = 54, Focus = 54, Armor = 54, Will = 54,
                Art = new Art { BodyX = 6, BodyY = 6, Head = 5, Main = 0xb0683c, Accent = 0xe0c070, Belly = 0xc8885a },
                FormLevel = 16,
                Forms = new[]
                {
                    new Stage { Id = "wuguun", Name = "Wuguun", Level = 16, Scale = 1.25f, AddElem = "venom", Trigger = "focus", Gain = "Focus is highest: becomes a silk cocoon. Gains Toxic type, +30 max HP, +5 armor, +10 will and +6 focus",
                        Stats = new[] { S("maxHp", 30), S("armor", 5), S("will", 10), S("focus", 6) },
                        Art = new Art { BodyX = 7, BodyY = 8, Head = 5, Legs = 0, Main = 0xf0e6c8, Accent = 0xd0a040, Belly = 0xc89060 },
                        Next = new[]
                        {
                            new Stage { Id = "jingu", Name = "Jingu", Level = 36, Scale = 1.5f, Elem = "spirit", Gain = "Spirit type replaces Basic, +50 max HP, +5 armor, +15 will and +9 focus",
                                Stats = new[] { S("maxHp", 50), S("armor", 5), S("will", 15), S("focus", 9) },
                                Art = new Art { BodyX = 6, BodyY = 6, Head = 6, Wings = true, Legs = 0, Main = 0xd8a850, Accent = 0x5a4030, Belly = 0xe8c890 } },
                        } },
                    new Stage { Id = "gushe", Name = "Gushe", Level = 16, Scale = 1.25f, AddElem = "venom", Trigger = "might", Gain = "Might is highest: becomes an upturned clay snake. Gains Toxic type, +30 max HP, +10 armor, +5 will and +6 might",
                        Stats = new[] { S("maxHp", 30), S("armor", 10), S("will", 5), S("might", 6) },
                        Art = new Art { BodyX = 8, BodyY = 7, Head = 6, Legs = 0, Tail = true, Main = 0x9a5a34, Accent = 0xb04fd0, Belly = 0xd09a6a, Angry = true },
                        Next = new[]
                        {
                            new Stage { Id = "jiangu", Name = "Jiangu", Level = 36, Scale = 1.5f, Elem = "iron", Gain = "Iron type replaces Basic, +55 max HP, +15 armor, +10 will and +9 might",
                                Stats = new[] { S("maxHp", 55), S("armor", 15), S("will", 10), S("might", 9) },
                                Art = new Art { BodyX = 9, BodyY = 8, Head = 6, Legs = 0, Tail = true, Main = 0x9fb4c8, Accent = 0xb04fd0, Belly = 0xc8a060, Angry = true } },
                        } },
                    new Stage { Id = "xigu", Name = "Xigu", Level = 16, Scale = 1.2f, AddElem = "venom", Trigger = "armor", Gain = "Armor is highest: becomes a tipped clay lizard. Gains Toxic type, +35 max HP, +15 armor and +5 will",
                        Stats = new[] { S("maxHp", 35), S("armor", 15), S("will", 5) },
                        Art = new Art { BodyX = 8, BodyY = 5, Head = 5, Legs = 4, Tail = true, Main = 0xb0683c, Accent = 0x8a50b0, Belly = 0x8a6040 },
                        Next = new[]
                        {
                            new Stage { Id = "jugu", Name = "Jugu", Level = 36, Scale = 1.5f, Elem = "stone", Gain = "Stone type replaces Basic, +60 max HP, +25 armor, +10 will and +6 might, but -10% move speed",
                                Stats = new[] { S("maxHp", 60), S("armor", 25), S("will", 10), S("might", 6), X("speed", -0.1f) },
                                Art = new Art { BodyX = 10, BodyY = 7, Head = 6, Legs = 4, Tail = true, Main = 0xa0603a, Accent = 0x8a50b0, Belly = 0x7a5a3a } },
                        } },
                } };

        // Ghost-flower line (user-designed, sheets from Codex). Names and levels weren't assigned yet, so the names are
        // placeholders and the asset IDs are Codex's temporary ones. Stats, move, levels and challenge are Claude's proposals.
        static readonly Partner GhostFlower =
            new Partner { Id = "ghost-flower-stage-1", Name = "Ghost Sprout", ChallengeCounter = "bestLevel", ChallengeTarget = 20, ChallengeText = "Reach level 20 in a run.", Role = "Haunter", Blurb = "A pale little plant spirit with only eyes for a face, that grows into a ghostly flower queen.", Elem = "leaf", Elem2 = "spirit", Move = "spore-cloud", MaxHp = 95, Might = 40, Focus = 72, Armor = 44, Will = 60,
                Art = new Art { BodyX = 5, BodyY = 5, Head = 5, Legs = 0, Main = 0xf0f0ea, Accent = 0x9a70d0, Belly = 0xe0e0d8 },
                Evolutions = new[]
                {
                    new Stage { Id = "ghost-flower-stage-2", Name = "Ghost Bell", Level = 16, Scale = 1.25f, Gain = "+30 max HP, +5 armor, +10 will and +6 focus",
                        Stats = new[] { S("maxHp", 30), S("armor", 5), S("will", 10), S("focus", 6) },
                        Art = new Art { BodyX = 6, BodyY = 7, Head = 5, Legs = 0, Main = 0xf0f0ea, Accent = 0x202020, Belly = 0xe8d040 } },
                    new Stage { Id = "ghost-flower-stage-3", Name = "Ghost Queen", Level = 36, Scale = 1.6f, Gain = "+55 max HP, +5 armor, +15 will and +12 focus",
                        Stats = new[] { S("maxHp", 55), S("armor", 5), S("will", 15), S("focus", 12) },
                        Art = new Art { BodyX = 7, BodyY = 9, Head = 6, Legs = 0, Main = 0xf4f4ee, Accent = 0x6fdc5a, Belly = 0xe8d040 } },
                } };

        // Shuma'ko: name, type and final art approved by the user on 2026-11-11 (sheet from Codex). One stage. Stats, move and
        // challenge are Claude's proposals.
        static readonly Partner Shumako =
            new Partner { Id = "shumako", Name = "Shuma'ko", ChallengeCounter = "bestLevel", ChallengeTarget = 30, ChallengeText = "Reach level 30 in a run.", Role = "Phantom", Blurb = "A painted straw spirit that hums on joined red wings inside a thin shroud of cloud.", Elem = "spirit", Move = "wail", MaxHp = 90, Might = 42, Focus = 64, Armor = 44, Will = 66,
                Art = new Art { BodyX = 5, BodyY = 6, Head = 5, Legs = 0, Wings = true, Main = 0xe8e0c8, Accent = 0xc03030, Belly = 0x202020 } };

        // Only the Bachi creatures eat (user's design, sheets from Codex): Ramhorn makes Rambachious, Shuma'ko makes Shumobachi,
        // and each then eats the other to become Rambachi'ko. Food is an ally caught this run or an elite beaten this run, and
        // while you play this line some elites appear as Ramhorn or Shuma'ko. You're asked first; the roster keeps the eaten
        // creature (user, 2026-11-26). Levels, stats, move and challenge are Claude's proposals.
        static Stage Rambachiko(string consumes)
        {
            return new Stage { Id = "rambachiko", Name = "Rambachi'ko", Level = 36, Scale = 1.6f, Elem = "fire", AddElem = "spirit", Consumes = consumes,
                Gain = "Eats a " + (consumes == "ramhorn" ? "Ramhorn" : "Shuma'ko") + ". Becomes Flame/Spirit, +70 max HP, +15 armor, +15 will, +12 might and +12 focus",
                Stats = new[] { S("maxHp", 70), S("armor", 15), S("will", 15), S("might", 12), S("focus", 12) },
                Art = new Art { BodyX = 8, BodyY = 8, Head = 6, Legs = 0, Wings = true, Tail = true, Main = 0xd07a3c, Accent = 0x202020, Belly = 0xf0e0c0, Angry = true } };
        }

        static readonly Partner Bachibebi =
            new Partner { Id = "bachibebi", Name = "Bachibebi", ChallengeCounter = "caught", ChallengeTarget = 10, ChallengeText = "Catch 10 wild creatures.", Role = "Devourer", Blurb = "A short, bulging, sly-fanged snake that grows by devouring its allies.", Elem = "basic", Move = "quick-jab", MaxHp = 100, Might = 66, Focus = 46, Armor = 56, Will = 48,
                Art = new Art { BodyX = 6, BodyY = 3, Head = 4, Legs = 0, Tail = true, Main = 0xb08850, Accent = 0x6a4a2a, Belly = 0xd8c090 },
                FormLevel = 16,
                Forms = new[]
                {
                    new Stage { Id = "rambachious", Name = "Rambachious", Level = 16, Scale = 1.35f, AddElem = "fire", Consumes = "ramhorn",
                        Gain = "Eats a Ramhorn. Gains Flame type, +35 max HP, +10 armor, +5 will, +9 might and +3 focus",
                        Stats = new[] { S("maxHp", 35), S("armor", 10), S("will", 5), S("might", 9), S("focus", 3) },
                        Art = new Art { BodyX = 8, BodyY = 7, Head = 6, Ears = "horn", Main = 0xc8783a, Accent = 0x6a4a2a, Belly = 0xf0dcb0, Angry = true },
                        Next = new[] { Rambachiko("shumako") } },
                    new Stage { Id = "shumobachi", Name = "Shumobachi", Level = 16, Scale = 1.3f, AddElem = "spirit", Consumes = "shumako",
                        Gain = "Eats a Shuma'ko. Gains Spirit type, +30 max HP, +5 armor, +10 will, +9 focus and +3 might",
                        Stats = new[] { S("maxHp", 30), S("armor", 5), S("will", 10), S("focus", 9), S("might", 3) },
                        Art = new Art { BodyX = 6, BodyY = 6, Head = 5, Legs = 0, Wings = true, Main = 0xd8c890, Accent = 0xc03030, Belly = 0x202020 },
                        Next = new[] { Rambachiko("ramhorn") } },
                } };

        // Creatures that used to be offered in the first-launch window. A save that chose one keeps it as its starter.
        // Porkcelin line (sheets from Codex; user, 2026-12-11). Hidden until one is broken: it turns up very rarely
        // in a run (Treasure.cs), and luck raises the chance. Joins once you have spent a fortune at Boarder's stall,
        // and evolving costs gold from the run. Luck and gold gain grow with every level. Numbers are proposals.
        public const long PorkcelinSpend = 300000;
        static readonly Partner Porkcelin =
            new Partner { Id = "porkcelin", Name = "Porkcelin", Hidden = true, RevealCounter = "porkcelinBroken", JoinsOnChallenge = true,
                ChallengeCounter = "boarderSpent", ChallengeTarget = PorkcelinSpend, ChallengeText = "Spend 300,000 gold at Boarder's stall, in total across runs.",
                Role = "Piggy bank", Blurb = "A rigid porcelain piggy bank that hops on stubby legs with a gold coin stuck in its slot. Luck and gold follow it around.",
                Elem = "stone", Move = "spare-change", MaxHp = 95, Might = 58, Focus = 44, Armor = 66, Will = 48,
                Luck = 0.15f, GoldGain = 0.15f, LuckPerLevel = 0.006f, GoldPerLevel = 0.006f,
                Art = new Art { BodyX = 6, BodyY = 5, Head = 5, Ears = "round", Legs = 4, Main = 0xf2e6dc, Accent = 0xc8563c, Belly = 0xf2e6dc },
                Evolutions = new[] {
                    new Stage { Id = "pygpot", Name = "Pygpot", Level = 15, GoldCost = 4000, Scale = 1.25f, Blurb = "A terracotta pot pig whose hinged lid pops open as it bounces, showing the coins inside.",
                        Gain = "Costs 4,000 gold. +30 max HP, +10 armor, +5 will, +6 might, +0.1 luck and +10% gold", Stats = new[] { S("maxHp", 30), S("armor", 10), S("will", 5), S("might", 6), S("luck", 0.1f), S("goldGain", 0.1f) },
                        Art = new Art { BodyX = 8, BodyY = 6, Head = 6, Ears = "round", Legs = 4, Main = 0xd8784a, Accent = 0xf0c040, Belly = 0xd8784a } },
                    new Stage { Id = "boarder", Name = "Boarder", Level = 30, GoldCost = 20000, Scale = 1.55f, AddElem = "iron", Blurb = "A low, plated treasure boar that stomps on short, jointed legs.",
                        Gain = "Costs 20,000 gold. Gains Iron type, +55 max HP, +20 armor, +10 will, +9 might, +0.2 luck and +20% gold", Stats = new[] { S("maxHp", 55), S("armor", 20), S("will", 10), S("might", 9), S("luck", 0.2f), S("goldGain", 0.2f) },
                        Art = new Art { BodyX = 10, BodyY = 6, Head = 6, Ears = "round", Legs = 4, Tail = true, Main = 0x8a6a3a, Accent = 0xf0c040, Belly = 0xb08850, Angry = true } },
                } };

        public static readonly string[] FormerStarters = { "burrowkit", "golem-stage-i", "chichar" };

        // What a captured ally gives you, by its element.
        public static AllyBonus AllyBonusFor(string elem)
        {
            switch (elem)
            {
                case "fire": return new AllyBonus { Stat = X("focus", 0.008f), Text = "+0.8% focus" };
                case "water": return new AllyBonus { Stat = S("maxHp", 25), Text = "+25 max HP" };
                case "leaf": return new AllyBonus { Stat = S("regen", 0.8f), Text = "+0.8 HP regen" };
                case "volt": return new AllyBonus { Stat = X("haste", 0.08f), Text = "+8% attack speed" };
                case "stone": return new AllyBonus { Stat = X("armor", 0.018f), Text = "+1.8% armor" };
                case "iron": return new AllyBonus { Stat = S("critDmg", 0.2f), Text = "+20% crit damage" };
                case "venom": return new AllyBonus { Stat = X("area", 0.08f), Text = "+8% attack area" };
                case "basic": return new AllyBonus { Stat = X("speed", 0.06f), Text = "+6% move speed" };
                case "sky": return new AllyBonus { Stat = X("jumpHeight", 0.15f), Text = "+15% jump height" };
                case "spirit": return new AllyBonus { Stat = X("will", 0.018f), Text = "+1.8% will" };
                default: return new AllyBonus { Stat = S("crit", 0.05f), Text = "+5% crit chance" };
            }
        }

        public static readonly EnemyDef[] Enemies =
        {
            new EnemyDef { Id = "skitter", Name = "Skitter", Elem = "basic", Hp = 13, Speed = 3.6f, Dmg = 7, Size = 1.3f, Xp = 2, Might = 55, Focus = 45, Armor = 45, Will = 40, Cost = 1, Tier = 1, Art = new Art { BodyX = 5, BodyY = 4, Head = 5, Ears = "horn", Main = 0xa58a6a, Accent = 0xe9d6a0, Angry = true } },
            new EnemyDef { Id = "sporeling", Name = "Sporel", Elem = "leaf", Hp = 18, Speed = 3.1f, Dmg = 8, Size = 1.5f, Xp = 3, Might = 45, Focus = 55, Armor = 45, Will = 50, Cost = 1.5f, Tier = 2, Art = new Art { BodyX = 5, BodyY = 5, Head = 5, Ears = "leaf", Main = 0x5fa642, Accent = 0xd77ad0, Angry = true } },
            new EnemyDef { Id = "wisp", Name = "Wisp", Elem = "spirit", Hp = 16, Speed = 4.2f, Dmg = 8, Size = 1.4f, Xp = 3, Might = 40, Focus = 60, Armor = 35, Will = 55, Cost = 1.5f, Tier = 2, Flags = Flag.Flying, Art = new Art { BodyX = 5, BodyY = 5, Head = 5, Ears = "point", Legs = 0, Main = 0x6a4bb5, Accent = 0xc58cff, Angry = true } },
            new EnemyDef { Id = "batling", Name = "Batling", Elem = "sky", Hp = 12, Speed = 5.4f, Dmg = 6, Size = 1.5f, Xp = 3, Might = 50, Focus = 50, Armor = 40, Will = 45, Cost = 1.5f, Tier = 2, Flags = Flag.Flying, Art = new Art { BodyX = 4, BodyY = 4, Head = 4, Ears = "point", Wings = true, Legs = 0, Main = 0x4e5fc4, Accent = 0xb36bd8, Angry = true } },
            new EnemyDef { Id = "spitter", Name = "Spitter", Elem = "water", Hp = 22, Speed = 2.7f, Dmg = 11, Size = 1.7f, Xp = 5, Might = 45, Focus = 60, Armor = 40, Will = 50, Cost = 3, Tier = 2, Flags = Flag.Shooter, Art = new Art { BodyX = 6, BodyY = 5, Head = 5, Ears = "fin", Main = 0x3b8cc4, Accent = 0xf7d54a, Angry = true } },
            new EnemyDef { Id = "ramhorn", Name = "Ramhorn", Elem = "fire", Hp = 42, Speed = 3, Dmg = 16, Size = 2, Xp = 7, Might = 55, Focus = 60, Armor = 50, Will = 40, Cost = 4, Tier = 3, Flags = Flag.Charger, Art = new Art { BodyX = 7, BodyY = 5, Head = 5, Ears = "horn", Tail = true, Main = 0xc4493b, Accent = 0xffb03b, Angry = true } },
            new EnemyDef { Id = "shockling", Name = "Shockling", Elem = "volt", Hp = 30, Speed = 4.6f, Dmg = 12, Size = 1.6f, Xp = 5, Might = 45, Focus = 60, Armor = 45, Will = 50, Cost = 3, Tier = 4, Art = new Art { BodyX = 5, BodyY = 5, Head = 5, Ears = "point", Tail = true, Main = 0xe8c02e, Accent = 0x5a3b1a, Angry = true } },
            new EnemyDef { Id = "brute", Name = "Stone Brute", Elem = "stone", Hp = 130, Speed = 2.2f, Dmg = 22, Size = 2.8f, Xp = 15, Might = 65, Focus = 40, Armor = 60, Will = 45, Cost = 9, Tier = 5, Art = new Art { BodyX = 8, BodyY = 7, Head = 5, Ears = "horn", Main = 0x7d7686, Accent = 0xc9a06a, Angry = true } },
        };

        public static readonly EnemyDef[] Bosses =
        {
            new EnemyDef { Id = "hollow-king", Name = "Hollow King", Elem = "spirit", Hp = 900, Speed = 3, Dmg = 20, Size = 6, Xp = 90, Might = 50, Focus = 65, Armor = 50, Will = 55, Art = new Art { BodyX = 9, BodyY = 8, Head = 7, Ears = "horn", Tail = true, Main = 0x4a2f8f, Accent = 0xff5da2, Angry = true } },
            new EnemyDef { Id = "mire-tyrant", Name = "Mire Tyrant", Elem = "water", Elem2 = "venom", Hp = 1300, Speed = 3.2f, Dmg = 24, Size = 6.5f, Xp = 110, Might = 55, Focus = 60, Armor = 55, Will = 55, Art = new Art { BodyX = 10, BodyY = 7, Head = 7, Ears = "fin", Tail = true, Main = 0x1f7f88, Accent = 0xc6ff5a, Angry = true } },
            new EnemyDef { Id = "cinder-maw", Name = "Cinder Maw", Elem = "fire", Hp = 1800, Speed = 3.5f, Dmg = 28, Size = 7, Xp = 130, Might = 55, Focus = 65, Armor = 55, Will = 50, Art = new Art { BodyX = 9, BodyY = 8, Head = 8, Ears = "point", Wings = true, Main = 0xb5342a, Accent = 0xffc53b, Angry = true } },
        };

        public static readonly EnemyDef FinalBoss = new EnemyDef { Id = "tower-warden", Name = "The Warden", Elem = "stone", Elem2 = "iron", Hp = 2600, Speed = 3.8f, Dmg = 32, Size = 8, Xp = 200, Might = 65, Focus = 55, Armor = 65, Will = 55, Art = new Art { BodyX = 10, BodyY = 9, Head = 8, Ears = "horn", Wings = true, Tail = true, Main = 0x3d3a52, Accent = 0xffd24a, Angry = true } };
        static Partner FromEnemy(string id, string role, string blurb, string move, float might, float focus, float maxHp, float armor, float will, float regen, string counter, long target, string text)
        {
            foreach (EnemyDef e in Enemies)
            {
                if (e.Id != id) continue;
                return new Partner { Id = id, Name = e.Name, Role = role, Blurb = blurb, Elem = e.Elem, Elem2 = e.Elem2, Move = move, Might = might, Focus = focus, MaxHp = maxHp, Armor = armor, Will = will, Regen = regen, Art = e.Art, ChallengeCounter = counter, ChallengeTarget = target, ChallengeText = text };
            }
            throw new ArgumentException(id);
        }

        // Sprites from Codex. Names approved by the user; gameplay numbers remain proposals.
        static Stage SlimeForm(string id, string name, string elem, uint main, uint accent)
        {
            return new Stage { Id = id, Name = name, Elem = elem, MoveElements = new[] { elem }, Level = SlimeFormLevel, Scale = 1.35f,
                Gain = "Becomes " + Elements[elem].Name + " type, +45 max HP, +10 armor, +10 will and +9 might and focus",
                Stats = new[] { S("maxHp", 45), S("armor", 10), S("will", 10), S("might", 9), S("focus", 9) },
                Art = new Art { BodyX = 8, BodyY = 6, Head = 5, Legs = 0, Main = main, Accent = accent, Belly = main } };
        }

        static Partner Slime()
        {
            return new Partner { Id = "slime-basic", Name = "Quilven", Role = "Shifter", Blurb = "A tiny puddle of living mercury that can take on any element.", Elem = "basic", Move = "quick-jab", MaxHp = 90, Might = 52, Focus = 52, Armor = 50, Will = 50,
                Art = new Art { BodyX = 5, BodyY = 3, Head = 3, Legs = 0, Main = 0xb8b8c4, Accent = 0x6a4fa0, Belly = 0xb8b8c4 },
                ChallengeCounter = "caught", ChallengeTarget = 1, ChallengeText = "Catch 1 wild creature.",
                FormLevel = SlimeFormLevel, MovePool = new[] { "quick-jab", "screech", "ember-shot", "cinder-puff", "droplet", "mist-spray", "razor-seed", "leaf-flick", "zip-jab", "static-pop", "pebble-shot", "grit-spray", "iron-chip", "tin-swipe", "venom-spit", "bitter-spray", "wisp-shot", "faint-wail", "wind-blade", "breeze-puff" },
                Forms = new[]
                {
                    SlimeForm("slime-flame", "Bublava", "fire", 0xd8342a, 0x4a4040),
                    SlimeForm("slime-tide", "Dewdrip", "water", 0x46b8ff, 0xc8f0ff),
                    SlimeForm("slime-bloom", "Sapple", "leaf", 0x7ac83c, 0x4a9a2c),
                    SlimeForm("slime-volt", "Zippadrip", "volt", 0xf0c020, 0x60c8ff),
                    SlimeForm("slime-stone", "Chunky", "stone", 0x8a5a38, 0xa09080),
                    SlimeForm("slime-iron", "Silvury", "iron", 0xb0b0bc, 0x606070),
                    SlimeForm("slime-venom", "Darpool", "venom", 0x6fb030, 0xb04fd0),
                    SlimeForm("slime-spirit", "Gooky", "spirit", 0xa070e0, 0xe0c8ff),
                    Rodney(),
                } };
        }

        static Stage Rodney()
        {
            Stage form = SlimeForm("slime-sky", "Rodney", "sky", 0x46b8ff, 0xfff1d5);
            form.Blurb = "After harnessing powerful gusts and reshaping its form to to more effectively ride the air currents with its many posable fins, Quilven evolve into Rodney to spiral through the air. Flying faster than the naked eye can see, Rodney are often claimed to be a myth often only showing up in records in photos that show them as only blurs.";
            return form;
        }

        static Partner[] BuildRoster()
        {
            var all = new List<Partner>();
            foreach (Partner p in Starters)
            {
                p.Starter = true;
                all.Add(p);
            }
            // The newer drawn creatures come first on the select screen, then the placeholder enemy creatures.
            all.Add(Furrowkit);
            all.Add(Slime());
            all.Add(Toyat);
            all.Add(Sleach);
            all.Add(Guwug);
            all.Add(GhostFlower);
            all.Add(Shumako);
            all.Add(Bachibebi);
            all.Add(Porkcelin);
            all.Add(Chichar);
            all.Add(FromEnemy("skitter", "Scrapper", "A nimble pest that darts around throwing quick jabs.", "quick-jab", 68, 42, 95, 54, 46, 0, "kills", 500, "Get 500 knockouts in total."));
            all.Add(FromEnemy("spitter", "Sniper", "Sprays slowing bubbles from a safe distance.", "bubble-burst", 42, 72, 90, 42, 54, 0, "runs", 3, "Play 3 runs."));
            all.Add(FromEnemy("sporeling", "Spreader", "Surrounds itself with a slowing cloud and heals as it goes.", "spore-cloud", 42, 64, 100, 46, 58, 1, "bestLevel", 15, "Reach level 15 in a run."));
            all.Add(FromEnemy("wisp", "Curser", "Curses the ground under single targets for heavy damage.", "hex-smite", 38, 76, 85, 40, 56, 0, "caught", 3, "Catch 3 wild creatures."));
            all.Add(FromEnemy("batling", "Windcaller", "A fluffy fishing bat that skims the water on blue wings. Its drooping jowls flutter as it scatters nearby enemies with a burst of wind.", "gust", 50, 64, 80, 42, 54, 0.5f, "bestLevel", 25, "Reach level 25 in a run."));
            all.Add(FromEnemy("ramhorn", "Bruiser", "Sweeps wide cones of flame at close range.", "fire-fan", 70, 56, 115, 50, 34, 0, "guardians", 3, "Beat 3 guardians."));
            all.Add(FromEnemy("shockling", "Striker", "Hits everything in a straight line with lightning.", "arc-lance", 52, 70, 90, 42, 46, 0, "evolutions", 6, "Evolve 6 times."));
            all.Add(FromEnemy("brute", "Juggernaut", "Enormous and slow to kill, lobbing explosive boulders.", "boulder-lob", 74, 36, 170, 68, 44, 0, "wins", 1, "Clear the tower once."));
            return all.ToArray();
        }

        // ---- Growth and temperament (user, 2026-12-11: a simplified stat system so each line plays differently) ----
        // Every level up to GrowthLevels the current stage's lean shares out a growth budget of LeadGrowth +
        // SecondGrowth of each stat's base value: two stats get LeadGrowth and SecondGrowth, three get 40%, 40% and
        // 20% (two main stats and a minor one), an even lean (empty) EvenGrowth to each of Might, Focus, Armor and Will. Max HP grows HpGrowth.
        // Flat, not compounding, so endless Survival runs don't snowball. A stage without an entry keeps the lean of
        // the stage before it; a line without one leans on its two best base stats. Guwug and Quilven grow evenly, so
        // their branches and forms aren't pushed either way.
        // Stages can lean differently (user, 2026-12-11), so how long you keep each stage shapes the final creature:
        // evolving on time gives the line's usual build, holding a stage back keeps more of its growth.
        public const float LeadGrowth = 0.006f, SecondGrowth = 0.003f, HpGrowth = 0.004f, EvenGrowth = 0.00225f;
        // Stats are weighed at level 100 (user, 2026-12-14), as in the RPG's level formula: growth, catch-up and the
        // level-100 values all work on that scale. Runs can still level past it (overlevelling, user 2026-12-14):
        // later levels keep giving picks but add no growth.
        public const int StatLevel = 100, GrowthLevels = StatLevel;
        // Speed has no per-line base, so it grows from the starting move speed.
        public const float BaseSpeed = 8;
        public static readonly Dictionary<string, string[]> Leans = new Dictionary<string, string[]>
        {
            // User, 2026-12-14: Chichar grows Speed and Focus with a little Might, Bijiban evenly, Chamzahar Might
            // (attack) and Speed with a little Focus.
            { "chichar", new[] { "speed", "focus", "might" } }, { "bijiban", new string[0] }, { "chamzahar", new[] { "might", "speed", "focus" } },
            { "fugiri", new[] { "armor", "will" } },
            { "kitseki", new[] { "focus", "will" } },
            { "burrowkit", new[] { "might", "armor" } }, { "stonehog", new[] { "might", "armor" } },
            { "slime-basic", new string[0] },
            { "slime-flame", new[] { "focus", "might" } }, { "slime-tide", new[] { "will", "focus" } }, { "slime-bloom", new[] { "will", "armor" } },
            { "slime-volt", new[] { "focus", "might" } }, { "slime-stone", new[] { "armor", "might" } }, { "slime-iron", new[] { "armor", "will" } },
            { "slime-venom", new[] { "focus", "will" } }, { "slime-spirit", new[] { "focus", "will" } }, { "slime-sky", new[] { "might", "focus" } },
            { "golem-stage-i", new[] { "armor", "might" } }, { "golem-stage-iii", new[] { "armor", "will" } },
            { "sleach", new[] { "might", "armor" } }, { "dealeach", new[] { "might", "focus" } },
            { "guwug", new string[0] }, { "wuguun", new[] { "focus", "will" } }, { "gushe", new[] { "might", "armor" } }, { "xigu", new[] { "armor", "will" } },
            { "ghost-flower-stage-1", new[] { "focus", "will" } },
            { "shumako", new[] { "will", "focus" } },
            { "bachibebi", new[] { "might", "armor" } }, { "rambachious", new[] { "might", "armor" } }, { "shumobachi", new[] { "focus", "will" } },
            { "porkcelin", new[] { "armor", "might" } },
        };

        // Personalized creatures (user, 2026-12-11): moves each line favours. They come up PreferredWeight times as
        // often as other learnable moves in level-up offers and carry a "Favourite" tag. Moves the current stage
        // can't learn are skipped. Quilven (forms follow its moves) and Guwug (only training decides) have none.
        public const int PreferredWeight = 3;
        public static readonly Dictionary<string, string[]> Preferred = new Dictionary<string, string[]>
        {
            { "chichar", new[] { "skyfall", "chain-lightning", "arc-lance", "toxic-cloud", "fester" } },
            { "fugiri", new[] { "droplet", "bubble-burst", "surge", "riptide", "pinpoint" } },
            { "kitseki", new[] { "shard-orbit", "rockslide", "hex", "hex-smite", "wail" } },
            { "burrowkit", new[] { "flame-claw", "flare-charge", "ember-shot", "rockslide", "boulder-lob" } },
            { "golem-stage-i", new[] { "shard-orbit", "boulder-lob", "rockslide", "thorn-orbit", "sap-bite" } },
            { "sleach", new[] { "harpoon-lance", "pinpoint", "steady-strike", "blade-fan", "zip-jab" } },
            { "ghost-flower-stage-1", new[] { "spore-cloud", "seed-bomb", "sun-shot", "hex", "wail" } },
            { "shumako", new[] { "wail", "hex" } },
            { "bachibebi", new[] { "quick-jab", "steady-strike", "flame-claw", "flare-charge", "hex" } },
            { "porkcelin", new[] { "shard-orbit", "boulder-lob", "pinpoint", "anvil-drop" } },
            { "skitter", new[] { "quick-jab", "steady-strike" } },
            { "spitter", new[] { "bubble-burst", "surge", "droplet" } },
            { "sporeling", new[] { "spore-cloud", "seed-bomb", "thorn-orbit" } },
            { "wisp", new[] { "hex-smite", "hex", "wail" } },
            { "batling", new[] { "gust", "wind-blade", "swoop" } },
            { "ramhorn", new[] { "flame-claw", "flare-charge", "fire-fan" } },
            { "shockling", new[] { "arc-lance", "zip-jab", "chain-lightning" } },
            { "brute", new[] { "boulder-lob", "rockslide", "shard-orbit" } },
        };

        public static bool Prefers(Partner p, string moveId)
        {
            string[] list;
            return Preferred.TryGetValue(p.Id, out list) && Array.IndexOf(list, moveId) >= 0;
        }

        // The lean of a line with no entry: its two best base stats (first listed wins a tie).
        public static string[] DefaultLean(Partner p)
        {
            var stats = new List<KeyValuePair<string, float>> { new KeyValuePair<string, float>("might", p.Might), new KeyValuePair<string, float>("focus", p.Focus), new KeyValuePair<string, float>("armor", p.Armor), new KeyValuePair<string, float>("will", p.Will) };
            var sorted = new List<KeyValuePair<string, float>>(stats);
            sorted.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : stats.IndexOf(a).CompareTo(stats.IndexOf(b)));
            return new[] { sorted[0].Key, sorted[1].Key };
        }

        public static readonly string[] LeanStats = { "might", "focus", "armor", "will" };
        // Every stat a lean can name.
        public static readonly string[] GrowthStats = { "might", "focus", "armor", "will", "speed" };

        public static string[] LeanOf(Partner p) { string[] lean; return Leans.TryGetValue(p.Id, out lean) ? lean : DefaultLean(p); }

        // Level-100 values (max HP, Might, Focus, Armor, Will) for paths that would otherwise end weak, keyed by the
        // path's last stage (user, 2026-12-14). Single-stage creatures are strong, simple monotypes for team building;
        // Sleach and Quilven change shape only once. All land slightly under to on par with final-stage evolutions.
        // They keep their base stats and lean, and every level adds an even extra step (CatchUp) so a path evolving on
        // time reaches these values at level 100.
        public static readonly Dictionary<string, float[]> Level100 = new Dictionary<string, float[]>
        {
            { "dealeach", new float[] { 225, 128, 72, 76, 56 } },
            { "slime-flame", new float[] { 215, 82, 94, 68, 68 } }, { "slime-tide", new float[] { 215, 69, 82, 68, 92 } },
            { "slime-bloom", new float[] { 215, 69, 69, 80, 92 } }, { "slime-volt", new float[] { 215, 82, 94, 68, 68 } },
            { "slime-stone", new float[] { 215, 82, 69, 92, 68 } }, { "slime-iron", new float[] { 215, 69, 69, 92, 80 } },
            { "slime-venom", new float[] { 215, 69, 94, 68, 80 } }, { "slime-spirit", new float[] { 215, 69, 94, 68, 80 } },
            { "slime-sky", new float[] { 215, 94, 82, 68, 68 } },
            { "shumako", new float[] { 200, 49, 97, 51, 123 } },
            { "skitter", new float[] { 205, 124, 49, 82, 54 } },
            { "spitter", new float[] { 195, 49, 128, 49, 82 } },
            { "sporeling", new float[] { 215, 49, 119, 54, 88 } },
            { "wisp", new float[] { 190, 45, 132, 47, 86 } },
            { "batling", new float[] { 185, 59, 120, 49, 82 } },
            { "ramhorn", new float[] { 225, 126, 85, 59, 40 } },
            { "shockling", new float[] { 200, 79, 128, 50, 54 } },
            { "brute", new float[] { 245, 128, 42, 102, 51 } },
        };

        static readonly string[] HundredStats = { "maxHp", "might", "focus", "armor", "will" };
        static readonly Dictionary<string, float[]> catchUps = new Dictionary<string, float[]>();

        // The extra growth per level (max HP, Might, Focus, Armor, Will) that takes this path (the stages after the
        // first) from its usual level-100 stats to Level100, evolving on time with an Even temperament; null if the
        // path has no level-100 values.
        public static float[] CatchUp(Partner p, Stage[] path)
        {
            string id = path.Length > 0 ? path[path.Length - 1].Id : p.Id;
            float[] goal, up;
            if (!Level100.TryGetValue(id, out goal)) return null;
            string key = p.Id + "/" + id;
            if (catchUps.TryGetValue(key, out up)) return up;
            float[] start = { p.MaxHp, p.Might, p.Focus, p.Armor, p.Will };
            var v = (float[])start.Clone();
            foreach (Stage st in path)
                foreach (StatChange c in st.Stats)
                {
                    int i = Array.IndexOf(HundredStats, c.Stat);
                    if (i >= 0 && !c.Mul) v[i] += c.Value;
                }
            for (int level = 2; level <= StatLevel; level++)
            {
                // Growth on reaching a level uses the stage held before it, as in Player.GrowLevel.
                int held = 0;
                for (int k = 0; k < path.Length; k++) if ((k == 0 && p.Forms != null ? p.FormLevel : path[k].Level) <= level - 1) held = k + 1;
                string[] lean = null;
                for (int k = held; k >= 1 && lean == null; k--) Leans.TryGetValue(path[k - 1].Id, out lean);
                if (lean == null && !Leans.TryGetValue(p.Id, out lean)) lean = DefaultLean(p);
                v[0] += start[0] * HpGrowth;
                for (int i = 1; i < 5; i++) v[i] += start[i] * Player.LeanGrowth(lean, HundredStats[i]);
            }
            up = new float[5];
            for (int i = 0; i < 5; i++) up[i] = (goal[i] - v[i]) / (StatLevel - 1);
            catchUps[key] = up;
            return up;
        }

        // How many times the line changes shape on its main path.
        public static int Changes(Partner p)
        {
            if (p.Forms != null) return 1 + p.Forms[0].Next.Length;
            return p.Evolutions.Length;
        }

        // "Focus most, then Might", "evenly", or "Speed and Focus most, then Might".
        public static string LeanText(string[] lean)
        {
            if (lean.Length == 0) return "evenly";
            if (lean.Length == 1) return StatName(lean[0]);
            if (lean.Length == 3) return StatName(lean[0]) + " and " + StatName(lean[1]) + " most, then " + StatName(lean[2]);
            return StatName(lean[0]) + " most, then " + StatName(lean[1]);
        }

        // "Grows Speed most, then Focus; as Bijiban evenly; …", for menus. Later stages are listed when their lean
        // differs; branches and forms aren't, as there can be many.
        public static string GrowthText(Partner p)
        {
            string[] lean = LeanOf(p);
            string text = "Grows " + LeanText(lean);
            foreach (Stage st in p.Evolutions)
            {
                string[] next;
                if (!Leans.TryGetValue(st.Id, out next) || string.Join(",", next) == string.Join(",", lean)) continue;
                text += "; as " + st.Name + " " + LeanText(next);
                lean = next;
            }
            string[] fav;
            if (Preferred.TryGetValue(p.Id, out fav)) text += " · Favours " + string.Join(", ", Array.ConvertAll(fav, id => Move(id).Name));
            return text;
        }

        public static string StatName(string stat) { return stat == "maxHp" ? "Max HP" : char.ToUpper(stat[0]) + stat.Substring(1); }

        // Rolled for each run: +Up to one stat and -Down to another, or Even. The raised stat also grows TemperGrowth
        // more each level and the lowered stat that much less. Guwug's branch counts it like any other stat change.
        public const float TemperUp = 0.1f, TemperDown = 0.1f, TemperGrowth = 0.003f;
        public static readonly Temperament[] Temperaments =
        {
            new Temperament("even", "Even", null, null),
            new Temperament("brash", "Brash", "might", "focus"), new Temperament("reckless", "Reckless", "might", "armor"), new Temperament("headstrong", "Headstrong", "might", "will"),
            new Temperament("studious", "Studious", "focus", "might"), new Temperament("dreamy", "Dreamy", "focus", "armor"), new Temperament("intense", "Intense", "focus", "will"),
            new Temperament("placid", "Placid", "armor", "might"), new Temperament("stolid", "Stolid", "armor", "focus"), new Temperament("stubborn", "Stubborn", "armor", "will"),
            new Temperament("pensive", "Pensive", "will", "might"), new Temperament("watchful", "Watchful", "will", "focus"), new Temperament("spirited", "Spirited", "will", "armor"),
        };
        public static Temperament Temper(string id) { return Array.Find(Temperaments, t => t.Id == id) ?? Temperaments[0]; }

        public static readonly Partner[] Partners = BuildRoster();

        // Creatures that only appear to be caught, so the director never sends them as regular enemies.
        static EnemyDef[] BuildWildOnly()
        {
            var all = new List<EnemyDef>();
            foreach (Partner p in Partners)
            {
                // Creatures made from a regular enemy already appear as one. Everything else only shows up to be caught.
                if (Array.Exists(Enemies, e => e.Id == p.Id)) continue;
                all.Add(new EnemyDef { Id = p.Id, Name = p.Name, Elem = p.Elem, Elem2 = p.Elem2, Hp = 25, Speed = 3.6f, Dmg = 8, Size = 1.6f, Xp = 8, Cost = 3, Art = p.Art });
            }
            return all.ToArray();
        }

        public static readonly EnemyDef[] WildOnly = BuildWildOnly();

        public static EnemyDef WildDef(string id)
        {
            foreach (EnemyDef e in Enemies) if (e.Id == id) return e;
            foreach (EnemyDef e in WildOnly) if (e.Id == id) return e;
            return null;
        }

        public static readonly Art MerchantArt = new Art { BodyX = 7, BodyY = 6, Head = 6, Ears = "round", Tail = true, Main = 0xe8c27a, Accent = 0xc75a3c, Belly = 0xfff0d0 };
        public static readonly Art DroneArt = new Art { BodyX = 4, BodyY = 4, Head = 5, Ears = "horn", Wings = true, Legs = 0, Main = 0x9a8f7a, Accent = 0x6cc4d8, Belly = 0xe8dfc8 };

        // Kind selects the behaviour in Moves.cs. Levels raise damage and offer random upgrades.
        static MoveDef SlimeStarter(string id, string name, string elem, Kind kind, float power, string description)
        {
            return new MoveDef { Id = id, Name = name, Elem = elem, Kind = kind, Special = kind != Kind.Bolt || (elem != "stone" && elem != "iron"), Dmg = power, Cd = kind == Kind.Nova ? 2.5f : 1.1f, Range = kind == Kind.Bolt ? 15 : 4, Speed = 18, Radius = 3, Arc = 1, QuilvenLineOnly = true, Desc = description };
        }

        public static readonly MoveDef[] MoveList =
        {
            SlimeStarter("cinder-puff", "Cinder Puff", "fire", Kind.Nova, 6, "Releases a small burst of cinders that hits nearby enemies in every direction."),
            SlimeStarter("mist-spray", "Mist Spray", "water", Kind.Cone, 5, "Sprays a short cone of fine water droplets toward the nearest enemy."),
            SlimeStarter("leaf-flick", "Leaf Flick", "leaf", Kind.Bolt, 5, "Flicks a sharp leaf at the nearest enemy."),
            SlimeStarter("static-pop", "Static Pop", "volt", Kind.Nova, 5, "Discharges a small pulse of static electricity that hits nearby enemies in every direction."),
            SlimeStarter("pebble-shot", "Pebble Shot", "stone", Kind.Bolt, 7, "Hurls a small stone at the nearest enemy."),
            SlimeStarter("grit-spray", "Grit Spray", "stone", Kind.Cone, 5, "Blasts a short cone of coarse grit toward the nearest enemy."),
            SlimeStarter("iron-chip", "Iron Chip", "iron", Kind.Bolt, 7, "Launches a sharp metal chip at the nearest enemy."),
            SlimeStarter("tin-swipe", "Tin Swipe", "iron", Kind.Cone, 6, "Sweeps a thin metal edge in a short arc toward the nearest enemy."),
            SlimeStarter("bitter-spray", "Bitter Spray", "venom", Kind.Cone, 5, "Sprays a short cone of bitter venom toward the nearest enemy."),
            SlimeStarter("wisp-shot", "Wisp Shot", "spirit", Kind.Bolt, 6, "Sends a small bolt of spirit energy at the nearest enemy."),
            SlimeStarter("faint-wail", "Faint Wail", "spirit", Kind.Nova, 6, "Releases a faint spectral cry that hits nearby enemies in every direction."),
            SlimeStarter("breeze-puff", "Breeze Puff", "sky", Kind.Cone, 5, "Blows a short cone of compressed air toward the nearest enemy."),
            // Porkcelin's signature (user, 2026-12-11): coins that bounce between enemies and knock gold loose.
            // Level-ups roll only projectiles, attack speed (cooldown) and bounces.
            new MoveDef { Id = "spare-change", Name = "Spare Change", Elem = "stone", Special = false, Signature = "porkcelin", Kind = Kind.Barrage, Cd = 1.5f, Dmg = 7, Range = 15, Speed = 22, Count = 2, Spread = 0.22f, Bounce = 1, Coins = true, Pool = new[] { "count", "cd", "bounce" }, Desc = "Flings coins at nearby enemies. Each coin bounces on to another enemy, and every hit can knock extra gold loose." },
            new MoveDef { Id = "mercuric-haze", Name = "Mercuric Haze", Elem = "basic", Special = true, Signature = "slime-basic", LearnLevel = 50, Kind = Kind.Nova, Cd = 3.5f, Dmg = 24, Radius = 6, Pool = new[] { "dmg", "cd", "area" }, Desc = "Quilven's level-50 reward for remaining unevolved. Releases red mist with one random damage element per cast. Burn, slow, stun and wet each independently have a 25% chance per target. Kept after evolution." },
            new MoveDef { Id = "ember-shot", Name = "Ember Shot", Elem = "fire", Special = Spec, Kind = Kind.Bolt, Cd = 0.75f, Dmg = 9, Range = 19, Speed = 22, St = new Status(3, 0, 0), Desc = "Fires burning bolts at the nearest enemy." },
            new MoveDef { Id = "flare-ring", Name = "Flare Ring", Elem = "fire", Special = Spec, Kind = Kind.Nova, Cd = 3.2f, Dmg = 16, Radius = 6.5f, St = new Status(4, 0, 0), Knock = 7, Desc = "A blast of fire around you that throws enemies back." },
            // Added 2026-11-09 at the user's request (names and categories from the user, numbers from Claude).
            new MoveDef { Id = "flame-claw", Name = "Flame Claw", Elem = "fire", Special = Phys, Kind = Kind.Cone, Cd = 0.9f, Dmg = 15, Range = 5, Arc = 1.6f, St = new Status(2, 0, 0), Desc = "Rakes nearby enemies with burning claws." },
            new MoveDef { Id = "fire-fan", Name = "Fire Fan", Elem = "fire", Special = Spec, Kind = Kind.Cone, Cd = 1.6f, Dmg = 12, Range = 8, Arc = 1.1f, St = new Status(3, 0, 0), Desc = "Sweeps a wide cone of flame." },
            new MoveDef { Id = "droplet", Name = "Droplet", Elem = "water", Special = Spec, Kind = Kind.Bolt, Cd = 0.7f, Dmg = 8, Range = 19, Speed = 20, Pierce = 1, Desc = "Fast water shots that pass through one enemy." },
            new MoveDef { Id = "bubble-burst", Name = "Bubble Burst", Elem = "water", Special = Spec, Kind = Kind.Barrage, Cd = 2.4f, Dmg = 7, Range = 16, Speed = 13, Count = 4, Spread = 0.42f, St = new Status(0, 1.5f, 0), Desc = "A rapid spray of slowing bubbles." },
            new MoveDef { Id = "riptide", Name = "Riptide", Elem = "water", Special = Phys, Kind = Kind.Vortex, Cd = 6, Dmg = 6, Range = 17, Radius = 5, Dur = 2.8f, Desc = "A whirlpool that drags enemies in and grinds them down." },
            new MoveDef { Id = "razor-seed", Name = "Razor Seed", Elem = "leaf", Special = Phys, Kind = Kind.Boomerang, Cd = 1.15f, Dmg = 10, Range = 13, Speed = 15, Desc = "A spinning seed that flies out and comes back." },
            new MoveDef { Id = "thorn-orbit", Name = "Thorn Orbit", Elem = "leaf", Special = Phys, Kind = Kind.Orbit, Cd = 0.3f, Dmg = 6, Radius = 3.6f, Count = 2, Spin = 2.8f, Desc = "Thorns circle you and cut anything they touch." },
            new MoveDef { Id = "sun-shot", Name = "Sun Shot", Elem = "leaf", Special = Spec, Kind = Kind.Beam, Cd = 2.6f, Dmg = 24, Range = 22, Width = 1.2f, Desc = "Gathers sunlight and fires it as a long beam through every enemy in line." },
            new MoveDef { Id = "spore-cloud", Name = "Spore Cloud", Elem = "leaf", Special = Spec, Kind = Kind.Aura, Cd = 0.55f, Dmg = 4, Radius = 4.8f, St = new Status(0, 0.8f, 0), Desc = "A cloud around you that slows and poisons." },
            new MoveDef { Id = "arc-lance", Name = "Arc Lance", Elem = "volt", Special = Spec, Kind = Kind.Beam, Cd = 1.9f, Dmg = 18, Range = 18, Width = 1.1f, St = new Status(0, 0, 0.25f), Desc = "A straight bolt that hits everything in line." },
            new MoveDef { Id = "skyfall", Name = "Skyfall", Elem = "volt", Special = Spec, Kind = Kind.Smite, Cd = 2.3f, Dmg = 21, Range = 18, Radius = 2.5f, Count = 2, St = new Status(0, 0, 0.4f), Desc = "Lightning strikes random enemies after a short warning." },
            new MoveDef { Id = "zip-jab", Name = "Zip Jab", Elem = "volt", Special = Phys, Kind = Kind.Bolt, Cd = 0.5f, Dmg = 6, Range = 13, Speed = 32, St = new Status(0, 0, 0.12f), Desc = "Lightning-quick jabs at the nearest enemy that stun it for a moment." },
            // Dealeach's signature move, only offered at that stage: a timed dash in the facing direction that hits everything on the way and can't be hit.
            new MoveDef { Id = "lightning-charge", Name = "Lightning Charge", Elem = "volt", Special = Phys, Signature = "dealeach", Kind = Kind.Charge, Cd = 3.2f, Dmg = 34, Range = 8, Width = 1.4f, Speed = 34, Knock = 6, St = new Status(0, 0, 0.3f), Pool = new[] { "dmg", "cd", "area" }, Desc = "Dealeach's signature. Every few seconds, charges forward in the direction you face, striking everything in its path, and can't be hit while charging." },
            new MoveDef { Id = "boulder-lob", Name = "Boulder Lob", Elem = "stone", Special = Phys, Kind = Kind.Lob, Cd = 2.2f, Dmg = 26, Range = 16, Radius = 3.6f, Knock = 8, Desc = "Lobs a rock that explodes where it lands." },
            new MoveDef { Id = "shard-orbit", Name = "Shard Orbit", Elem = "stone", Special = Phys, Kind = Kind.Orbit, Cd = 0.4f, Dmg = 11, Radius = 5, Spin = 1.8f, Desc = "A heavy shard swings around you at long reach." },
            new MoveDef { Id = "hex-smite", Name = "Hex Smite", Elem = "spirit", Special = Spec, Kind = Kind.Smite, Cd = 3, Dmg = 30, Range = 20, Radius = 3.2f, Desc = "Curses the ground under one enemy for heavy damage." },
            new MoveDef { Id = "wail", Name = "Wail", Elem = "spirit", Special = Spec, Kind = Kind.Nova, Cd = 5, Dmg = 11, Radius = 9, St = new Status(0, 0, 0.7f), Desc = "A wide scream that stuns everything nearby." },
            new MoveDef { Id = "anvil-drop", Name = "Anvil Drop", Elem = "iron", Special = Phys, Kind = Kind.Lob, Cd = 2.2f, Dmg = 26, Range = 16, Radius = 3.6f, Knock = 8, Desc = "Lobs an anvil that explodes where it lands." },
            new MoveDef { Id = "blade-fan", Name = "Blade Fan", Elem = "iron", Special = Phys, Kind = Kind.Cone, Cd = 1.6f, Dmg = 13, Range = 8, Arc = 1.1f, Desc = "Sweeps a wide cone of blades." },
            // Sleach's starting move (user, 2026-11-05): a straight piercing line whose level-ups roll only damage,
            // attack area and attack speed (cooldown). Numbers proposed by Claude.
            new MoveDef { Id = "harpoon-lance", Name = "Harpoon Lance", Elem = "iron", Special = Phys, Kind = Kind.Lance, Cd = 1.7f, Dmg = 17, Range = 17, Speed = 30, Width = 0.9f, Pool = new[] { "dmg", "area", "cd" }, Desc = "Throws a long steel harpoon that flies straight ahead and pierces every enemy in its path." },
            new MoveDef { Id = "venom-spit", Name = "Venom Spit", Elem = "venom", Special = Spec, Kind = Kind.Bolt, Cd = 0.85f, Dmg = 8, Range = 18, Speed = 18, St = new Status(0, 1, 0), Desc = "Spits slowing venom at the nearest enemy." },
            new MoveDef { Id = "toxic-cloud", Name = "Toxic Cloud", Elem = "venom", Special = Spec, Kind = Kind.Aura, Cd = 0.55f, Dmg = 4, Radius = 4.8f, St = new Status(0, 0.8f, 0), Desc = "A toxic cloud around you that slows and poisons." },
            new MoveDef { Id = "quick-jab", Name = "Quick Jab", Elem = "basic", Special = Phys, Kind = Kind.Bolt, Cd = 0.6f, Dmg = 7, Range = 17, Speed = 22, Desc = "Quick plain shots at the nearest enemy." },
            // Sky moves (2026-12-01): wind blades cut (physical), a cyclone is raw weather (special).
            new MoveDef { Id = "wind-blade", Name = "Wind Blade", Elem = "sky", Special = Phys, Kind = Kind.Bolt, Cd = 0.8f, Dmg = 8, Range = 18, Speed = 26, Pierce = 2, Desc = "Slices of wind that cut through two enemies." },
            new MoveDef { Id = "cyclone", Name = "Cyclone", Elem = "sky", Special = Spec, Kind = Kind.Vortex, Cd = 5.5f, Dmg = 6, Range = 17, Radius = 5, Dur = 2.6f, Desc = "A whirlwind that pulls enemies in and batters them." },
            new MoveDef { Id = "screech", Name = "Screech", Elem = "basic", Special = Spec, Kind = Kind.Nova, Cd = 5, Dmg = 11, Radius = 9, St = new Status(0, 0, 0.7f), Desc = "A piercing scream that stuns everything nearby." },
            // From the type designs (user, 2026-12-08/09; TYPE-STATUS-DESIGN.md), turned into real-time moves. Numbers are Claude's proposals.
            new MoveDef { Id = "sap-bite", Name = "Sap Bite", Elem = "leaf", Special = Phys, Kind = Kind.Bolt, Cd = 0.8f, Dmg = 8, Range = 12, Speed = 22, St = new Status(0, 0, 0) { Drain = 0.15f }, Desc = "Sticky bites at the nearest enemy that heal you for 15% of the damage." },
            new MoveDef { Id = "seed-bomb", Name = "Seed Bomb", Elem = "leaf", Special = Spec, Kind = Kind.Lob, Cd = 2.6f, Dmg = 22, Range = 15, Radius = 3.4f, St = new Status(0, 1.5f, 0), Desc = "Lobs a seed that bursts where it lands and tangles enemies, slowing them." },
            new MoveDef { Id = "hex", Name = "Hex", Elem = "spirit", Special = Spec, Kind = Kind.Bolt, Cd = 1, Dmg = 9, Range = 18, Speed = 18, St = new Status(0, 0, 0) { Exploit = 2 }, Desc = "A curse bolt that does double damage to enemies already burning, slowed, stunned or wet." },
            new MoveDef { Id = "steady-strike", Name = "Steady Strike", Elem = "basic", Special = Phys, Kind = Kind.Bolt, Cd = 0.9f, Dmg = 11, Range = 18, Speed = 30, Desc = "Plain, reliable, fast-flying strikes at the nearest enemy." },
            new MoveDef { Id = "surge", Name = "Surge", Elem = "water", Special = Spec, Kind = Kind.Beam, Cd = 2.4f, Dmg = 14, Range = 18, Width = 1.2f, St = new Status(0, 0, 0) { Exploit = 2 }, Desc = "A surging jet through every enemy in line; double damage to enemies already wet or carrying another status." },
            new MoveDef { Id = "flare-charge", Name = "Flare Charge", Elem = "fire", Special = Phys, Kind = Kind.Charge, Cd = 3.4f, Dmg = 30, Range = 8, Width = 1.4f, Speed = 32, Knock = 5, St = new Status(3, 0, 0), Recoil = 0.03f, Pool = new[] { "dmg", "cd", "area" }, Desc = "Every few seconds you charge forward wreathed in fire, burning everything in your path. Costs 3% of your max HP each time (never below 1)." },
            new MoveDef { Id = "chain-lightning", Name = "Chain Lightning", Elem = "volt", Special = Spec, Kind = Kind.Smite, Cd = 1.8f, Dmg = 12, Range = 16, Radius = 1.8f, Count = 3, St = new Status(0, 0, 0.15f), Desc = "Lightning jumps between three enemies, jolting each one." },
            new MoveDef { Id = "rockslide", Name = "Rockslide", Elem = "stone", Special = Phys, Kind = Kind.Smite, Cd = 2.6f, Dmg = 18, Range = 16, Radius = 2.4f, Count = 3, St = new Status(0, 0, 0.3f), Desc = "Rocks crash down on three enemies and stun them." },
            new MoveDef { Id = "pinpoint", Name = "Pinpoint", Elem = "iron", Special = Phys, Kind = Kind.Bolt, Cd = 1.1f, Dmg = 13, Range = 20, Speed = 34, St = new Status(0, 0, 0) { Crit = 0.25f }, Desc = "Precise steel darts with a high chance to crit." },
            new MoveDef { Id = "toxic-bite", Name = "Toxic Bite", Elem = "venom", Special = Phys, Kind = Kind.Cone, Cd = 0.9f, Dmg = 12, Range = 4.5f, Arc = 1.4f, St = new Status(0, 1.2f, 0), Desc = "A toxic bite at enemies close by that slows them." },
            new MoveDef { Id = "fester", Name = "Fester", Elem = "venom", Special = Spec, Kind = Kind.Bolt, Cd = 1, Dmg = 8, Range = 17, Speed = 18, St = new Status(0, 0, 0) { Exploit = 2 }, Desc = "Toxic globs that do double damage to enemies already slowed, burning, stunned or wet." },
            new MoveDef { Id = "gust", Name = "Gust", Elem = "sky", Special = Spec, Kind = Kind.Nova, Cd = 3, Dmg = 8, Radius = 7, Knock = 10, Desc = "A blast of wind that throws everything nearby far back." },
            new MoveDef { Id = "swoop", Name = "Swoop", Elem = "sky", Special = Phys, Kind = Kind.Charge, Cd = 3, Dmg = 24, Range = 9, Width = 1.3f, Speed = 36, Knock = 4, Pool = new[] { "dmg", "cd", "area" }, Desc = "Every few seconds you swoop forward, striking everything in your path." },
        };

        // Any move a player can hold, fusions included, for loading a saved run.
        public static MoveDef AnyMove(string id)
        {
            foreach (MoveDef m in MoveList) if (m.Id == id) return m;
            foreach (MoveDef m in TypeFusions.Values) if (m.Id == id) return m;
            foreach (MoveDef m in ReactionFusions.Values) if (m.Id == id) return m;
            foreach (SignatureFusion s in Signature.Values) if (s.Def.Id == id) return s.Def;
            if (GlitchFusion.Id == id) return GlitchFusion;
            throw new FormatException("The saved run has an unknown move: " + id);
        }

        public static MoveDef Move(string id)
        {
            foreach (MoveDef m in MoveList) if (m.Id == id) return m;
            throw new ArgumentException(id);
        }

        public static readonly PassiveDef[] Passives =
        {
            new PassiveDef { Id = "might", Name = "Power Band", Stat = "might", Mul = true, Value = 0.012f, Unit = "%", Desc = "might (physical damage)" },
            new PassiveDef { Id = "focus", Name = "Focus Gem", Stat = "focus", Mul = true, Value = 0.012f, Unit = "%", Desc = "focus (special damage)" },
            new PassiveDef { Id = "haste", Name = "Quick Coil", Stat = "haste", Mul = true, Value = 0.1f, Unit = "%", Desc = "attack speed" },
            new PassiveDef { Id = "area", Name = "Wide Lens", Stat = "area", Mul = true, Value = 0.12f, Unit = "%", Desc = "attack area" },
            new PassiveDef { Id = "speed", Name = "Light Boots", Stat = "speed", Mul = true, Value = 0.07f, Unit = "%", Desc = "move speed" },
            new PassiveDef { Id = "vigor", Name = "Vigor Root", Stat = "maxHp", Value = 22, Unit = "", Desc = "max HP" },
            new PassiveDef { Id = "regen", Name = "Mending Moss", Stat = "regen", Value = 0.7f, Unit = "/s", Desc = "HP regen" },
            new PassiveDef { Id = "armor", Name = "Plate Shell", Stat = "armor", Mul = true, Value = 0.008f, Unit = "%", Desc = "armor (physical defense)" },
            new PassiveDef { Id = "will", Name = "Calm Bell", Stat = "will", Mul = true, Value = 0.008f, Unit = "%", Desc = "will (special defense)" },
            new PassiveDef { Id = "magnet", Name = "Lodestone", Stat = "magnet", Value = 1.8f, Unit = "m", Desc = "pickup range" },
            new PassiveDef { Id = "crit", Name = "Keen Eye", Stat = "crit", Value = 0.06f, Unit = "%", Desc = "crit chance" },
            new PassiveDef { Id = "xp", Name = "Study Charm", Stat = "xpGain", Mul = true, Value = 0.1f, Unit = "%", Desc = "XP gain" },
            new PassiveDef { Id = "jump", Name = "Spring Heel", Stat = "jumpHeight", Mul = true, Value = 0.22f, Unit = "%", Desc = "jump height" },
        };

        static StatChange S(string stat, float v) { return new StatChange(stat, false, v); }
        static StatChange X(string stat, float v) { return new StatChange(stat, true, v); }
        static ItemDef Item(string id, string name, string tier, int max, string desc, params StatChange[] stats)
        {
            return new ItemDef { Id = id, Name = name, Tier = tier, Max = max, Desc = desc, Stats = stats };
        }
        static ItemDef Charm(string id, string name, string elem)
        {
            return Item(id, name, "common", 10, "+30% " + Elements[elem].Name + " move damage and +0.3% might and focus.", S("elem:" + elem, 0.3f), X("power", 0.003f));
        }

        // Items come from chests, shops and bosses rather than level-ups, and most of them stack.
        // Some have no stats: their effect is checked by id in Run.cs or Player.cs.
        public static readonly ItemDef[] Items =
        {
            Item("whetstone", "Whetstone", "common", 10, "+0.8% might (physical damage).", X("might", 0.008f)),
            Item("prism", "Prism Shard", "common", 10, "+0.8% focus (special damage).", X("focus", 0.008f)),
            Item("oil-flask", "Oil Flask", "common", 10, "+8% attack speed.", X("haste", 0.08f)),
            Item("field-lens", "Field Lens", "common", 10, "+8% attack area.", X("area", 0.08f)),
            Item("ration", "Trail Ration", "common", 10, "+15 max HP.", S("maxHp", 15)),
            Item("lucky-coin", "Lucky Coin", "common", 10, "+20% gold.", X("goldGain", 0.2f)),
            Item("feather", "Swift Feather", "common", 10, "+7% move speed.", X("speed", 0.07f)),
            Item("tonic", "Herb Tonic", "common", 10, "+0.6 HP regen per second.", S("regen", 0.6f)),
            Item("honeycomb", "Honeycomb", "common", 10, "+1.5 pickup range.", S("magnet", 1.5f)),
            Charm("ember-charm", "Ember Charm", "fire"),
            Charm("tide-charm", "Tide Charm", "water"),
            Charm("leaf-charm", "Bloom Charm", "leaf"),
            Charm("volt-charm", "Volt Charm", "volt"),
            Charm("stone-charm", "Stone Charm", "stone"),
            Charm("spirit-charm", "Spirit Charm", "spirit"),
            Charm("iron-charm", "Iron Charm", "iron"),
            Charm("venom-charm", "Toxic Charm", "venom"),
            Charm("basic-charm", "Basic Charm", "basic"),
            Charm("sky-charm", "Sky Charm", "sky"),
            // 2% a tooth, so five Common teeth reach 10% lifesteal; rarer rolls go past that (user, 2026-12-10).
            new ItemDef { Id = "leech-tooth", Name = "Leech Tooth", Tier = "rare", Max = 5, Rolled = true, Desc = "Recover {0} of the damage you deal.", Stats = new[] { S("lifesteal", 0.02f) } },
            Item("thorn-mail", "Thorn Mail", "rare", 5, "Enemies that touch you take 25 damage.", S("thorns", 25)),
            Item("spring-boots", "Spring Boots", "rare", 3, "+1 air jump and +15% jump height.", S("extraJumps", 1), X("jumpHeight", 0.15f)),
            Item("keen-scope", "Keen Scope", "rare", 5, "+8% crit chance and +30% crit damage.", S("crit", 0.08f), S("critDmg", 0.3f)),
            Item("iron-boots", "Iron Boots", "rare", 2, "+3.6% armor, -5% speed. Landing from a jump sends out a shockwave that grows with your armor.", X("armor", 0.036f), X("speed", -0.05f)),
            Item("slipshell", "Slipshell", "rare", 1, "You cannot be hit during most of a slide."),
            Item("ember-core", "Ember Core", "rare", 3, "Burning enemies have a 50% chance to explode when they fall."),
            Item("twin-barrel", "Twin Barrel", "epic", 2, "+1 projectile on all moves.", S("extraShots", 1)),
            Item("storm-coil", "Storm Coil", "epic", 3, "+4% crit chance. Crits call lightning onto another nearby enemy.", S("crit", 0.04f)),
            Item("bonk-stick", "Bonk Stick", "epic", 3, "Each hit has a 3% chance to deal 8x damage."),
            Item("war-drum", "War Drum", "epic", 5, "+1.5% might and focus and +15% area.", X("power", 0.015f), X("area", 0.15f)),
            Item("reaper-sash", "Reaper Sash", "epic", 1, "Every 100 knockouts in the run: +0.1% might and focus, up to +3%."),
            Item("second-heart", "Second Heart", "legend", 2, "When you fall, revive once with 60% HP.", S("revives", 1)),
            Item("rally-bell", "Rally Bell", "legend", 1, "Ultimate charges 25% faster, and casting it recharges all your moves.", X("ultRate", 0.25f)),
            Item("master-key", "Master Key", "legend", 1, "Moves can reach level 10.", S("moveCap", 2)),
            Item("glass-crown", "Glass Crown", "legend", 1, "+3% might and focus and +20% attack speed, but -10% max HP.", X("power", 0.03f), X("haste", 0.2f), X("maxHp", -0.1f)),
        };

        static UpgradeDef U(string id, string name, string desc, string stat, float per, bool mul, int max, int cost, float growth = 1.5f)
        {
            return new UpgradeDef { Id = id, Name = name, Desc = desc, Stat = stat, Per = per, Mul = mul, Max = max, BaseCost = cost, Growth = growth };
        }

        public static readonly UpgradeDef[] LabUpgrades =
        {
            U("might", "Training", "+0.4% might and focus per level", "power", 0.004f, true, 8, 20),
            U("vigor", "Stamina", "+8 max HP per level", "maxHp", 8, false, 6, 20),
            U("agility", "Agility", "+2.5% move speed per level", "speed", 0.025f, true, 6, 20),
            U("haste", "Swiftness", "+2% attack speed per level", "haste", 0.02f, true, 5, 30),
            U("area", "Expansion", "+3% attack area per level", "area", 0.03f, true, 5, 30),
            U("crit", "Precision", "+1% crit chance per level", "crit", 0.01f, false, 5, 30),
            U("armor", "Shell", "+0.6% armor and will per level", "guard", 0.006f, true, 5, 30),
            U("regen", "Mending", "+0.2 HP regen per level", "regen", 0.2f, false, 5, 30),
            // One stat each (user, 2026-12-11), so a line can be trained in one direction; Guwug's branch counts them.
            U("brawn", "Brawn", "+0.5% might per level", "might", 0.005f, true, 6, 25),
            U("insight", "Insight", "+0.5% focus per level", "focus", 0.005f, true, 6, 25),
            U("plating", "Plating", "+0.5% armor per level", "armor", 0.005f, true, 6, 25),
            U("resolve", "Resolve", "+0.5% will per level", "will", 0.005f, true, 6, 25),
            U("magnet", "Magnetism", "+0.6 pickup range per level", "magnet", 0.6f, false, 5, 15),
            U("study", "Study", "+5% experience per level", "xpGain", 0.05f, true, 6, 25),
            U("trading", "Trading", "+8% gold per level", "goldGain", 0.08f, true, 6, 15),
            U("fortune", "Fortune", "+10% better rarities per level", "luck", 0.1f, false, 5, 30),
            U("slot", "Fourth Move", "Unlocks your fourth move slot", "moveSlots", 1, false, 1, 120),
            U("vitamins", "Vitamin Slots", "+1 vitamin slot per level", "vitaminSlots", 1, false, 2, 80, 2),
            U("refresh", "Refresh", "+1 Refresh per run", "refreshes", 1, false, 3, 40),
            U("skip", "Skip", "+1 Skip per run", "skips", 1, false, 3, 30),
            U("banish", "Banish", "+1 Banish per run", "banishes", 1, false, 2, 50),
            U("options", "Fourth Option", "Level-ups offer 4 choices", "cardOptions", 1, false, 1, 300),
            U("revive", "Revive", "Start each run with one revive", "revives", 1, false, 1, 400),
        };

        public static readonly Difficulty[] Difficulties =
        {
            new Difficulty { Name = "Normal", Desc = "Shards x1", WinCounter = "winsNormal", Hp = 1, Dmg = 1, Credits = 1, Shards = 1 },
            new Difficulty { Name = "Hard", Desc = "Enemies +70%, shards x1.75", WinCounter = "winsHard", Hp = 1.7f, Dmg = 1.4f, Credits = 1.25f, Shards = 1.75f },
            new Difficulty { Name = "Nightmare", Desc = "Enemies +160%, shards x2.5", WinCounter = "winsNightmare", Hp = 2.6f, Dmg = 1.9f, Credits = 1.5f, Shards = 2.5f },
        };

        public static readonly Pact[] Pacts =
        {
            new Pact { Name = "Pact of Force", Desc = "+2.5% might and focus, but a 15% harder horde", Gain = X("power", 0.025f), Heat = 0.15f },
            new Pact { Name = "Pact of Haste", Desc = "+20% attack speed, but a 15% harder horde", Gain = X("haste", 0.2f), Heat = 0.15f },
            new Pact { Name = "Pact of Reach", Desc = "+25% attack area, but a 10% harder horde", Gain = X("area", 0.25f), Heat = 0.1f },
            new Pact { Name = "Pact of Flesh", Desc = "+60 max HP, but a 15% harder horde", Gain = S("maxHp", 60), Heat = 0.15f },
            new Pact { Name = "Pact of Greed", Desc = "+60% gold, but a 20% harder horde", Gain = X("goldGain", 0.6f), Heat = 0.2f },
        };

        public static readonly Rarity[] Rarities =
        {
            new Rarity { Id = "common", Label = "Common", Mult = 1, Weight = 64, Color = 0x9aa7c7 },
            new Rarity { Id = "rare", Label = "Rare", Mult = 1.4f, Weight = 26, Color = 0x49c8ff },
            new Rarity { Id = "epic", Label = "Epic", Mult = 1.9f, Weight = 8, Color = 0xc88cff },
            new Rarity { Id = "legend", Label = "Legendary", Mult = 2.6f, Weight = 2, Color = 0xffc53b },
        };

        public static int TierIndex(string tier)
        {
            for (int i = 0; i < Rarities.Length; i++) if (Rarities[i].Id == tier) return i;
            return 0;
        }

        static Trade T(StatChange up, string upText, StatChange down, string downText)
        {
            return new Trade { Up = up, UpText = upText, Down = down, DownText = downText };
        }

        // One swap per altar: one stat rises and another falls for the rest of the run.
        public static readonly Trade[] Trades =
        {
            T(X("haste", 0.25f), "+25% attack speed", X("duration", -0.2f), "-20% duration"),
            T(X("xpGain", 0.4f), "+40% experience", X("speed", -0.1f), "-10% move speed"),
            T(X("power", 0.025f), "+2.5% might and focus", X("maxHp", -0.15f), "-15% max HP"),
            T(X("area", 0.3f), "+30% area", X("haste", -0.1f), "-10% attack speed"),
            T(X("goldGain", 0.6f), "+60% gold", S("magnet", -1.5f), "-1.5 pickup range"),
            T(X("guard", 0.036f), "+3.6% armor and will", X("speed", -0.08f), "-8% move speed"),
        };

        const bool Phys = false, Spec = true;

        // One part of a fusion. Each part picks physical or special like any other move.
        static MoveDef P(Kind kind, bool special, float dmg, float range = 0, float radius = 0, float speed = 0, int count = 1, int pierce = 0, float knock = 0, float arc = 0, float width = 0, float dur = 0, float spread = 0, string elem = null, Status st = default(Status), bool spreadAll = false)
        {
            return new MoveDef { Kind = kind, Special = special, Dmg = dmg, Range = range, Radius = radius, Speed = speed, Count = count, Pierce = pierce, Knock = knock, Arc = arc, Width = width, Dur = dur, Spread = spread, Elem = elem, St = st, SpreadAll = spreadAll };
        }

        static MoveDef F(string id, string name, string elem, float cd, string tag, string desc, params MoveDef[] parts)
        {
            foreach (MoveDef p in parts) if (p.Elem == null) p.Elem = elem;
            return new MoveDef { Id = id, Name = name, Elem = elem, Cd = cd, Tag = tag, Desc = desc, Kind = Kind.Fusion, Parts = parts };
        }

        // Two max-level moves fuse at a machine. The pair decides the result, checked in this order:
        // the partner's signature, then a reaction between two elements, then a shared element, then Glitch.
        public static readonly Dictionary<string, SignatureFusion> Signature = new Dictionary<string, SignatureFusion>
        {
            // Chichar line signature, approved by the user on 2026-11-05.
            { "chichar", new SignatureFusion { A = "skyfall", B = "arc-lance", Def = F("canopy-storm", "Canopy Storm", "volt", 2.3f, "Signature fusion", "Strikes fall on several enemies while a long bolt pierces the whole line.",
                P(Kind.Smite, Spec, 36, range: 22, radius: 3, count: 4, st: new Status(0, 0, 0.4f)), P(Kind.Beam, Spec, 34, range: 24, width: 1.5f, st: new Status(0, 0, 0.3f))) } },
            // Sleach line signature, proposed by Claude on 2026-11-05 and not yet approved.
            { "sleach", new SignatureFusion { A = "harpoon-lance", B = "arc-lance", Def = F("storm-harpoon", "Storm Harpoon", "volt", 2.2f, "Signature fusion", "A steel harpoon pierces the whole line while lightning strikes several enemies.",
                P(Kind.Lance, Phys, 40, range: 24, speed: 34, width: 1.3f, elem: "iron"), P(Kind.Smite, Spec, 30, range: 22, radius: 2.8f, count: 3, st: new Status(0, 0, 0.35f))) } },
            { "burrowkit", new SignatureFusion { A = "ember-shot", B = "flare-ring", Def = F("sunspire", "Sunspire", "fire", 2.4f, "Signature fusion", "A burst of flame, then a star of burning bolts in every direction.",
                P(Kind.Nova, Spec, 46, radius: 8, knock: 8, st: new Status(5, 0, 0)), P(Kind.Bolt, Spec, 28, range: 24, speed: 26, count: 6, pierce: 2, spreadAll: true, st: new Status(4, 0, 0))) } },
            { "fugiri", new SignatureFusion { A = "droplet", B = "bubble-burst", Def = F("tidal-jet", "Tidal Jet", "water", 2.2f, "Signature fusion", "A whirlpool under the enemy and a stream of piercing jets.",
                P(Kind.Vortex, Phys, 16, range: 22, radius: 7, dur: 2.4f), P(Kind.Barrage, Spec, 22, range: 22, speed: 22, count: 8, spread: 0.3f, pierce: 3)) } },
            { "golem-stage-i", new SignatureFusion { A = "razor-seed", B = "spore-cloud", Def = F("verdant-gale", "Verdant Gale", "leaf", 2.2f, "Signature fusion", "Three huge seeds fly out and return while thorns erupt around you.",
                P(Kind.Boomerang, Phys, 34, range: 18, speed: 18, count: 3), P(Kind.Nova, Phys, 28, radius: 7, st: new Status(0, 2, 0))) } },
        };

        public static readonly Dictionary<string, MoveDef> TypeFusions = new Dictionary<string, MoveDef>
        {
            { "fire", F("cinder-storm", "Cinder Storm", "fire", 2.8f, "Type fusion", "Fire falls on several enemies, and each strike burns the ground.",
                P(Kind.Smite, Spec, 42, range: 22, radius: 3.6f, count: 4, st: new Status(4, 0, 0)), P(Kind.Cone, Spec, 26, range: 11, arc: 1.5f, st: new Status(3, 0, 0))) },
            { "water", F("maelstrom", "Maelstrom", "water", 3, "Type fusion", "A wide whirlpool drags enemies in while a wave breaks around you.",
                P(Kind.Vortex, Phys, 18, range: 22, radius: 8, dur: 3), P(Kind.Nova, Spec, 34, radius: 9, knock: 5)) },
            { "leaf", F("bramble-rush", "Bramble Rush", "leaf", 2.4f, "Type fusion", "Seeds in a wide fan, then a ring of thorns.",
                P(Kind.Boomerang, Phys, 30, range: 16, speed: 16, count: 4), P(Kind.Nova, Phys, 24, radius: 7, st: new Status(0, 2, 0))) },
            { "volt", F("thunderhead", "Thunderhead", "volt", 2.4f, "Type fusion", "A long lance of lightning and strikes from above.",
                P(Kind.Beam, Spec, 40, range: 26, width: 1.6f, st: new Status(0, 0, 0.3f)), P(Kind.Smite, Spec, 34, range: 22, radius: 3, count: 4, st: new Status(0, 0, 0.4f))) },
            { "stone", F("landslide", "Landslide", "stone", 2.8f, "Type fusion", "A volley of boulders, each ending in a heavy blast.",
                P(Kind.Lob, Phys, 44, range: 22, radius: 4.6f, count: 4, knock: 8)) },
            { "spirit", F("soul-reap", "Soul Reap", "spirit", 3, "Type fusion", "Curses mark several enemies while a scream stuns everyone close.",
                P(Kind.Smite, Spec, 52, range: 24, radius: 3.4f, count: 3), P(Kind.Nova, Spec, 24, radius: 10, st: new Status(0, 0, 0.8f))) },
            { "iron", F("forge-fall", "Forge Fall", "iron", 2.8f, "Type fusion", "A volley of anvils and a storm of blades around you.",
                P(Kind.Lob, Phys, 40, range: 22, radius: 4.4f, count: 3, knock: 8), P(Kind.Cone, Phys, 28, range: 11, arc: 1.5f)) },
            { "venom", F("plague-tide", "Plague Tide", "venom", 2.6f, "Type fusion", "A spray of venom and a wide choking cloud.",
                P(Kind.Barrage, Spec, 20, range: 20, speed: 16, count: 8, spread: 0.6f, st: new Status(0, 1.5f, 0)), P(Kind.Nova, Spec, 30, radius: 9, st: new Status(0, 2, 0))) },
            { "sky", F("tempest", "Tempest", "sky", 2.6f, "Type fusion", "A ring of wind blades in every direction and a cyclone on the nearest enemy.",
                P(Kind.Bolt, Phys, 24, range: 22, speed: 28, count: 8, pierce: 3, spreadAll: true), P(Kind.Vortex, Spec, 16, range: 22, radius: 7, dur: 2.8f)) },
            { "basic", F("all-out", "All Out", "basic", 2.4f, "Type fusion", "A flurry of shots in every direction and a stunning shout.",
                P(Kind.Bolt, Phys, 26, range: 22, speed: 24, count: 6, pierce: 1, spreadAll: true), P(Kind.Nova, Spec, 26, radius: 9, st: new Status(0, 0, 0.6f))) },
        };

        // Keys are the two elements in alphabetical order.
        public static readonly Dictionary<string, MoveDef> ReactionFusions = new Dictionary<string, MoveDef>
        {
            { "fire+water", F("steam-burst", "Steam Burst", "water", 2.6f, "Reaction fusion", "Boiling bursts that stun, followed by a scalding spray.",
                P(Kind.Nova, Spec, 36, radius: 8, st: new Status(0, 0, 0.5f)), P(Kind.Barrage, Spec, 18, range: 18, speed: 16, count: 8, spread: 0.6f, elem: "fire", st: new Status(3, 0, 0))) },
            { "fire+leaf", F("wildfire", "Wildfire", "fire", 2.6f, "Reaction fusion", "Burning seeds that set everything they cross alight.",
                P(Kind.Boomerang, Spec, 32, range: 18, speed: 18, count: 4, st: new Status(5, 0, 0)), P(Kind.Cone, Spec, 24, range: 10, arc: 1.4f, st: new Status(4, 0, 0))) },
            { "volt+water", F("shock-tide", "Shock Tide", "volt", 2.8f, "Reaction fusion", "A charged whirlpool with lightning striking inside it.",
                P(Kind.Vortex, Phys, 16, range: 22, radius: 7, dur: 2.6f, elem: "water"), P(Kind.Smite, Spec, 34, range: 22, radius: 3, count: 4, st: new Status(0, 0, 0.4f))) },
            { "fire+stone", F("magma-rain", "Magma Rain", "fire", 3, "Reaction fusion", "Molten boulders that explode and burn.",
                P(Kind.Lob, Phys, 40, range: 22, radius: 4.4f, count: 4, knock: 6, st: new Status(5, 0, 0))) },
            { "leaf+water", F("bloom-surge", "Bloom Surge", "leaf", 2.6f, "Reaction fusion", "A wave of water, then seeds sprouting from it.",
                P(Kind.Nova, Spec, 30, radius: 8, knock: 5, elem: "water"), P(Kind.Boomerang, Phys, 28, range: 16, speed: 16, count: 3)) },
            { "spirit+volt", F("ghost-arc", "Ghost Arc", "spirit", 2.4f, "Reaction fusion", "A haunted lance, and a curse where it lands.",
                P(Kind.Beam, Spec, 38, range: 26, width: 1.5f, elem: "volt"), P(Kind.Smite, Spec, 44, range: 24, radius: 3.2f, count: 2)) },
        };

        // Any other pair: it works, but copies a random type fusion each time it fires.
        public static readonly MoveDef GlitchFusion = new MoveDef { Id = "glitch", Name = "Glitch", Elem = "spirit", Cd = 3, Tag = "Machine failure", Glitch = true, Kind = Kind.Fusion, Desc = "The machine failed. Each cast copies a random type fusion.", Parts = new MoveDef[0] };

        // Songs chosen by the user (2026-12-02): the title and menus play Castle type beat; each area has its own song.
        // Moss Vault plays Jungle On Da Remix, the 90 s extension of Jungle on da beat (user, 2026-12-10).
        public const string MenuMusic = "castle-type-beat.wav";

        public static readonly Biome[] Biomes =
        {
            new Biome { Name = "Crystal Caves", Music = "the-crystal-caves.wav", Sky = 0x101529, Fog = 0x19253c, FloorA = 0x424b67, FloorB = 0x353c58, Rim = 0x222940, Pillar = 0x3b4460, Plinth = 0x565b7b, Prop = 0x747aa0, Glow = 0x98dfff, HemiTop = 0xa5cef2, HemiBot = 0x282b4b, Sun = 0xc6daff, Sprite = 0xeff5ff },
            new Biome { Name = "Moss Vault", Music = "jungle-on-da-remix.wav", Sky = 0x091a1b, Fog = 0x102727, FloorA = 0x514638, FloorB = 0x3c4031, Rim = 0x142823, Pillar = 0x41483c, Plinth = 0x505747, Prop = 0x555448, Glow = 0x89b5a2, HemiTop = 0xa4c3be, HemiBot = 0x202d2a, Sun = 0xb9d0ce, Sprite = 0xe4f2ed },
            new Biome { Name = "Drowned Valley", Music = "drowned-steps.wav", Sky = 0x9caab5, Fog = 0xa6b5c1, FloorA = 0x747f89, FloorB = 0x63717d, Rim = 0x54616e, Pillar = 0x69747e, Plinth = 0x8c98a3, Prop = 0x788793, Glow = 0xb5c8d6, HemiTop = 0xc3d1df, HemiBot = 0x46505c, Sun = 0xd5dee7, Sprite = 0xeaf1f7 },
            new Biome { Name = "Arid Mesas", Music = "badlands-trompin.wav", Sky = 0x9b7c98, Fog = 0xd39c8c, FloorA = 0xc39473, FloorB = 0xb38170, Rim = 0xa87570, Pillar = 0x935f63, Plinth = 0xc18b74, Prop = 0xb18378, Glow = 0xe7ae8f, HemiTop = 0xe5adb0, HemiBot = 0x624963, Sun = 0xffc383, Sprite = 0xffe3cf },
        };
    }
}


