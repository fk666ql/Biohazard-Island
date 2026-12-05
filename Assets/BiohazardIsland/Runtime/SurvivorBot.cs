using System;
using UnityEngine;

namespace BiohazardIsland
{
    public sealed partial class Survivor
    {
        private bool botMode;
        private float botActionTimer;

        private void InitializeBot()
        {
            botMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--bot") >= 0;
        }

        /// <summary>仅合成正常移动输入：救援、拾取、环绕和弹幕避让，不修改战斗数值。</summary>
        private Vector2 BotMovement()
        {
            Vector2 position = transform.position;
            float phase = OwnerClientId * 1.73f;
            Vector2 target = new Vector2(Mathf.Cos(Time.time * 0.43f + phase) * 9.5f, Mathf.Sin(Time.time * 0.57f + phase) * 6.8f);
            float nearestDowned = float.MaxValue;
            for (int i = 0; i < Players.Count; i++)
            {
                Survivor ally = Players[i];
                if (ally == null || ally == this || !ally.IsSpawned || ally.AliveNet.Value || ally.DownedRemaining.Value <= 0f) continue;
                float distance = Vector2.Distance(position, ally.transform.position);
                if (distance < nearestDowned)
                {
                    nearestDowned = distance;
                    target = ally.transform.position;
                }
            }

            // 救援优先；没有倒地队友时主动拾取附近补给，负伤时优先医疗包，健康时把医疗包留给队友。
            if (nearestDowned == float.MaxValue)
            {
                float bestScore = float.MinValue;
                for (int i = 0; i < Pickup.All.Count; i++)
                {
                    Pickup pickup = Pickup.All[i];
                    if (pickup == null || !pickup.IsSpawned) continue;
                    float distance = Vector2.Distance(position, pickup.transform.position);
                    if (distance > 13f) continue;
                    float healthFraction = Health.Value / Mathf.Max(1f, MaxHealth.Value);
                    bool finalCombat = GameDirector.Instance != null && GameDirector.Instance.CurrentWave == Balance.FinalWave && GameDirector.Instance.CurrentPhase == RunPhase.Combat;
                    if (finalCombat && pickup.Kind != PickupKind.Medkit) continue;
                    if (pickup.Kind == PickupKind.Medkit && healthFraction > (finalCombat ? 0.45f : 0.78f)) continue;
                    float priority = pickup.Kind == PickupKind.Xp ? 2.2f : pickup.Kind == PickupKind.Medkit ? 4f : 0.7f;
                    float score = priority * 18f + pickup.ValueNet.Value * 0.35f - distance;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        target = pickup.transform.position;
                    }
                }
            }

            Vector2 desired = nearestDowned < 1.12f ? Vector2.zero : (target - position) * 0.32f;
            for (int i = 0; i < Enemy.All.Count; i++)
            {
                Enemy enemy = Enemy.All[i];
                if (enemy == null || !enemy.IsSpawned || enemy.Health.Value <= 0f) continue;
                Vector2 away = position - (Vector2)enemy.transform.position;
                float distance = away.magnitude;
                float dangerRadius = enemy.Kind == EnemyKind.Boss ? 4.2f : enemy.Kind == EnemyKind.Spitter ? 2.2f : 3.1f;
                if (distance > 0.02f && distance < dangerRadius)
                {
                    float rescueScale = nearestDowned < 4f ? 0.28f : nearestDowned < float.MaxValue ? 0.55f : 1f;
                    desired += away / distance * (dangerRadius - distance) * 1.8f * rescueScale;
                }
            }
            for (int i = 0; i < Projectile.All.Count; i++)
            {
                Projectile projectile = Projectile.All[i];
                if (projectile == null || !projectile.IsSpawned || projectile.TeamNet.Value != 1) continue;
                Vector2 direction = projectile.DirectionNet.Value.normalized;
                Vector2 relative = position - (Vector2)projectile.transform.position;
                float along = Vector2.Dot(relative, direction);
                if (along < -0.45f || along > 4.8f) continue;
                Vector2 perpendicular = relative - direction * along;
                float distance = perpendicular.magnitude;
                if (distance < 1.35f)
                {
                    Vector2 escape = distance > 0.02f ? perpendicular / distance : Vector2.Perpendicular(direction);
                    desired += escape * (1.35f - distance) * 5.2f;
                }
            }
            if (GameDirector.Instance != null)
            {
                for (int i = 0; i < GameDirector.HazardCenters.Length; i++)
                {
                    Vector2 away = position - GameDirector.HazardCenters[i];
                    float distance = away.magnitude;
                    if (distance > 0.02f && distance < 3.1f) desired += away / distance * (3.1f - distance) * 2.4f;
                }
            }
            return desired.sqrMagnitude > 0.02f ? desired.normalized : Vector2.zero;
        }

        private void TickBotActions()
        {
            botActionTimer -= Time.deltaTime;
            if (botActionTimer > 0f || GameDirector.Instance == null || GameDirector.Instance.CurrentPhase != RunPhase.Intermission) return;
            if (GameDirector.Instance.CurrentWave == 0)
            {
                int weapon = (int)(OwnerClientId % (ulong)Balance.Weapons.Length);
                if (WeaponIndex != weapon) ChooseWeaponServerRpc(weapon);
            }
            if (Offer0.Value >= 0)
            {
                int bestSlot = 0;
                int bestPriority = -1;
                int[] offers = { Offer0.Value, Offer1.Value, Offer2.Value };
                for (int i = 0; i < offers.Length; i++)
                {
                    int priority = BotUpgradePriority(offers[i]);
                    if (priority > bestPriority)
                    {
                        bestPriority = priority;
                        bestSlot = i;
                    }
                }
                ChooseUpgradeServerRpc(bestSlot);
            }
            botActionTimer = 0.65f;
        }

        private static int BotUpgradePriority(int id)
        {
            switch ((UpgradeId)id)
            {
                case UpgradeId.Multishot: return 124;
                case UpgradeId.Damage: return 122;
                case UpgradeId.FireRate: return 120;
                case UpgradeId.EliteHunter: return 114;
                case UpgradeId.Pierce: return 112;
                case UpgradeId.MaxHealth: return 110;
                case UpgradeId.Regeneration: return 108;
                case UpgradeId.Armor: return 105;
                case UpgradeId.FieldMedic: return 102;
                case UpgradeId.MoveSpeed: return 100;
                case UpgradeId.Crit: return 96;
                case UpgradeId.Range: return 94;
                case UpgradeId.Magnet: return 90;
                case UpgradeId.Scavenger: return 70;
                case UpgradeId.Adrenaline: return 66;
                case UpgradeId.ProjectileSpeed: return 60;
                default: return 0;
            }
        }
    }
}
