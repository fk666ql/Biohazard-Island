using NUnit.Framework;
using UnityEngine;

namespace BiohazardIsland.Editor
{
    /// <summary>覆盖成长、伤害、同步打包、触控布局和资源字体的纯规则回归测试。</summary>
    public sealed class BalanceTests
    {
        [Test]
        public void XpRequirementIncreasesWithLevel()
        {
            Assert.Less(Balance.XpForLevel(1), Balance.XpForLevel(2));
            Assert.Less(Balance.XpForLevel(5), Balance.XpForLevel(10));
        }

        [Test]
        public void UpgradeChoicesAreUniqueAndInsideCatalog()
        {
            int[] stacks = new int[Balance.Upgrades.Length];
            int[] choices = Balance.RollChoices(new System.Random(42), stacks);
            Assert.AreEqual(3, choices.Length);
            Assert.AreEqual(choices.Length, new System.Collections.Generic.HashSet<int>(choices).Count);
            foreach (int choice in choices)
            {
                Assert.GreaterOrEqual(choice, 0);
                Assert.Less(choice, Balance.Upgrades.Length);
            }
        }

        [Test]
        public void MaxedUpgradesAreNotOffered()
        {
            int[] stacks = new int[Balance.Upgrades.Length];
            for (int i = 0; i < stacks.Length; i++) stacks[i] = Balance.Upgrades[i].MaxStacks;
            Assert.AreEqual(0, Balance.RollChoices(new System.Random(7), stacks).Length);
        }

        [Test]
        public void EnemyHealthScalesWithWaveAndCrew()
        {
            float baseline = Balance.EnemyHealth(EnemyKind.Shambler, 1, 1);
            Assert.Greater(Balance.EnemyHealth(EnemyKind.Shambler, 5, 1), baseline);
            Assert.Greater(Balance.EnemyHealth(EnemyKind.Shambler, 5, 4), Balance.EnemyHealth(EnemyKind.Shambler, 5, 1));
            Assert.Greater(Balance.EnemyHealth(EnemyKind.Boss, 10, 1), Balance.EnemyHealth(EnemyKind.Boss, 5, 1));
        }

        [Test]
        public void SpawnIntervalHasSafeFloor()
        {
            Assert.GreaterOrEqual(Balance.SpawnInterval(100, 4), 0.15f);
            Assert.Less(Balance.SpawnInterval(10, 4), Balance.SpawnInterval(1, 1));
            Assert.Greater(Balance.SpawnInterval(10, 4), Balance.SpawnInterval(9, 4), "The boss wave must not also have the highest trash-mob spawn pressure.");
        }

        [Test]
        public void ArenaClampKeepsActorsInsidePlayableBounds()
        {
            Vector2 clamped = Balance.ClampToArena(new Vector2(100f, -100f));
            Assert.LessOrEqual(clamped.x, Balance.ArenaHalfExtents.x);
            Assert.GreaterOrEqual(clamped.y, -Balance.ArenaHalfExtents.y);
        }
        [Test]
        public void WeaponCatalogIsCompleteAndValid()
        {
            Assert.GreaterOrEqual(Balance.Weapons.Length, 3);
            var names = new System.Collections.Generic.HashSet<string>();
            foreach (WeaponDefinition weapon in Balance.Weapons)
            {
                Assert.IsTrue(names.Add(weapon.Name), "Weapon names must be unique.");
                Assert.Greater(weapon.DamageScale, 0f);
                Assert.Greater(weapon.IntervalScale, 0f);
                Assert.Greater(weapon.RangeScale, 0f);
                Assert.Greater(weapon.VelocityScale, 0f);
                Assert.GreaterOrEqual(weapon.ProjectileBonus, 0);
                Assert.GreaterOrEqual(weapon.PierceBonus, 0);
            }
        }

