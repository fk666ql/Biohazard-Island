using System;
using System.Collections.Generic;
using UnityEngine;

namespace BiohazardIsland
{
    public enum RunPhase { Intermission = 0, Combat = 1, Victory = 2, Defeat = 3 }
    public enum EnemyKind { Shambler = 0, Runner = 1, Spitter = 2, Brute = 3, Boss = 4 }
    public enum PickupKind { Xp = 0, Sample = 1, Medkit = 2 }

    public enum UpgradeId
    {
        Damage = 0,
        FireRate = 1,
        MoveSpeed = 2,
        MaxHealth = 3,
        Multishot = 4,
        Pierce = 5,
        Range = 6,
        Armor = 7,
        Regeneration = 8,
        Magnet = 9,
        Crit = 10,
        ProjectileSpeed = 11,
        EliteHunter = 12,
        Scavenger = 13,
        FieldMedic = 14,
        Adrenaline = 15
    }

    public enum UpgradeRarity { Common = 0, Rare = 1, Epic = 2 }

    public sealed class UpgradeDefinition
    {
        public readonly UpgradeId Id;
        public readonly string Name;
        public readonly string Description;
        public readonly int MaxStacks;
        /// <summary>只影响卡面的标签颜色 / 图标着色，不改变抽取概率。</summary>
        public readonly UpgradeRarity Rarity;

        public UpgradeDefinition(UpgradeId id, string name, string description, int maxStacks, UpgradeRarity rarity)
        {
            Id = id;
            Name = name;
            Description = description;
            MaxStacks = maxStacks;
            Rarity = rarity;
        }
    }

    public enum WeaponId { Rifle = 0, Scattergun = 1, Lancer = 2 }

    /// <summary>武器的不可变图鉴定义；运行时属性由 Survivor 根据升级层数另行计算。</summary>
    public sealed class WeaponDefinition
    {
        public readonly WeaponId Id;
        public readonly string Name;
        public readonly string Description;
        public readonly float DamageScale;
        public readonly float IntervalScale;
        public readonly int ProjectileBonus;
        public readonly float Spread;
        public readonly float RangeScale;
        public readonly float VelocityScale;
        public readonly int PierceBonus;
        public readonly Color32 ProjectileTint;
        public readonly float ProjectileScale;
        public readonly string ShotSound;
        /// <summary>距离小于该值时伤害从 NearScale 线性爬升到 1（贴脸惩罚，0 表示无）。</summary>
        public readonly float NearRampDistance;
        public readonly float NearScale;
        /// <summary>距离超过该值后伤害从 1 线性衰减到 FarScale（远距衰减，FarScale=1 表示无）。</summary>
        public readonly float FalloffStart;
        public readonly float FarScale;

        public WeaponDefinition(WeaponId id, string name, string description, float damageScale, float intervalScale,
            int projectileBonus, float spread, float rangeScale, float velocityScale, int pierceBonus,
            Color32 projectileTint, float projectileScale, string shotSound,
            float nearRampDistance, float nearScale, float falloffStart, float farScale)
        {
            Id = id;
            Name = name;
            Description = description;
            DamageScale = damageScale;
            IntervalScale = intervalScale;
            ProjectileBonus = projectileBonus;
            Spread = spread;
            RangeScale = rangeScale;
            VelocityScale = velocityScale;
            PierceBonus = pierceBonus;
            ProjectileTint = projectileTint;
            ProjectileScale = projectileScale;
            ShotSound = shotSound;
            NearRampDistance = nearRampDistance;
            NearScale = nearScale;
            FalloffStart = falloffStart;
            FarScale = farScale;
        }
    }

    /// <summary>集中保存武器、升级、波次和敌人数值；纯函数规则供服务器与 EditMode 测试共用。</summary>
    public static class Balance
    {
        public const int FinalWave = 10;
        public const float WaveDuration = 24f;
        public const float IntermissionDuration = 18f;
        public static readonly Vector2 ArenaHalfExtents = new Vector2(16f, 11f);

        public const float BaseDamage = 14f;
        public const float BaseFireInterval = 0.55f;
        public const float BaseTargetingRange = 8.5f;
        public const float BaseProjectileVelocity = 13f;

