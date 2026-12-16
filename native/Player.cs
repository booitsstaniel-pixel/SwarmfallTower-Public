using System;
using System.Collections.Generic;

namespace Swarmfall
{
    sealed class Stats
    {
        // Might and Armor apply to physical moves and hits, Focus and Will to special ones (MoveDef.Special).
        public float Might = 60, Focus = 60, Will = 45, Haste = 1, Area = 1, Duration = 1, Speed = 8, MaxHp = 100, Regen, Armor = 45, Magnet = 4.5f, Crit = 0.05f, XpGain = 1, Luck;
        public int MoveSlots = 3, VitaminSlots = 3, CardOptions = 3;
        public float JumpHeight = 1, ExtraJumps, ExtraShots, CritDmg = 2, Lifesteal, Thorns, GoldGain = 1, Revives, UltRate = 1, MoveCap;

        // Every stat Get and Set know, for saving a run.
        public static readonly string[] Names = { "might", "focus", "will", "haste", "area", "duration", "speed", "maxHp", "regen", "armor", "magnet", "crit", "xpGain", "luck", "jumpHeight", "extraJumps", "extraShots", "critDmg", "lifesteal", "thorns", "goldGain", "revives", "ultRate", "moveCap" };

        public float Get(string stat)
        {
            switch (stat)
            {
                case "might": return Might;
                case "focus": return Focus;
                case "will": return Will;
                case "haste": return Haste;
                case "area": return Area;
                case "duration": return Duration;
                case "speed": return Speed;
                case "maxHp": return MaxHp;
                case "regen": return Regen;
                case "armor": return Armor;
                case "magnet": return Magnet;
                case "crit": return Crit;
                case "xpGain": return XpGain;
                case "luck": return Luck;
                case "jumpHeight": return JumpHeight;
                case "extraJumps": return ExtraJumps;
                case "extraShots": return ExtraShots;
                case "critDmg": return CritDmg;
                case "lifesteal": return Lifesteal;
                case "thorns": return Thorns;
                case "goldGain": return GoldGain;
                case "revives": return Revives;
                case "ultRate": return UltRate;
                case "moveCap": return MoveCap;
                default: throw new ArgumentException(stat);
            }
        }

        public void Set(string stat, float v)
        {
            switch (stat)
            {
                case "might": Might = v; break;
                case "focus": Focus = v; break;
                case "will": Will = v; break;
                case "haste": Haste = v; break;
                case "area": Area = v; break;
                case "duration": Duration = v; break;
                case "speed": Speed = v; break;
                case "maxHp": MaxHp = v; break;
                case "regen": Regen = v; break;
                case "armor": Armor = v; break;
                case "magnet": Magnet = v; break;
                case "crit": Crit = v; break;
                case "xpGain": XpGain = v; break;
                case "luck": Luck = v; break;
                case "jumpHeight": JumpHeight = v; break;
                case "extraJumps": ExtraJumps = v; break;
                case "extraShots": ExtraShots = v; break;
                case "critDmg": CritDmg = v; break;
                case "lifesteal": Lifesteal = v; break;
                case "thorns": Thorns = v; break;
                case "goldGain": GoldGain = v; break;
                case "revives": Revives = v; break;
                case "ultRate": UltRate = v; break;
                case "moveCap": MoveCap = v; break;
                default: throw new ArgumentException(stat);
            }
        }

        // The damage multiplier for a physical (Might) or special (Focus) attack.
        public float Power(bool special) { return special ? Focus : Might; }

        // What gets taken off an incoming physical (Armor) or special (Will) hit.
        public float Guard(bool special) { return special ? Will : Armor; }
    }

    // Anything that fights beside the player: the fossil partner, or a captured ally.
    sealed class Drone
    {
        public float X, Y, Z, T = 0.5f, Angle, Fx, Fz = 1, Size = 1.8f, Anim;
        public string Name = "Ancient flyer", Elem = "stone", FrameId = "drone", BonusText;
        public bool IsAlly, Flying = true;
        public StatChange Bonus;
    }

    sealed class Player
    {
        const float Gravity = 30;
        const float JumpBase = 11;
        const float DiveSpeed = -34;
        const float SlideTime = 0.55f;
        const float SlideCooldown = 0.9f;
        const float SlideBoost = 1.9f;
        const float HurtIframes = 0.45f;
        const float StepHeight = 0.55f;
        const float JumpBuffer = 0.12f;
        const float Coyote = 0.1f;

        // XP needed for the next level.
        public static int XpForLevel(int l) { return (int)Math.Round(8 + l * 5.5f + M.Pow(l, 1.8f)); }