        [Test]
        public void DefaultWeaponMatchesLegacyNumbers()
        {
            Assert.AreEqual(14f, Balance.WeaponDamage((int)WeaponId.Rifle, 0), 0.0001f);
            Assert.AreEqual(0.55f, Balance.WeaponInterval((int)WeaponId.Rifle, 0), 0.0001f);
            Assert.AreEqual(8.5f, Balance.WeaponRange((int)WeaponId.Rifle, 0), 0.0001f);
            Assert.AreEqual(13f, Balance.WeaponVelocity((int)WeaponId.Rifle, 0), 0.0001f);
            Assert.AreEqual(1, Balance.WeaponProjectileCount((int)WeaponId.Rifle, 0));
            Assert.AreEqual(0, Balance.WeaponPierce((int)WeaponId.Rifle, 0));
        }

        [Test]
        public void WeaponVariantsTradePowerForRole()
        {
            Assert.Greater(Balance.WeaponProjectileCount((int)WeaponId.Scattergun, 0), Balance.WeaponProjectileCount((int)WeaponId.Rifle, 0));
            Assert.Less(Balance.WeaponRange((int)WeaponId.Scattergun, 0), Balance.WeaponRange((int)WeaponId.Rifle, 0));
            Assert.Greater(Balance.WeaponDamage((int)WeaponId.Lancer, 0), Balance.WeaponDamage((int)WeaponId.Rifle, 0));
            Assert.Greater(Balance.WeaponRange((int)WeaponId.Lancer, 0), Balance.WeaponRange((int)WeaponId.Rifle, 0));
            Assert.Greater(Balance.WeaponPierce((int)WeaponId.Lancer, 0), Balance.WeaponPierce((int)WeaponId.Rifle, 0));
        }

        [Test]
        public void WeaponStatsStillScaleWithUpgrades()
        {
            Assert.Greater(Balance.WeaponDamage((int)WeaponId.Lancer, 3), Balance.WeaponDamage((int)WeaponId.Lancer, 0));
            Assert.Less(Balance.WeaponInterval((int)WeaponId.Scattergun, 3), Balance.WeaponInterval((int)WeaponId.Scattergun, 0));
            Assert.AreEqual(5, Balance.WeaponProjectileCount((int)WeaponId.Scattergun, 1));
        }

        [Test]
        public void InvalidWeaponFallsBackToRifle()
        {
            Assert.AreEqual(WeaponId.Rifle, Balance.Weapon(-5).Id);
            Assert.AreEqual(WeaponId.Rifle, Balance.Weapon(99).Id);
        }

        [Test]
        public void WeaponVisualProfilesAreDistinct()
        {
            var tints = new System.Collections.Generic.HashSet<string>();
            var sounds = new System.Collections.Generic.HashSet<string>();
            var sprites = new System.Collections.Generic.HashSet<int>();
            foreach (WeaponDefinition weapon in Balance.Weapons)
            {
                Assert.Greater(weapon.ProjectileTint.a, 0);
                Assert.Greater(weapon.ProjectileScale, 0.3f);
                Assert.LessOrEqual(weapon.ProjectileScale, 2f);
                Assert.IsFalse(string.IsNullOrEmpty(weapon.ShotSound));
                tints.Add(weapon.ProjectileTint.r + "," + weapon.ProjectileTint.g + "," + weapon.ProjectileTint.b);
                sounds.Add(weapon.ShotSound);

                Sprite sprite = ArtFactory.Projectile(0, (int)weapon.Id);
                Assert.IsNotNull(sprite, "Player projectile sprite must exist for " + weapon.Name);
                Assert.AreSame(sprite, ArtFactory.Projectile(0, (int)weapon.Id), "Projectile sprites should be cached.");
                sprites.Add(sprite.GetInstanceID());
            }
            Assert.AreEqual(Balance.Weapons.Length, tints.Count, "Each weapon needs its own projectile tint.");
            Assert.AreEqual(Balance.Weapons.Length, sounds.Count, "Each weapon needs its own shot sound.");
            Assert.AreEqual(Balance.Weapons.Length, sprites.Count, "Each weapon needs its own projectile silhouette.");
        }