        public static readonly WeaponDefinition[] Weapons =
        {
            new WeaponDefinition(WeaponId.Rifle, "M4 卡宾枪", "均衡的全自动火力，在任何射程都稳定可靠。",
                1f, 1f, 0, 11f, 1f, 1f, 0, new Color32(144, 255, 224, 255), 1f, "shot", 0f, 1f, 0f, 1f),
            new WeaponDefinition(WeaponId.Scattergun, "破门霰弹枪", "每次发射 4 枚弹丸，近距离威力巨大，远距离衰减明显。",
                0.45f, 1.45f, 3, 17f, 0.72f, 0.9f, 0, new Color32(255, 196, 92, 255), 0.72f, "shot_heavy",
                0f, 1f, 2.6f, 0.4f),
            new WeaponDefinition(WeaponId.Lancer, "磁轨长枪", "低速发射远程穿透弹，贴脸射击伤害较低。",
                1.9f, 1.9f, 0, 0f, 1.35f, 1.7f, 1, new Color32(150, 190, 255, 255), 1.25f, "shot_rail",
                3.5f, 0.8f, 0f, 1f)
        };

        // 稀有度按叠加上限分级：上限越少越稀有（Epic ≤ 4 < Common），仅作卡面辨识。
        public static readonly UpgradeDefinition[] Upgrades =
        {
            new UpgradeDefinition(UpgradeId.Damage, "高爆装药", "+22% 武器伤害", 8, UpgradeRarity.Common),
            new UpgradeDefinition(UpgradeId.FireRate, "超频射击", "射速提高 14%", 6, UpgradeRarity.Common),
            new UpgradeDefinition(UpgradeId.MoveSpeed, "伺服腿甲", "+10% 移动速度", 5, UpgradeRarity.Common),
            new UpgradeDefinition(UpgradeId.MaxHealth, "创伤防护板", "+20 最大生命，并恢复 20 点生命", 6, UpgradeRarity.Common),
            new UpgradeDefinition(UpgradeId.Multishot, "分裂枪管", "每次射击 +1 发弹体", 3, UpgradeRarity.Epic),
            new UpgradeDefinition(UpgradeId.Pierce, "箭形弹芯", "弹体额外穿透 1 个目标", 4, UpgradeRarity.Epic),
            new UpgradeDefinition(UpgradeId.Range, "智能瞄具", "+15% 索敌范围", 5, UpgradeRarity.Common),
            new UpgradeDefinition(UpgradeId.Armor, "聚合皮肤", "+3 点伤害减免", 6, UpgradeRarity.Common),
            new UpgradeDefinition(UpgradeId.Regeneration, "纳米虫群", "每秒恢复 +0.8 点生命", 5, UpgradeRarity.Rare),
            new UpgradeDefinition(UpgradeId.Magnet, "样本磁吸", "拾取吸附半径 +1.2", 5, UpgradeRarity.Common),
            new UpgradeDefinition(UpgradeId.Crit, "弱点洞悉", "+10% 暴击率", 5, UpgradeRarity.Rare),
            new UpgradeDefinition(UpgradeId.ProjectileSpeed, "磁轨驱动", "+18% 弹体速度", 4, UpgradeRarity.Rare),
            new UpgradeDefinition(UpgradeId.EliteHunter, "精英猎手", "对重型感染体和首领 +15% 伤害", 5, UpgradeRarity.Rare),
            new UpgradeDefinition(UpgradeId.Scavenger, "生化回收器", "每次消灭额外 +1 份样本", 3, UpgradeRarity.Epic),
            new UpgradeDefinition(UpgradeId.FieldMedic, "战地医疗兵", "+20% 治疗与救援速度", 5, UpgradeRarity.Rare),
            new UpgradeDefinition(UpgradeId.Adrenaline, "肾上腺素激增", "生命越低，射速越高，最多 +8%", 4, UpgradeRarity.Epic)
        };

        /// <summary>每个升级的层数在打包值里占 4 bit，最多 16 个升级、每项最多 15 层。</summary>
        public const int StacksPerUpgradeBits = 4;
        public const int MaxPackedStacks = (1 << StacksPerUpgradeBits) - 1;

        public static string RarityLabel(UpgradeRarity rarity)
        {
            switch (rarity)
            {
                case UpgradeRarity.Rare: return "稀有";
                case UpgradeRarity.Epic: return "史诗";
                default: return "普通";
            }
        }