        readonly Run run;
        public readonly Partner Partner;
        public readonly Stats Stats = new Stats();
        public float X, Y, Z, Vx, Vy, Vz;
        public float FacingX, FacingZ = -1;
        public readonly float Radius = 0.55f;
        public float CrowdX, CrowdZ, Kx, Kz;
        public bool Grounded = true;
        public float AirT, JumpBufferT, SlideT, SlideCd, Apex, Iframes, FlashT, Squash, Anim;
        public int JumpsLeft;
        public bool Diving, Moving;
        public float Hp, Xp, Ult;
        public int Level = 1, XpNext = XpForLevel(1);
        public bool IsDead;
        float mesaSafeX,mesaSafeZ,mesaSafeY;
        public void ResetMesaAnchor() { mesaSafeX=mesaSafeZ=mesaSafeY=0; }
        void ReturnFromMesaFall()
        {
            X=mesaSafeX;Z=mesaSafeZ;
            run.Terrain.PushOut(ref X,ref Z,Radius,mesaSafeY,true);
            Y=run.Terrain.Surface(X,Z,mesaSafeY+0.7f);Vx=Vy=Vz=Kx=Kz=0;CrowdX=CrowdZ=0;
            Grounded=true;Diving=false;SlideT=0;Apex=Y;AirT=0;
            run.CamTx=X;run.CamTz=Z;run.CamTy=Y;
            // Environmental damage bypasses temporary attack immunity but still respects god mode and revives.
            Iframes=0;Hurt(Stats.MaxHp*0.15f);Iframes=M.Max(Iframes,1.5f);
            run.Hud.Text(X,Y+2,Z,"Recovered from fall",Hud.TextHurt);
        }
        public readonly List<Move> Moves = new List<Move>();
        public readonly Dictionary<string, int> Picks = new Dictionary<string, int>();
        public readonly Dictionary<string, int> ItemCounts = new Dictionary<string, int>();
        // The summed rarity multipliers of each item held: a Common copy adds 1, a Legendary one 2.6. Effects that
        // used to grow with the count grow with this instead (user, 2026-12-11).
        public readonly Dictionary<string, float> ItemPower = new Dictionary<string, float>();
        // Items whose effect lives in code and grows with ItemPower; their text adds "Effect xN".
        public static readonly HashSet<string> EffectItems = new HashSet<string> { "thorn-mail", "iron-boots", "slipshell", "ember-core", "storm-coil", "bonk-stick", "reaper-sash", "second-heart" };
        // Items with nothing a rarity could scale.
        public static readonly HashSet<string> FixedItems = new HashSet<string> { "master-key", "twin-barrel" };
        // Whole counts never scale with an item's rarity: you get one air jump, projectile or revive, not 1.4.
        static readonly HashSet<string> WholeStats = new HashSet<string> { "extraJumps", "extraShots", "revives", "moveCap" };
        public readonly Dictionary<string, float> ElemBonus = new Dictionary<string, float>();
        public readonly HashSet<string> Fused = new HashSet<string>();
        public readonly HashSet<string> Banished = new HashSet<string>();
        public int Refreshes = 2, Skips = 2, Banishes = 1;
        public readonly List<Drone> Drones = new List<Drone>();
        public Stage[] Stages;
        public int StageIndex;
        public Stage Stage { get { return Stages[StageIndex]; } }
        // Second type, from whichever stage added it. Null until then.
        // First type. A branching form can replace it.
        public string Elem
        {
            get
            {
                for (int k = StageIndex; k >= 0; k--) if (Stages[k].Elem != null) return Stages[k].Elem;
                return Partner.Elem;
            }
        }

        public string SecondElem
        {
            get
            {
                for (int k = StageIndex; k >= 0; k--) if (Stages[k].AddElem != null) return Stages[k].AddElem;
                return Partner.Elem2;
            }
        }

        public Player(Run run, Partner partner)
        {
            this.run = run;
            Partner = partner;
            Stages = partner.Stages();
            Stats.Might = partner.Might;
            Stats.Focus = partner.Focus;
            Stats.MaxHp = partner.MaxHp;
            Stats.Armor = partner.Armor;
            Stats.Will = partner.Will;
            Stats.Regen = partner.Regen;
            Stats.Magnet = partner.Magnet;
            Stats.Luck += partner.Luck;
            Stats.GoldGain += partner.GoldGain;
            Hp = Stats.MaxHp;
            Moves.Add(new Move(partner.Move, Data.Move(partner.Move)));
            // Each run rolls a temperament (user, 2026-12-11).
            Temper = RollTemperaments ? M.Pick(Data.Temperaments) : Data.Temperaments[0];
            if (Temper.Up != null)
            {
                AddStat(Temper.Up, true, Data.TemperUp);
                AddStat(Temper.Down, true, -Data.TemperDown);
            }
            ApplyUpgrades();
        }

        // Lab upgrades take effect at the start of each run.
        void ApplyUpgrades()
        {
            foreach (UpgradeDef u in Data.LabUpgrades)
            {
                int level = run.Profile.Level(u);
                if (level == 0) continue;
                switch (u.Stat)
                {
                    case "moveSlots": Stats.MoveSlots += level; break;
                    case "vitaminSlots": Stats.VitaminSlots += level; break;
                    case "cardOptions": Stats.CardOptions += level; break;
                    case "refreshes": Refreshes += level; break;
                    case "skips": Skips += level; break;
                    case "banishes": Banishes += level; break;
                    default: AddStat(u.Stat, u.Mul, u.Per * level); break;
                }
            }
        }

        // A move-driven dash, like a slide that can't be hit, along (nx, nz) for this distance.
        public void Dash(float nx, float nz, float dist, float speed)
        {
            SlideT = dist / speed;
            SlideCd = M.Max(SlideCd, SlideT);
            Iframes = M.Max(Iframes, SlideT + 0.15f);
            // The slide's drag slows it down, so start faster to cover about the whole distance.
            Vx = nx * speed * 1.35f;
            Vz = nz * speed * 1.35f;
            FacingX = nx;
            FacingZ = nz;
        }

        // The attacker's half of the damage formula for an attack of this power, at your level.
        public float Attack(float power, bool special) { return Data.Attack(Level, power, Stats.Power(special)); }

        // Same-type bonus (user, 2026-12-10): a move of one of the creature's own types hits 25% harder.
        public const float SameTypeMult = 1.25f;
        public const float JumpCap = 2;
        // Jump height gained past the cap, saved toward the next extra jump.
        public float JumpBank;
                public float SameTypeBonus(string elem) { return elem != null && (elem == Elem || elem == SecondElem) ? SameTypeMult : 1; }

        public void AddStat(string stat, bool mul, float amount)
        {
            // "power" is all damage (Might and Focus), "guard" is all defense (Armor and Will).
            if (stat == "power") { AddStat("might", mul, amount); AddStat("focus", mul, amount); return; }
            if (stat == "guard") { AddStat("armor", mul, amount); AddStat("will", mul, amount); return; }
            float before = Stats.Get(stat);
            float after = mul ? before * (1 + amount) : before + amount;
            if (stat == "jumpHeight" && after > JumpCap)
            {
                // Jump height stops at 200%; every further 100% becomes an extra air jump (user, 2026-12-10).
                JumpBank += after - Math.Max(before, JumpCap);
                after = JumpCap;
                while (JumpBank >= 1)
                {
                    JumpBank -= 1;
                    Stats.ExtraJumps += 1;
                    run.Hud.Toast("Jump height maxed: +1 air jump");
                }
            }
            Stats.Set(stat, after);
            if (stat == "maxHp")
            {
                if (after > before) Hp += after - before;
                Hp = M.Min(Hp, Stats.MaxHp);
            }
        }