        [Test]
        public void ProjectileScaleFollowsWeaponRole()
        {
            Assert.Less(Balance.Weapon((int)WeaponId.Scattergun).ProjectileScale, Balance.Weapon((int)WeaponId.Rifle).ProjectileScale);
            Assert.Greater(Balance.Weapon((int)WeaponId.Lancer).ProjectileScale, Balance.Weapon((int)WeaponId.Rifle).ProjectileScale);
            Assert.AreEqual(Balance.Weapon((int)WeaponId.Rifle).ProjectileTint, Balance.WeaponTint((int)WeaponId.Rifle));
        }

        [Test]
        public void EnemyProjectilesIgnoreWeaponProfile()
        {
            Sprite enemy = ArtFactory.Projectile(1, 0);
            Assert.IsNotNull(enemy);
            Assert.AreSame(enemy, ArtFactory.Projectile(1, (int)WeaponId.Lancer));
            Assert.AreNotSame(ArtFactory.Projectile(0, (int)WeaponId.Rifle), enemy);
        }

        [Test]
        public void WeaponFalloffMatchesRole()
        {
            float rifleRange = Balance.WeaponRange((int)WeaponId.Rifle, 0);
            float scatterRange = Balance.WeaponRange((int)WeaponId.Scattergun, 0);
            float lancerRange = Balance.WeaponRange((int)WeaponId.Lancer, 0);

            // 步枪：任何距离都是 1 倍（默认武器数值不变）
            Assert.AreEqual(1f, Balance.WeaponDamageScaleAtDistance((int)WeaponId.Rifle, 0.5f, rifleRange), 0.0001f);
            Assert.AreEqual(1f, Balance.WeaponDamageScaleAtDistance((int)WeaponId.Rifle, rifleRange, rifleRange), 0.0001f);

            // 霰弹枪：贴脸 1 倍，射程边缘等于 FarScale，且中距严格介于两者之间
            float close = Balance.WeaponDamageScaleAtDistance((int)WeaponId.Scattergun, 0.5f, scatterRange);
            float mid = Balance.WeaponDamageScaleAtDistance((int)WeaponId.Scattergun, scatterRange * 0.5f, scatterRange);
            float far = Balance.WeaponDamageScaleAtDistance((int)WeaponId.Scattergun, scatterRange, scatterRange);
            Assert.AreEqual(1f, close, 0.0001f);
            Assert.AreEqual(Balance.Weapon((int)WeaponId.Scattergun).FarScale, far, 0.0001f);
            Assert.Less(far, 0.6f);
            Assert.Greater(mid, far);
            Assert.Less(mid, close);

            // 磁轨长枪：贴脸为 NearScale，中远距离恢复 1 倍
            Assert.AreEqual(Balance.Weapon((int)WeaponId.Lancer).NearScale,
                Balance.WeaponDamageScaleAtDistance((int)WeaponId.Lancer, 0f, lancerRange), 0.0001f);
            Assert.AreEqual(1f, Balance.WeaponDamageScaleAtDistance((int)WeaponId.Lancer, lancerRange, lancerRange), 0.0001f);

            // 所有倍率都落在 (0, 1] 内，不会出现零伤害或增伤
            foreach (WeaponDefinition weapon in Balance.Weapons)
            {
                for (float d = 0f; d <= 12f; d += 0.5f)
                {
                    float scale = Balance.WeaponDamageScaleAtDistance((int)weapon.Id, d, 8.5f);
                    Assert.Greater(scale, 0f);
                    Assert.LessOrEqual(scale, 1f + 0.0001f);
                }
            }
        }