        public static Color32 RarityColor(UpgradeRarity rarity)
        {
            switch (rarity)
            {
                case UpgradeRarity.Rare: return new Color32(194, 238, 82, 255);
                case UpgradeRarity.Epic: return new Color32(209, 149, 255, 255);
                default: return new Color32(140, 174, 178, 255);
            }
        }

        /// <summary>把每个升级的当前层数打包成一个 long，供 NetworkVariable 同步给 HUD。</summary>
        public static long PackStacks(IReadOnlyList<int> stacks)
        {
            long packed = 0L;
            for (int i = 0; i < Upgrades.Length && i < 16; i++)
            {
                int value = stacks != null && i < stacks.Count ? Mathf.Clamp(stacks[i], 0, MaxPackedStacks) : 0;
                packed |= (long)value << (i * StacksPerUpgradeBits);
            }
            return packed;
        }

        public static int UnpackStack(long packed, int upgradeId)
        {
            if (upgradeId < 0 || upgradeId >= Upgrades.Length)
            {
                return 0;
            }
            return (int)((packed >> (upgradeId * StacksPerUpgradeBits)) & MaxPackedStacks);
        }

        public static WeaponDefinition Weapon(int weaponId)
        {
            int index = weaponId < 0 || weaponId >= Weapons.Length ? 0 : weaponId;
            return Weapons[index];
        }

        public static float WeaponDamage(int weaponId, int damageStacks)
        {
            return BaseDamage * Weapon(weaponId).DamageScale * (1f + 0.22f * damageStacks);
        }

        /// <summary>
        /// 按射击距离给出伤害倍率：霰弹枪超过 FalloffStart 后线性衰减到 FarScale，
        /// 磁轨长枪在 NearRampDistance 内从 NearScale 爬升到 1，步枪恒为 1。
        /// </summary>
        public static float WeaponDamageScaleAtDistance(int weaponId, float distance, float maxRange)
        {
            WeaponDefinition weapon = Weapon(weaponId);
            if (distance < 0f) distance = 0f;
            float scale = 1f;

            if (weapon.NearScale < 1f && weapon.NearRampDistance > 0f && distance < weapon.NearRampDistance)
            {
                scale *= Mathf.Lerp(weapon.NearScale, 1f, distance / weapon.NearRampDistance);
            }

            if (weapon.FarScale < 1f && distance > weapon.FalloffStart)
            {
                float end = Mathf.Max(weapon.FalloffStart + 0.01f, maxRange);
                scale *= Mathf.Lerp(1f, weapon.FarScale, Mathf.InverseLerp(weapon.FalloffStart, end, distance));
            }

            return scale;
        }

        public static float WeaponDamageAtDistance(int weaponId, int damageStacks, float distance, float maxRange)
        {
            return WeaponDamage(weaponId, damageStacks) * WeaponDamageScaleAtDistance(weaponId, distance, maxRange);
        }

        public static float WeaponInterval(int weaponId, int fireRateStacks)
        {
            return BaseFireInterval * Weapon(weaponId).IntervalScale * Mathf.Pow(0.86f, fireRateStacks);
        }

        public static float WeaponRange(int weaponId, int rangeStacks)
        {
            return BaseTargetingRange * Weapon(weaponId).RangeScale * (1f + 0.15f * rangeStacks);
        }

        public static float WeaponVelocity(int weaponId, int velocityStacks)
        {
            return BaseProjectileVelocity * Weapon(weaponId).VelocityScale * (1f + 0.18f * velocityStacks);
        }

        public static int WeaponProjectileCount(int weaponId, int multishotStacks)
        {
            return 1 + Weapon(weaponId).ProjectileBonus + multishotStacks;
        }

        public static int WeaponPierce(int weaponId, int pierceStacks)
        {
            return Weapon(weaponId).PierceBonus + pierceStacks;
        }

        public static Color32 WeaponTint(int weaponId)
        {
            return Weapon(weaponId).ProjectileTint;
        }

        public static int XpForLevel(int level)
        {
            return 7 + Mathf.Max(1, level) * 3;
        }

        public static float EliteDamageMultiplier(int stacks, EnemyKind kind)
        {
            return kind == EnemyKind.Boss || kind == EnemyKind.Brute ? 1f + 0.15f * Mathf.Clamp(stacks, 0, 5) : 1f;
        }

