using UnityEngine;

namespace BiohazardIsland
{
    public struct SurvivorSnapshot
    {
        public float Health;
        public float MaxHealth;
        public int Level;
        public int Xp;
        public int NextXp;
        public int Samples;
        public int Kills;
        public int PendingUpgrades;
        public bool Alive;
        public float DownedRemaining;
        public int Offer0;
        public int Offer1;
        public int Offer2;
        public int Weapon;
        public long UpgradeLevels;
        public Vector2 Position;
        public float FireTimer;
    }
}