        public void AddItem(ItemDef def, float mult = 1)
        {
            ItemCounts[def.Id] = ItemCount(def.Id) + 1;
            ItemPower[def.Id] = ItemStrength(def.Id) + mult;
            foreach (StatChange c in def.Stats)
            {
                if (c.Stat.StartsWith("elem:"))
                {
                    string elem = c.Stat.Substring(5);
                    float have;
                    ElemBonus.TryGetValue(elem, out have);
                    ElemBonus[elem] = have + c.Value;
                }
                else
                {
                    // Drawbacks (negative values) and whole counts stay as written.
                    AddStat(c.Stat, c.Mul, c.Value < 0 || WholeStats.Contains(c.Stat) ? c.Value : c.Value * mult);
                }
            }
        }

        // Summed rarity strength of an item, so a Rare copy counts as 1.4. Saves from before rarities count 1 a copy.
        public float ItemStrength(string id)
        {
            float power;
            if (ItemPower.TryGetValue(id, out power)) return power;
            return ItemCount(id);
        }

        // Average rarity multiplier of the copies held, 1 when none.
        public float ItemMult(string id)
        {
            int n = ItemCount(id);
            return n > 0 ? ItemStrength(id) / n : 1;
        }

        public int ItemCount(string id)
        {
            int n;
            ItemCounts.TryGetValue(id, out n);
            return n;
        }

        public void AddDrone()
        {
            Drones.Add(new Drone { X = X, Y = Y + 2, Z = Z, Angle = Drones.Count * 2 });
        }

        public List<Drone> Allies() { return Drones.FindAll(d => d.IsAlly); }

        public void AddAlly(EnemyDef def, bool applyBonus = true)
        {
            AllyBonus bonus = Data.AllyBonusFor(def.Elem);
            Drones.Add(new Drone
            {
                X = X, Y = Y, Z = Z, Angle = Drones.Count * 2, Name = def.Name, Elem = def.Elem, FrameId = def.Id, IsAlly = true,
                Flying = (def.Flags & Flag.Flying) != 0, Size = M.Clamp(def.Size * 1.1f, 1.5f, 2.6f), Bonus = bonus.Stat, BonusText = bonus.Text,
            });
            if (applyBonus) AddStat(bonus.Stat.Stat, bonus.Stat.Mul, bonus.Stat.Value);
        }

        // ---- Saved runs (RunSave.cs) ----

        public void WriteSave(SaveWriter w)
        {
            w.Put("partner", Partner.Id);
            var path = new List<string>();
            foreach (Stage st in Stages) path.Add(st.Id);
            w.Put("stages", string.Join(" ", path.ToArray()));
            w.Put("stage-index", StageIndex);
            w.Put("stage-name", Stage.Name.Replace(' ', '_'));
            w.Put("level", Level);
            w.Put("xp", Xp);
            w.Put("xp-next", XpNext);
            w.Put("hp", Hp);
            w.Put("ult", Ult);
            w.Put("jump-bank", JumpBank);
            w.Put("tools", Refreshes, Skips, Banishes);
            w.Put("haze", mercuricHazeLearned);
            w.Put("temper", Temper.Id);
            if (evolutionOffered != null) w.Put("evolution-offered", evolutionOffered.Replace(' ', '_'));
            if (consumeOffered != null) w.Put("consume-offered", consumeOffered.Replace(' ', '_'));
            foreach (string name in Stats.Names) w.Put("stat", name, Stats.Get(name));
            w.Put("slots", Stats.MoveSlots, Stats.VitaminSlots, Stats.CardOptions);
            foreach (Move m in Moves)
                w.Put("move", m.Def.Id, m.Level, m.Mods.Dmg, m.Mods.Cd, m.Mods.Area, m.Mods.Speed, m.Mods.Dur, m.Mods.Crit, m.Mods.Count, m.Mods.Pierce, m.Mods.Bounce);
            foreach (var kv in Picks) w.Put("vitamin", kv.Key, kv.Value);
            foreach (var kv in ItemCounts) w.Put("item", kv.Key, kv.Value);
            foreach (var kv in ItemPower) w.Put("item-power", kv.Key, kv.Value);
            foreach (var kv in ElemBonus) w.Put("elem", kv.Key, kv.Value);
            foreach (string id in Fused) w.Put("fused", id);
            foreach (string key in Banished) w.Put("banished", key);
            foreach (Drone d in Drones)
            {
                if (d.IsAlly) w.Put("ally", d.FrameId);
                else w.Put("fossil");
            }
        }

        public void ReadSave(SaveReader r)
        {
            string[] path = r.One("stages");
            var all = Partner.AllStages();
            var stages = new Stage[path.Length];
            for (int k = 0; k < path.Length; k++)
            {
                stages[k] = k == 0 ? Stages[0] : all.Find(s => s.Id == path[k]);
                if (stages[k] == null) throw new FormatException("The saved run has an unknown stage: " + path[k]);
            }
            Stages = stages;
            StageIndex = (int)M.Clamp(r.I("stage-index"), 0, stages.Length - 1);
            Level = Math.Max(1, r.I("level"));
            Xp = r.F("xp");
            XpNext = r.I("xp-next");
            JumpBank = r.F("jump-bank");
            string[] tools = r.One("tools");
            Refreshes = (int)SaveReader.Num(tools[0]);
            Skips = (int)SaveReader.Num(tools[1]);
            Banishes = (int)SaveReader.Num(tools[2]);
            mercuricHazeLearned = r.B("haze");
            // Runs saved before temperaments (2026-12-11) continue as Even.
            Temper = r.Has("temper") ? Data.Temper(r.S("temper")) : Data.Temperaments[0];
            evolutionOffered = r.Has("evolution-offered") ? r.S("evolution-offered").Replace('_', ' ') : null;
            consumeOffered = r.Has("consume-offered") ? r.S("consume-offered").Replace('_', ' ') : null;
            foreach (string[] a in r.All("stat")) Stats.Set(a[0], SaveReader.Num(a[1]));
            string[] slots = r.One("slots");
            Stats.MoveSlots = (int)SaveReader.Num(slots[0]);
            Stats.VitaminSlots = (int)SaveReader.Num(slots[1]);
            Stats.CardOptions = (int)SaveReader.Num(slots[2]);
            Moves.Clear();
            foreach (string[] a in r.All("move"))
            {
                MoveDef def = Data.AnyMove(a[0]);
                var mods = new MoveMods
                {
                    Dmg = SaveReader.Num(a[2]), Cd = SaveReader.Num(a[3]), Area = SaveReader.Num(a[4]), Speed = SaveReader.Num(a[5]),
                    Dur = SaveReader.Num(a[6]), Crit = SaveReader.Num(a[7]), Count = (int)SaveReader.Num(a[8]), Pierce = (int)SaveReader.Num(a[9]),
                    Bounce = a.Length > 10 ? (int)SaveReader.Num(a[10]) : 0,
                };
                Moves.Add(new Move(def.Id, def, mods) { Level = (int)SaveReader.Num(a[1]) });
            }
            Picks.Clear();
            foreach (string[] a in r.All("vitamin")) Picks[a[0]] = (int)SaveReader.Num(a[1]);
            ItemCounts.Clear();
            foreach (string[] a in r.All("item")) ItemCounts[a[0]] = (int)SaveReader.Num(a[1]);
            ItemPower.Clear();
            foreach (string[] a in r.All("item-power")) ItemPower[a[0]] = SaveReader.Num(a[1]);
            ElemBonus.Clear();
            foreach (string[] a in r.All("elem")) ElemBonus[a[0]] = SaveReader.Num(a[1]);
            Fused.Clear();
            foreach (string[] a in r.All("fused")) Fused.Add(a[0]);
            Banished.Clear();
            foreach (string[] a in r.All("banished")) Banished.Add(a[0]);
            Drones.Clear();
            foreach (string[] a in r.All("fossil")) AddDrone();
            foreach (string[] a in r.All("ally"))
            {
                EnemyDef def = run.Roster.WildDef(a[0]) ?? Array.Find(Data.Enemies, e => e.Id == a[0]);
                if (def != null) AddAlly(def, false);
            }
            Hp = M.Clamp(r.F("hp"), 1, Stats.MaxHp);
            Ult = M.Clamp(r.F("ult"), 0, 1);
        }

