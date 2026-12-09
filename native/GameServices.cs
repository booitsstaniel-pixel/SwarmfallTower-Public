using System;
using System.Collections.Generic;

namespace Swarmfall
{
    // A platform may supply a presentation-ready roster while retaining the same director.
    // Desktop leaves this unset and keeps its original catalogue and selection behavior.
    sealed class EnemyRoster
    {
        public EnemyDef[] Enemies = Data.Enemies, WildOnly = Data.WildOnly, Bosses = Data.Bosses;
        public EnemyDef FinalBoss = Data.FinalBoss;
        public Dictionary<string, float> Weights;
        public Dictionary<string, string> SourceRoles;
        public float Weight(EnemyDef def) { return Weights == null ? 1 : Weights[def.Id]; }
        public EnemyDef Elite(List<EnemyDef> cards) { return Weights == null ? M.Pick(cards) : M.Weighted(cards, Weight); }
        public EnemyDef WildDef(string id)
        {
            foreach (EnemyDef e in Enemies) if (e.Id == id) return e;
            foreach (EnemyDef e in WildOnly) if (e.Id == id) return e;
            return null;
        }
    }

    // Platform boundary for the game's synthesized sound effects.
    // Desktop and Android backends implement the same small contract.
    public interface IGameAudio : IDisposable
    {
        bool Muted { get; set; }
        void Start();
        void Shoot();
        void Hit();
        void Jump(float pitch = 1);
        void Whoosh();
        void Pickup();
        void Coin();
        void Hurt();
        void Boom(float size = 1);
        void Zap();
        void LevelUp();
        void Alarm();
        void Denied();
    }
}