        [Test]
        public void ShotgunBeatsRifleUpCloseButLosesAtRange()
        {
            float rifleDps = Balance.WeaponDamage((int)WeaponId.Rifle, 0) / Balance.WeaponInterval((int)WeaponId.Rifle, 0);
            float scatterRange = Balance.WeaponRange((int)WeaponId.Scattergun, 0);
            float pellets = Balance.WeaponProjectileCount((int)WeaponId.Scattergun, 0);
            float interval = Balance.WeaponInterval((int)WeaponId.Scattergun, 0);

            float closeDps = pellets * Balance.WeaponDamageAtDistance((int)WeaponId.Scattergun, 0, 0.5f, scatterRange) / interval;
            float farDps = pellets * Balance.WeaponDamageAtDistance((int)WeaponId.Scattergun, 0, scatterRange, scatterRange) / interval;

            Assert.Greater(closeDps, rifleDps * 1.2f, "Shotgun should out-DPS the rifle when every pellet lands.");
            Assert.Less(farDps, rifleDps * 0.6f, "Shotgun should clearly lose to the rifle at max range.");
        }

        [Test]
        public void UpgradeCatalogHasRarityAndDistinctIcons()
        {
            // 层数打包是 4 bit / 项，目录最多 16 项、每项上限 15 层
            Assert.LessOrEqual(Balance.Upgrades.Length, 16, "Packed stack bits only support 16 upgrades.");
            Assert.AreEqual(15, Balance.MaxPackedStacks);

            var rarityColors = new System.Collections.Generic.HashSet<string>();
            var rarityLabels = new System.Collections.Generic.HashSet<string>();
            foreach (UpgradeRarity rarity in System.Enum.GetValues(typeof(UpgradeRarity)))
            {
                Color32 color = Balance.RarityColor(rarity);
                Assert.Greater(color.a, 0);
                rarityColors.Add(color.r + "," + color.g + "," + color.b);
                Assert.IsFalse(string.IsNullOrEmpty(Balance.RarityLabel(rarity)));
                rarityLabels.Add(Balance.RarityLabel(rarity));
            }
            int tierCount = System.Enum.GetValues(typeof(UpgradeRarity)).Length;
            Assert.AreEqual(tierCount, rarityColors.Count, "Each rarity needs its own color.");
            Assert.AreEqual(tierCount, rarityLabels.Count, "Each rarity needs its own label.");

            var icons = new System.Collections.Generic.HashSet<int>();
            var usedTiers = new System.Collections.Generic.HashSet<UpgradeRarity>();
            foreach (UpgradeDefinition upgrade in Balance.Upgrades)
            {
                Assert.LessOrEqual(upgrade.MaxStacks, Balance.MaxPackedStacks, "Max stacks must fit in the packed NetworkVariable: " + upgrade.Name);
                Assert.IsTrue(System.Enum.IsDefined(typeof(UpgradeRarity), upgrade.Rarity), "Undefined rarity on " + upgrade.Name);
                // 稀有度按叠加上限分级：越稀有上限越少，仅作卡面辨识，不影响抽取
                if (upgrade.Rarity == UpgradeRarity.Epic) Assert.LessOrEqual(upgrade.MaxStacks, 4, upgrade.Name);
                if (upgrade.Rarity == UpgradeRarity.Rare) Assert.LessOrEqual(upgrade.MaxStacks, 5, upgrade.Name);
                if (upgrade.Rarity == UpgradeRarity.Common) Assert.GreaterOrEqual(upgrade.MaxStacks, 5, upgrade.Name);
                usedTiers.Add(upgrade.Rarity);

                Sprite icon = ArtFactory.UpgradeIcon(upgrade.Id);
                Assert.IsNotNull(icon, "Upgrade icon must exist for " + upgrade.Name);
                Assert.AreSame(icon, ArtFactory.UpgradeIcon(upgrade.Id), "Upgrade icons should be cached.");
                Assert.AreEqual(32, icon.texture.width);
                Assert.AreEqual(32, icon.texture.height);
                icons.Add(icon.GetInstanceID());
            }
            Assert.AreEqual(Balance.Upgrades.Length, icons.Count, "Each upgrade needs its own icon.");
            Assert.GreaterOrEqual(usedTiers.Count, 2, "Catalog should use more than one rarity tier.");
        }