        public void RemoveAlly(Drone ally)
        {
            Drones.Remove(ally);
            StatChange b = ally.Bonus;
            if (b.Mul) AddStat(b.Stat, true, 1 / (1 + b.Value) - 1);
            else AddStat(b.Stat, false, -b.Value);
        }

        // A stage that consumes an ally is offered as a choice instead (ConsumeChoice).
        public bool CanEvolve { get { return StageIndex + 1 < Stages.Length && Level >= Stages[StageIndex + 1].Level && Stages[StageIndex + 1].Consumes == null && run.Money >= Stages[StageIndex + 1].GoldCost; } }

        // The next stage's gold price when the level is reached but the run hasn't the gold yet, else 0.
        public int GoldShort
        {
            get
            {
                if (StageIndex + 1 >= Stages.Length) return 0;
                Stage next = Stages[StageIndex + 1];
                return next.GoldCost > 0 && Level >= next.Level && run.Money < next.GoldCost ? next.GoldCost : 0;
            }
        }

        // A creature with forms changes into one picked from its moves instead of following a fixed line.
        public bool NeedsForm { get { return Partner.Forms != null && Partner.Forms[0].Consumes == null && StageIndex == 0 && Level >= Partner.FormLevel; } }

        public Temperament Temper = Data.Temperaments[0];
        string consumeOffered;

        // Elite Ramhorns and Shuma'kos beaten this run that a Bachi creature can still eat, by enemy ID.
        public readonly Dictionary<string, int> Meals = new Dictionary<string, int>();

        Drone AllyWithId(string id) { return Drones.Find(d => d.IsAlly && d.FrameId == id); }
        bool HasMeal(string id) { return Meals.ContainsKey(id) && Meals[id] > 0; }
        bool CanEat(string id) { return HasMeal(id) || AllyWithId(id) != null; }

        // True if this creature's line evolves by eating that kind of creature.
        public bool Eats(string id) { return Partner.AllStages().Exists(s => s.Consumes == id); }

        // Evolutions that eat a creature and can happen now: at stage 0 the forms, later the next stage.
        List<Stage> ConsumeOptions()
        {
            var options = new List<Stage>();
            if (StageIndex == 0 && Partner.Forms != null && Partner.Forms[0].Consumes != null)
            {
                if (Level >= Partner.FormLevel) foreach (Stage f in Partner.Forms) if (CanEat(f.Consumes)) options.Add(f);
            }
            else if (StageIndex + 1 < Stages.Length)
            {
                Stage next = Stages[StageIndex + 1];
                if (next.Consumes != null && Level >= next.Level && CanEat(next.Consumes)) options.Add(next);
            }
            return options;
        }

        // Asks once per level and set of food, so "Not now" isn't asked again straight away.
        public Choice ConsumeChoice()
        {
            List<Stage> options = ConsumeOptions();
            if (options.Count == 0) return null;
            var food = new List<string>(Allies().ConvertAll(d => d.FrameId));
            foreach (var m in Meals) food.Add(m.Key + "x" + m.Value);
            string key = Level + ":" + string.Join(",", food.ToArray());
            if (key == consumeOffered) return null;
            consumeOffered = key;
            var cards = new List<Card>();
            foreach (Stage option in options)
            {
                Stage chosen = option;
                string name = Data.WildDef(chosen.Consumes).Name;
                string what = HasMeal(chosen.Consumes) ? "the " + name + " you beat" : "your " + name + " ally";
                cards.Add(new Card { Key = "consume:" + chosen.Id, Title = chosen.Name, Tag = "Eats " + what, Color = Data.ElemColor(chosen.AddElem ?? chosen.Elem), Desc = chosen.Gain + ".", Run = () => Consume(chosen) });
            }
            return new Choice { Title = Stage.Name + " can evolve", Sub = "It eats a creature you caught or beat this run. Your roster keeps it.", Cards = cards, CloseLabel = "Not now" };
        }

        // A beaten elite is eaten first, so you keep your ally if you can.
        public void Consume(Stage stage)
        {
            string id = stage.Consumes;
            string name = Data.WildDef(id).Name;
            if (HasMeal(id)) Meals[id]--;
            else
            {
                Drone ally = AllyWithId(id);
                if (ally == null) return;
                RemoveAlly(ally);
            }
            run.RunNews.Add(Stage.Name + " ate a " + name);
            if (StageIndex == 0 && Partner.Forms != null) TakeForm(stage);
            else Evolve();
        }
        // The stats this stage leans towards as it levels: [lead, second], or none for an even lean (Data.Leans).
        public string[] Lean()
        {
            string[] lean;
            for (int k = StageIndex; k >= 0; k--) if (Data.Leans.TryGetValue(Stages[k].Id, out lean)) return lean;
            return Data.DefaultLean(Partner);
        }

