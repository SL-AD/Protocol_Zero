// @trace MECH-010 只读快照：插件拿到的是副本，改它不影响仿真
using System;

namespace Pz.Api
{
    public enum Team
    {
        Spectator = 0,
        ClassD = 1,
        Scientist = 2,
        Guard = 3,
        Mtf = 4,
        Chaos = 5,
        Anomaly = 6
    }

    public readonly struct PlayerSnapshot
    {
        public PlayerSnapshot(int id, string name, Team team, float health, float maxHealth, bool escaped)
        {
            Id = id; Name = name; Team = team;
            Health = health; MaxHealth = maxHealth; Escaped = escaped;
        }

        public int Id { get; }
        public string Name { get; }
        public Team Team { get; }
        public float Health { get; }
        public float MaxHealth { get; }
        public bool Escaped { get; }
    }

    public readonly struct DamageEvent
    {
        public DamageEvent(int attackerId, int victimId, float amount, string cause)
        {
            AttackerId = attackerId; VictimId = victimId; Amount = amount; Cause = cause;
        }

        public int AttackerId { get; }
        public int VictimId { get; }
        public float Amount { get; }
        public string Cause { get; }
    }
}