        [Test]
        public void PlayerFacingCatalogUsesSimplifiedChinese()
        {
            foreach (WeaponDefinition weapon in Balance.Weapons)
            {
                Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(weapon.Name, "[\u4e00-\u9fff]"), "Weapon name is not Chinese: " + weapon.Name);
                Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(weapon.Description, "[\u4e00-\u9fff]"), "Weapon description is not Chinese: " + weapon.Description);
            }
            foreach (UpgradeDefinition upgrade in Balance.Upgrades)
            {
                Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(upgrade.Name, "[\u4e00-\u9fff]"), "Upgrade name is not Chinese: " + upgrade.Name);
                Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(upgrade.Description, "[\u4e00-\u9fff]"), "Upgrade description is not Chinese: " + upgrade.Description);
            }
        }

        [Test]
        public void PhaseAndRarityLabelsUseSimplifiedChinese()
        {
            foreach (RunPhase phase in System.Enum.GetValues(typeof(RunPhase)))
            {
                string label = Balance.PhaseLabel(phase);
                Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(label, "[\u4e00-\u9fff]"), "Phase label is not Chinese: " + label);
                Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(label, "[A-Za-z]"), "Phase label still contains English: " + label);
            }
            foreach (UpgradeRarity rarity in System.Enum.GetValues(typeof(UpgradeRarity)))
            {
                string label = Balance.RarityLabel(rarity);
                Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(label, "[\u4e00-\u9fff]"), "Rarity label is not Chinese: " + label);
                Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(label, "[A-Za-z]"), "Rarity label still contains English: " + label);
            }
        }

        [Test]
        public void NewUpgradeMechanicsAreBoundedAndRoleSpecific()
        {
            Assert.AreEqual(16, Balance.Upgrades.Length);
            Assert.AreEqual(1f, Balance.EliteDamageMultiplier(5, EnemyKind.Shambler));
            Assert.Greater(Balance.EliteDamageMultiplier(2, EnemyKind.Boss), Balance.EliteDamageMultiplier(1, EnemyKind.Boss));
            Assert.AreEqual(4, Balance.SamplesPerKill(3));
            Assert.AreEqual(4, Balance.SamplesPerKill(99), "Sample bonus must clamp to the upgrade cap.");
            Assert.Greater(Balance.HealingMultiplier(2), Balance.HealingMultiplier(1));
            Assert.AreEqual(Balance.HealingMultiplier(3), Balance.ReviveSpeedMultiplier(3));
            Assert.AreEqual(1f, Balance.AdrenalineIntervalMultiplier(4, 1f));
            Assert.Less(Balance.AdrenalineIntervalMultiplier(4, 0.2f), Balance.AdrenalineIntervalMultiplier(4, 0.8f));
            Assert.GreaterOrEqual(Balance.AdrenalineIntervalMultiplier(99, 0f), 0.68f);
        }

        [Test]
        public void PackedStacksRoundTripAndClamp()
        {
            var stacks = new int[Balance.Upgrades.Length];
            for (int i = 0; i < stacks.Length; i++)
            {
                stacks[i] = (i * 5) % (Balance.MaxPackedStacks + 1);
            }
            long packed = Balance.PackStacks(stacks);
            // 16 项 × 4 bit 会完整使用 long 的 64 位；符号位也作为第 16 项的数据位，负数值是合法位容器。
            Assert.AreEqual(stacks[15], Balance.UnpackStack(packed, 15), "The sixteenth upgrade must survive the sign bit round trip.");
            for (int i = 0; i < stacks.Length; i++)
            {
                Assert.AreEqual(stacks[i], Balance.UnpackStack(packed, i));
            }

            // 超出 4 bit 的层数钳制到上限，而不是溢出到相邻升级
            var overflow = new int[Balance.Upgrades.Length];
            overflow[0] = 99;
            long clamped = Balance.PackStacks(overflow);
            Assert.AreEqual(Balance.MaxPackedStacks, Balance.UnpackStack(clamped, 0));
            Assert.AreEqual(0, Balance.UnpackStack(clamped, 1));

            // 缺省 / 非法输入：null 与短数组视为 0，非法序号回 0
            Assert.AreEqual(0L, Balance.PackStacks(null));
            Assert.AreEqual(0, Balance.UnpackStack(Balance.PackStacks(new[] { 3 }), 1));
            Assert.AreEqual(3, Balance.UnpackStack(Balance.PackStacks(new[] { 3 }), 0));
            Assert.AreEqual(0, Balance.UnpackStack(packed, -1));
            Assert.AreEqual(0, Balance.UnpackStack(packed, Balance.Upgrades.Length));
        }
        [Test]
        public void DeviceLayoutHandlesLandscapePortraitAndTablets()
        {
            Assert.AreEqual(1f, DeviceLayout.CanvasMatch(1920, 1080));
            Assert.AreEqual(0f, DeviceLayout.CanvasMatch(1080, 1920));
            Assert.IsTrue(DeviceLayout.CompactMenu(1024, 768));
            Assert.IsFalse(DeviceLayout.CompactMenu(1920, 1080));
            Assert.IsFalse(DeviceLayout.CompactMenu(2560, 1080));
        }

        [Test]
        public void TouchStickNormalizationIsStableAndBounded()
        {
            Assert.AreEqual(Vector2.zero, DeviceLayout.NormalizeStick(new Vector2(50f, 0f), 0f));
            Assert.AreEqual(new Vector2(0.5f, 0f), DeviceLayout.NormalizeStick(new Vector2(50f, 0f), 100f));
            Assert.AreEqual(1f, DeviceLayout.NormalizeStick(new Vector2(200f, 200f), 100f).magnitude, 0.0001f);
        }

        [Test]
        public void TouchControlsHaveDistinctCachedPixelArt()
        {
            Assert.NotNull(ArtFactory.JoystickBase);
            Assert.NotNull(ArtFactory.JoystickKnob);
            Assert.AreNotSame(ArtFactory.JoystickBase, ArtFactory.JoystickKnob);
            Assert.AreSame(ArtFactory.JoystickBase, ArtFactory.JoystickBase);
            Assert.AreEqual(128, ArtFactory.JoystickBase.texture.width);
            Assert.AreEqual(FilterMode.Point, ArtFactory.JoystickKnob.texture.filterMode);
        }
        [Test]
        public void BossHasAutoTargetPriorityOverTrashMobs()
        {
            Assert.Greater(Balance.AutoTargetPriority(EnemyKind.Boss), Balance.AutoTargetPriority(EnemyKind.Shambler));
            Assert.AreEqual(Balance.AutoTargetPriority(EnemyKind.Runner), Balance.AutoTargetPriority(EnemyKind.Brute));
        }

        [Test]
        public void CoopXpShareIsRoundedUpWithoutChangingCollectorAmount()
        {
            Assert.AreEqual(1, Balance.CoopSharedXp(1));
            Assert.AreEqual(1, Balance.CoopSharedXp(2));
            Assert.AreEqual(2, Balance.CoopSharedXp(4));
            Assert.AreEqual(4, Balance.CoopSharedXp(10));
            Assert.AreEqual(0, Balance.CoopSharedXp(0));
        }

        [Test]
        public void BundledFontCoversGameChineseAndLatin()
        {
            Font bundled = Resources.Load<Font>("Fonts/MaokenHeavyLabourerSC");
            Assert.NotNull(bundled, "The cross-platform UI font must be included as a runtime resource.");
            Assert.IsTrue(bundled.HasCharacter('生'));
            Assert.IsTrue(bundled.HasCharacter('零'));
            Assert.IsTrue(bundled.HasCharacter('感'));
            Assert.IsTrue(bundled.HasCharacter('A'));
            Assert.IsTrue(bundled.HasCharacter('0'));
        }
    }
}