        // The self-test turns this off so its runs start from base stats, and sets temperaments itself.
        public static bool RollTemperaments = true;

        // Swaps the temperament, undoing the old one's effect on the stats.
        public void SetTemper(Temperament t)
        {
            foreach (string stat in Data.LeanStats)
            {
                float k = TemperMult(t, stat) / TemperMult(Temper, stat);
                if (k != 1) AddStat(stat, true, k - 1);
            }
            Temper = t;
        }

        static float TemperMult(Temperament t, string stat) { return stat == t.Up ? 1 + Data.TemperUp : stat == t.Down ? 1 - Data.TemperDown : 1; }

        // How much one level grows this stat, before the temperament.
        public static float LeanGrowth(string[] lean, string stat)
        {
            if (lean.Length == 0) return Array.IndexOf(Data.LeanStats, stat) >= 0 ? Data.EvenGrowth : 0;
            int at = Array.IndexOf(lean, stat);
            if (at < 0) return 0;
            float budget = Data.LeadGrowth + Data.SecondGrowth;
            if (lean.Length == 1) return budget;
            // Two stats: 2/3 and 1/3 (LeadGrowth, SecondGrowth). Three: 40%, 40% and 20%.
            if (lean.Length == 3) return budget * (at < 2 ? 0.4f : 0.2f);
            return budget * (at == 0 ? 2 : 1) / 3;
        }

        float BaseStat(string stat)
        {
            switch (stat)
            {
                case "might": return Partner.Might;
                case "focus": return Partner.Focus;
                case "armor": return Partner.Armor;
                case "will": return Partner.Will;
                case "speed": return Data.BaseSpeed;
                default: return Partner.MaxHp;
            }
        }

        // Growth per level along the lean, plus the temperament's push (user, 2026-12-11): a share of the line's base
        // stat each level, up to level GrowthLevels.
        void GrowLevel()
        {
            if (Level > Data.GrowthLevels) return;
            string[] lean = Lean();
            // Paths with level-100 values close the gap a step each level (Data.Level100, Data.CatchUp).
            float[] up = CatchUp();
            foreach (string stat in Data.GrowthStats)
            {
                int at = Array.IndexOf(Data.LeanStats, stat);
                float gain = BaseStat(stat) * LeanGrowth(lean, stat) + (up != null && at >= 0 ? up[at + 1] : 0);
                if (stat == Temper.Up) gain += BaseStat(stat) * Data.TemperGrowth;
                if (stat == Temper.Down) gain -= BaseStat(stat) * Data.TemperGrowth;
                if (gain != 0) AddStat(stat, false, gain);
            }
            float hp = BaseStat("maxHp") * Data.HpGrowth + (up != null ? up[0] : 0);
            AddStat("maxHp", false, hp);
            Hp = M.Min(Stats.MaxHp, Hp + hp);
        }

        // The catch-up for this creature's path. Before Quilven picks a form, the average over its forms.
        float[] CatchUp()
        {
            if (Partner.Forms == null || Stages.Length > 1)
            {
                var path = new Stage[Stages.Length - 1];
                Array.Copy(Stages, 1, path, 0, path.Length);
                return Data.CatchUp(Partner, path);
            }
            float[] sum = null;
            int n = 0;
            foreach (Stage f in Partner.Forms)
            {
                var path = new List<Stage> { f };
                path.AddRange(f.Next);
                float[] up = Data.CatchUp(Partner, path.ToArray());
                if (up == null) continue;
                if (sum == null) sum = new float[5];
                for (int i = 0; i < 5; i++) sum[i] += up[i];
                n++;
            }
            if (sum != null) for (int i = 0; i < 5; i++) sum[i] /= n;
            return sum;
        }

        // Guwug's branch follows its actual Might, Focus and Armor (user, 2026-12-11): its base stats are even, so
        // everything that changes them counts (vitamins, items, allies, lab upgrades, the temperament). The highest
        // wins; a tie is random.
        float Growth(string stat) { return Stats.Get(stat); }

        Stage PickBranch()
        {
            float best = float.MinValue;
            foreach (Stage f in Partner.Forms) best = Math.Max(best, Growth(f.Trigger));
            var tied = new List<Stage>();
            foreach (Stage f in Partner.Forms) if (Growth(f.Trigger) >= best - 0.001f) tied.Add(f);
            return tied[M.RangeInt(0, tied.Count)];
        }

        public void TakeForm(Stage form)
        {
            var path = new List<Stage> { Stages[0], form };
            path.AddRange(form.Next);
            Stages = path.ToArray();
            Evolve();
        }

        string evolutionOffered;
        int goldTold = -1;
        bool mercuricHazeLearned;
        public List<Stage> EvolutionOptions()
        {
            var options = ConsumeOptions();
            if (CanEvolve) options.Add(Stages[StageIndex + 1]);
            if (NeedsForm) options.AddRange(EligibleForms());
            return options;
        }