        public static int CoopSharedXp(int collectedAmount)
        {
            return collectedAmount <= 0 ? 0 : Mathf.Max(1, Mathf.CeilToInt(collectedAmount * 0.35f));
        }

        public static int SamplesPerKill(int stacks)
        {
            return 1 + Mathf.Clamp(stacks, 0, 3);
        }

        public static float HealingMultiplier(int stacks)
        {
            return 1f + 0.2f * Mathf.Clamp(stacks, 0, 5);
        }

        public static float ReviveSpeedMultiplier(int stacks)
        {
            return HealingMultiplier(stacks);
        }

        public static float AdrenalineIntervalMultiplier(int stacks, float healthFraction)
        {
            float missingHealth = 1f - Mathf.Clamp01(healthFraction);
            return 1f - 0.08f * Mathf.Clamp(stacks, 0, 4) * missingHealth;
        }

        public static float EnemyHealth(EnemyKind kind, int wave, int playerCount)
        {
            float baseHealth;
            switch (kind)
            {
                case EnemyKind.Runner: baseHealth = 14f; break;
                case EnemyKind.Spitter: baseHealth = 32f; break;
                case EnemyKind.Brute: baseHealth = 90f; break;
                case EnemyKind.Boss: baseHealth = 620f; break;
                default: baseHealth = 24f; break;
            }

            float waveScale = 1f + 0.18f * (Mathf.Max(1, wave) - 1);
            float coopScale = 1f + 0.32f * (Mathf.Max(1, playerCount) - 1);
            float finalBossScale = kind == EnemyKind.Boss && wave >= FinalWave ? 1.65f : 1f;
            return baseHealth * waveScale * coopScale * finalBossScale;
        }

        public static int AutoTargetPriority(EnemyKind kind)
        {
            return kind == EnemyKind.Boss ? 1 : 0;
        }

        public static float EnemySpeed(EnemyKind kind, int wave)
        {
            float speed;
            switch (kind)
            {
                case EnemyKind.Runner: speed = 3.6f; break;
                case EnemyKind.Spitter: speed = 1.7f; break;
                case EnemyKind.Brute: speed = 1.25f; break;
                case EnemyKind.Boss: speed = 1.4f; break;
                default: speed = 2.05f; break;
            }
            return speed + Mathf.Min(0.45f, wave * 0.025f);
        }

        public static int MaxEnemies(int wave, int playerCount)
        {
            return Mathf.Min(145, 24 + wave * 9 + Mathf.Max(1, playerCount) * 8);
        }

        public static float SpawnInterval(int wave, int playerCount)
        {
            float interval = Mathf.Max(0.16f, (0.95f - wave * 0.055f) / Mathf.Sqrt(Mathf.Max(1, playerCount)));
            return wave >= FinalWave ? interval * 1.45f : interval;
        }

        public static Vector2 ClampToArena(Vector2 position, float margin = 0.55f)
        {
            return new Vector2(
                Mathf.Clamp(position.x, -ArenaHalfExtents.x + margin, ArenaHalfExtents.x - margin),
                Mathf.Clamp(position.y, -ArenaHalfExtents.y + margin, ArenaHalfExtents.y - margin));
        }

        public static int[] RollChoices(System.Random random, IReadOnlyList<int> stacks, int count = 3)
        {
            var eligible = new List<int>();
            for (int i = 0; i < Upgrades.Length; i++)
            {
                int current = stacks != null && i < stacks.Count ? stacks[i] : 0;
                if (current < Upgrades[i].MaxStacks)
                {
                    eligible.Add(i);
                }
            }

            for (int i = eligible.Count - 1; i > 0; i--)
            {
                int swapIndex = random.Next(i + 1);
                int temp = eligible[i];
                eligible[i] = eligible[swapIndex];
                eligible[swapIndex] = temp;
            }

            int resultCount = Mathf.Min(count, eligible.Count);
            var result = new int[resultCount];
            for (int i = 0; i < resultCount; i++)
            {
                result[i] = eligible[i];
            }
            return result;
        }

        public static string PhaseLabel(RunPhase phase)
        {
            switch (phase)
            {
                case RunPhase.Combat: return "封锁进行中";
                case RunPhase.Victory: return "岛屿已净化";
                case RunPhase.Defeat: return "信号已中断";
                default: return "补给整备阶段";
            }
        }
    }
}