        public Choice EvolutionChoice(bool manual = false)
        {
            if (Partner.Id == "slime-basic" && StageIndex == 0 && Level >= 50 && !mercuricHazeLearned)
            {
                mercuricHazeLearned = true;
                Moves.Add(new Move("mercuric-haze", Data.Move("mercuric-haze")));
                run.RunNews.Add("Quilven learned Mercuric Haze at level " + Level);
                run.Hud.Toast("Quilven learned Mercuric Haze!");
            }
            List<Stage> options = EvolutionOptions();
            if (options.Count == 0 && GoldShort > 0 && goldTold != StageIndex)
            {
                goldTold = StageIndex;
                run.Hud.Toast(Stages[StageIndex + 1].Name + " needs " + GoldShort.ToString("N0") + " gold to evolve. It's offered once you have it");
            }
            if (options.Count == 0) return null;
            string key = Level + ":" + Stage.Id + ":" + string.Join(",", options.ConvertAll(s => s.Id).ToArray());
            if (!manual && evolutionOffered == key) return null;
            evolutionOffered = key;
            var cards = new List<Card>();
            foreach (Stage option in options)
            {
                Stage chosen = option;
                string cost = chosen.Consumes != null ? " Eats " + Data.WildDef(chosen.Consumes).Name + "." : chosen.GoldCost > 0 ? " Costs " + chosen.GoldCost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " gold." : "";
                cards.Add(new Card { Key = "evolve:" + chosen.Id, Title = chosen.Name, Tag = "Evolve" + cost, Color = Data.ElemColor(chosen.AddElem ?? chosen.Elem ?? Elem), Desc = chosen.Gain + (chosen.GoldCost > 0 ? "" : cost) + GrowsAs(chosen), Run = () => {
                    if (!EvolutionOptions().Contains(chosen)) return;
                    if (chosen.Consumes != null) Consume(chosen);
                    else if (StageIndex == 0 && Partner.Forms != null) TakeForm(chosen);
                    else Evolve();
                } });
            }
            return new Choice { Title = Stage.Name + " can evolve", Sub = Partner.Id == "slime-basic" && StageIndex == 0 && !mercuricHazeLearned ? "Stay Quilven until level 50 to learn Mercuric Haze. You can evolve later from Pause." : "Choose an eligible evolution, or stay unchanged. Reopen from Pause at any time.", CloseLabel = options[0].Consumes != null ? "Not now" : "Stay " + Stage.Name, Cards = cards };
        }

        // " Then grows Might most, then Armor and Speed." when the stage changes how it grows.
        string GrowsAs(Stage next)
        {
            string[] lean;
            if (!Data.Leans.TryGetValue(next.Id, out lean) || string.Join(",", lean) == string.Join(",", Lean())) return "";
            return " Then grows " + Data.LeanText(lean) + ".";
        }

        // The form follows the type that appears most among your current moves (user, 2026-11-09). A tie is
        // settled at random between the tied types. Types with no form (Basic) don't count, and with no typed
        // moves at all any form can come up.
        public Stage PickForm()
        {
            return M.Pick(EligibleForms());
        }

        List<Stage> EligibleForms()
        {
            if (Partner.Forms[0].Trigger != null)
            {
                float best = float.MinValue;
                foreach (Stage f in Partner.Forms) best = Math.Max(best, Growth(f.Trigger));
                return new List<Stage>(Array.FindAll(Partner.Forms, f => Growth(f.Trigger) >= best - 0.001f));
            }
            var counts = new Dictionary<string, int>();
            foreach (Move m in Moves)
            {
                string elem = m.Def.Elem;
                if (Array.Exists(Partner.Forms, f => f.Elem == elem)) counts[elem] = (counts.ContainsKey(elem) ? counts[elem] : 0) + 1;
            }
            int most = 0;
            foreach (int n in counts.Values) most = Math.Max(most, n);
            var tied = new List<Stage>();
            foreach (Stage f in Partner.Forms) if (most == 0 || (counts.ContainsKey(f.Elem) && counts[f.Elem] == most)) tied.Add(f);
            return tied;
        }

        public void Evolve()
        {
            string from = Stage.Name;
            StageIndex++;
            if (Stage.GoldCost > 0)
            {
                run.Money -= Stage.GoldCost;
                run.Audio.Coin();
            }
            run.Profile.Add("evolutions");
            Stage next = Stage;
            foreach (StatChange c in next.Stats) AddStat(c.Stat, c.Mul, c.Value);
            string gained = next.AddElem ?? next.Elem;
            if (gained != null)
            {
                float have;
                ElemBonus.TryGetValue(gained, out have);
                ElemBonus[gained] = have + SecondTypeBonus;
            }
            Heal(Stats.MaxHp * 0.35f);
            Ult = M.Min(1, Ult + 0.5f);
            Iframes = M.Max(Iframes, 1.5f);
            FlashT = 1;
            uint color = Data.ElemColor(Elem);
            run.Vfx.RingFx(X, Y, Z, 11, 0xffffff, 0.7f, 0.1f);
            run.Vfx.Burst(X, Y + 1.5f, Z, color, 40, 9, 0.45f, 0.7f);
            run.Blast(X, Y, Z, 9, Attack(30, true), Elem, color, 14, new Status(0, 0, 0.8f), 0, SecondElem, true);
            run.Hud.Banner(from + " evolved into " + next.Name + "!", next.Gain);
            run.Audio.LevelUp();
            run.Freeze(0.2f);
            run.AddTrauma(0.5f);
        }

        void UpdateDrones(float dt)
        {
            Enemies enemies = run.Enemies;
            foreach (Drone d in Drones)
            {
                d.Angle += dt * 1.1f;
                float tx = X + M.Cos(d.Angle) * 2.6f;
                float tz = Z + M.Sin(d.Angle) * 2.6f;
                float k = 1 - M.Exp(-dt * 5);
                float stepX = (tx - d.X) * k, stepZ = (tz - d.Z) * k;
                d.X += stepX;
                d.Z += stepZ;
                float moved = M.Hypot(stepX, stepZ);
                if (moved > 0.0005f)
                {
                    d.Fx = stepX / moved;
                    d.Fz = stepZ / moved;
                }
                d.Anim += moved * 2.2f;
                float ground = d.Flying ? Y + 2.2f : run.Terrain.HeightAt(d.X, d.Z);
                d.Y += (ground - d.Y) * k;
                d.T -= dt;
                if (d.T > 0) continue;
                int i = enemies.Nearest(d.X, d.Z, 20, d.Elem);
                if (i < 0)
                {
                    d.T = 0.2f;
                    continue;
                }
                d.T = 0.9f / Stats.Haste;
                float dx = enemies.X[i] - d.X;
                float dz = enemies.Z[i] - d.Z;
                float dist = M.Hypot(dx, dz);
                if (dist < 0.001f) dist = 1;
                float flight = dist / 24;
                Shot s = run.Projectiles.Spawn();
                if (s == null) continue;
                s.X = d.X; s.Y = d.Y; s.Z = d.Z;
                s.Vx = dx / dist * 24;
                s.Vy = (enemies.Y[i] + enemies.Hgt[i] * 0.55f - d.Y) / flight;
                s.Vz = dz / dist * 24;
                s.Life = 1.2f;
                s.Dmg = Attack(d.IsAlly ? 14 : 22, false);
                s.Elem = d.Elem;
                s.Color = Data.ElemColor(d.Elem);
            }
        }

        public void AddXp(float amount)
        {
            Xp += amount * Stats.XpGain;
            while (Xp >= XpNext)
            {
                Xp -= XpNext;
                Level++;
                XpNext = XpForLevel(Level);
                GrowLevel();
                // The Porkcelin line grows luckier and richer every level.
                if (Partner.LuckPerLevel > 0) AddStat("luck", false, Partner.LuckPerLevel);
                if (Partner.GoldPerLevel > 0) AddStat("goldGain", false, Partner.GoldPerLevel);
                run.Profile.Best("bestLevel", Level);
                run.PendingLevels++;
            }
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0 || run.Director.HealingBlocked) return;
            float before = Hp;
            Hp = M.Min(Stats.MaxHp, Hp + amount);
            float gained = Hp - before;
            if (gained >= 1) run.Hud.Text(X, Y + 2, Z, "+" + (int)Math.Round(gained), Hud.TextHeal);
        }

        public void Shove(float nx, float nz, float force)
        {
            Kx += nx * force;
            Kz += nz * force;
        }

        // Returns true when a revive saved the player.
        bool TryRevive()
        {
            if (Stats.Revives < 1) return false;
            Stats.Revives--;
            Hp = Stats.MaxHp * M.Min(1, 0.6f * ItemMult("second-heart"));
            Iframes = 2.5f;
            run.Vfx.RingFx(X, Y, Z, 12, 0xffffff, 0.7f, 0.1f);
            run.Blast(X, Y, Z, 10, Attack(60, true), Elem, 0xffffff, 14, new Status(0, 0, 1), 0, SecondElem, true);
            run.Hud.Banner("Second Heart", "You got back up");
            return true;
        }

        float lastImmune = -1;
        public float LastHit;
        const float SecondTypeBonus = 0.25f;
        // amount is final damage; enemy attacks already went through the damage formula against your Armor or Will.
        public bool Hurt(float amount)
        {
            if (IsDead || Iframes > 0 || run.GodMode) return false;
            // Zero means the attacker's type can't touch this one.
            if (amount <= 0)
            {
                if (run.Time - lastImmune > 0.5f)
                {
                    lastImmune = run.Time;
                    run.Hud.Text(X, Y + 2, Z, "Immune", Hud.TextWeak);
                }
                return false;
            }
            float dmg = M.Max(1, amount);
            LastHit = amount;
            Hp -= dmg;
            Iframes = HurtIframes;
            FlashT = 1;
            run.Hud.Text(X, Y + 2, Z, "-" + (int)Math.Round(dmg), Hud.TextHurt);
            run.Hud.FlashDamage();
            run.Audio.Hurt();
            run.Vfx.Burst(X, Y + 1, Z, 0xff4a4a, 8, 5, 0.26f, 0.35f);
            run.AddTrauma(0.32f);
            run.Freeze(0.045f);
            if (Hp <= 0 && !TryRevive())
            {
                Hp = 0;
                IsDead = true;
                run.OnPlayerDead();
            }
            return true;
        }

        public void Update(float dt)
        {
            GameInput input = run.Input;
            Terrain terrain = run.Terrain;
            Vfx vfx = run.Vfx;
            IGameAudio audio = run.Audio;
            Stats s = Stats;
            bool onIce = Grounded && terrain.OnIce(X,Z);
            if(terrain.IsMesa && Grounded && terrain.SafeMesaLedge(X,Z,Y,Radius))
            { mesaSafeX=X;mesaSafeZ=Z;mesaSafeY=Y; }
            float yaw = run.CamYaw;
            float rightX = M.Cos(yaw), rightZ = -M.Sin(yaw);
            float fwdX = -M.Sin(yaw), fwdZ = -M.Cos(yaw);

            float ix = (input.IsDown(GameButton.D) || input.IsDown(GameButton.Right) ? 1 : 0) - (input.IsDown(GameButton.A) || input.IsDown(GameButton.Left) ? 1 : 0);
            float iz = (input.IsDown(GameButton.W) || input.IsDown(GameButton.Up) ? 1 : 0) - (input.IsDown(GameButton.S) || input.IsDown(GameButton.Down) ? 1 : 0);
            float len = M.Hypot(ix, iz);
            if (len > 1)
            {
                ix /= len;
                iz /= len;
            }
            float moveX = rightX * ix + fwdX * iz;
            float moveZ = rightZ * ix + fwdZ * iz;
            Moving = len > 0.05f;
            if (Moving)
            {
                float l = M.Hypot(moveX, moveZ);
                if (l < 0.001f) l = 1;
                FacingX = moveX / l;
                FacingZ = moveZ / l;
            }

            Iframes = M.Max(0, Iframes - dt);
            FlashT = M.Max(0, FlashT - dt * 5);
            SlideCd = M.Max(0, SlideCd - dt);
            Squash *= M.Exp(-dt * 12);
            Heal(s.Regen * dt);
            Ult = M.Min(1, Ult + dt / 90 * s.UltRate);
            UpdateDrones(dt);

            // Pressing slide on the ground dashes; in the air it dives straight down into a slam.
            if (input.WasPressed(GameButton.Shift) || input.WasPressed(GameButton.Control))
            {
                float above = Y - terrain.Surface(X, Z, Y);
                if (!Grounded && !Diving && above > 1.2f)
                {
                    Diving = true;
                    Vy = DiveSpeed;
                    Vx *= 0.35f;
                    Vz *= 0.35f;
                    Squash = -0.7f;
                    vfx.RingFx(X, Y + 0.6f, Z, 1.4f, 0xffffff, 0.25f);
                    audio.Whoosh();
                }
                else if (Grounded && SlideCd <= 0 && Moving)
                {
                    SlideT = SlideTime;
                    SlideCd = SlideCooldown;
                    Iframes = M.Max(Iframes, ItemCount("slipshell") > 0 ? 0.4f * ItemMult("slipshell") : 0.18f);
                    Vx = FacingX * s.Speed * SlideBoost;
                    Vz = FacingZ * s.Speed * SlideBoost;
                    vfx.Dust(X, Y, Z, 0xe8d8c0, 8, 4);
                    audio.Whoosh();
                }
            }

            if (SlideT > 0)
            {
                SlideT -= dt;
                float drag = M.Exp(-dt * (onIce ? 0.35f : 2.2f));
                Vx *= drag;
                Vz *= drag;
                if (M.Rand() < 0.5f) vfx.Dust(X, Y, Z, 0xe8d8c0, 1, 1.5f);
            }
            else if (Grounded)
            {
                float k = 1 - M.Exp(-dt * (onIce ? 1.5f : 14));
                float targetSpeed = s.Speed * (onIce ? 1.65f : 1);
                Vx += (moveX * targetSpeed - Vx) * k;
                Vz += (moveZ * targetSpeed - Vz) * k;
            }
            else if (!Diving)
            {
                // In the air you can steer, but speed gained from a slide is kept.
                float accel = M.Min(s.Speed * 0.9f, 40 * dt * s.Speed / 8);
                Vx += moveX * accel;
                Vz += moveZ * accel;
                float speed = M.Hypot(Vx, Vz);
                float cap = s.Speed * 1.7f;
                if (speed > cap)
                {
                    Vx *= cap / speed;
                    Vz *= cap / speed;
                }
                if (!Moving)
                {
                    float drag = M.Exp(-dt * 1.2f);
                    Vx *= drag;
                    Vz *= drag;
                }
            }

            // Jump, with a small input buffer and coyote window so it never feels dropped.
            if (input.WasPressed(GameButton.Space)) JumpBufferT = JumpBuffer;
            JumpBufferT -= dt;
            float jumpSpeed = JumpBase * M.Sqrt(s.JumpHeight);
            if (JumpBufferT > 0 && !Diving)
            {
                if (Grounded || AirT < Coyote)
                {
                    Vy = jumpSpeed;
                    Grounded = false;
                    AirT = Coyote;
                    JumpsLeft = (int)s.ExtraJumps;
                    JumpBufferT = 0;
                    Squash = -0.5f;
                    vfx.Dust(X, Y, Z, 0xe8d8c0, 5, 3);
                    audio.Jump();
                }
                else if (JumpsLeft > 0)
                {
                    JumpsLeft--;
                    Vy = jumpSpeed * 0.92f;
                    JumpBufferT = 0;
                    Squash = -0.5f;
                    vfx.RingFx(X, Y, Z, 1.6f, 0xffffff, 0.3f);
                    audio.Jump(1.3f);
                }
            }

            if (Diving)
            {
                Vy = M.Min(Vy, DiveSpeed);
                vfx.Trail(X + M.Range(-0.3f, 0.3f), Y + M.Range(0.3f, 1.4f), Z + M.Range(-0.3f, 0.3f), 0xffffff, 0.35f, 0.25f);
            }
            Vy -= Gravity * dt;

            float decay = M.Exp(-dt * 7);
            Kx *= decay;
            Kz *= decay;
            float terrainSpeed = Grounded ? terrain.GroundSpeed(X, Z) : 1;
            float oldX=X,oldZ=Z,oldY=Y;
            X += (Vx * terrainSpeed + Kx) * dt + CrowdX;
            Z += (Vz * terrainSpeed + Kz) * dt + CrowdZ;
            if(Grounded && Y<0.5f && terrain.IsValley) { float cx,cz;terrain.CanalCurrent(X,Z,out cx,out cz);X+=cx*dt;Z+=cz*dt; }
            CrowdX = CrowdZ = 0;
            Y += Vy * dt;
            Apex = M.Max(Apex, Y);

            if(terrain.IsMesa && Vy<0)Y=terrain.SweepSceneryTop(X,Z,oldY,Y);
            terrain.ResolveRimMotion(oldX,oldZ,ref X,ref Z,Y,Radius,Grounded,dt);
            terrain.PushOut(ref X, ref Z, Radius, Y, terrain.IsMesa);
            if(terrain.IsMesa && Y < -18) { ReturnFromMesaFall();return; }

            float ground = terrain.Surface(X, Z, Y);
            bool snapping = Grounded && Y - ground < StepHeight && Vy <= 0;
            if (Y <= ground || snapping)
            {
                bool wasAir = !Grounded;
                Y = ground;
                Vy = 0;
                Grounded = true;
                AirT = 0;
                if (wasAir) Land(Apex - ground);
                Apex = ground;
            }
            else
            {
                Grounded = false;
                AirT += dt;
            }

            if (Moving && Grounded) Anim += dt * (SlideT > 0 ? 18 : 10);
        }

        void Land(float fall)
        {
            Squash = M.Min(0.6f, 0.15f + fall * 0.05f);
            run.Vfx.Dust(X, Y, Z, 0xe8d8c0, 6, 3);
            float boots = ItemStrength("iron-boots");
            if (boots > 0 && fall > 1)
            {
                // The shockwave hits with your Armor in place of Might.
                float bootDmg = Data.Attack(Level, 12 * boots, Stats.Armor);
                run.Blast(X, Y, Z, 3 + Stats.Armor * 0.02f, bootDmg, "stone", 0xc9a06a, 6, default(Status), 0);
            }
            if (!Diving) return;
            Diving = false;
            // The slam scales with how far you fell.
            float r = M.Min(9, 3.2f + fall * 0.4f) * Stats.Area;
            float dmg = Attack(14 + fall * 3.5f, false);
            run.Blast(X, Y, Z, r, dmg, Elem, Data.ElemColor(Elem), 9, new Status(0, 0, 0.35f), 0, SecondElem);
            run.Audio.Boom(0.8f);
            Iframes = M.Max(Iframes, 0.25f);
        }

        public void Ultimate()
        {
            if (Ult < 1 || IsDead) return;
            Ult = 0;
            run.Profile.Add("ultimates");
            if (ItemCount("rally-bell") > 0) foreach (Move m in Moves) m.CdLeft = 0;
            uint color = Data.ElemColor(Elem);
            float dmg = Attack(60 * (1 + StageIndex * 0.5f), true);
            Iframes = 1.5f;
            run.Vfx.RingFx(X, Y, Z, 16, 0xffffff, 0.6f, 0.08f);
            for (int k = 0; k < 3; k++)
            {
                float r = 8 + k * 5;
                run.After(k * 0.22f, () => run.Blast(X, Y, Z, r, dmg, Elem, color, 12, new Status(0, 0, 0.8f), 0, SecondElem));
            }
            run.AddTrauma(0.7f);
            run.Freeze(0.12f);
            run.Audio.Boom(1.4f);
        }
    }
}
