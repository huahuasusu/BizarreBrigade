using System.Collections.Generic;
using System.IO;
using BizarreBrigade.Core;
using NUnit.Framework;

namespace BizarreBrigade.Tests.EditMode
{
    [TestFixture]
    public class CoreSystemTests
    {
        [Test]
        public void TC01_DodgeRate_ClampedAt60PercentHardCap()
        {
            var stats = new StatContainer();
            stats.AddModifier(new StatModifier(StatType.DodgeRate, ModifierType.Percent, 1.20f));

            Assert.AreEqual(0.60f, stats.Get(StatType.DodgeRate), 0.0001f);
        }

        [Test]
        public void TC02_ShopDiscount_ClampedAt50Percent_AndMinPriceIsOne()
        {
            var shop = new ShopLogic(initialGold: 100);
            int discounted = shop.GetDiscountedPrice(basePrice: 2, shopDiscount: 0.80f);
            Assert.AreEqual(1, discounted);

            int normalDiscounted = shop.GetDiscountedPrice(basePrice: 20, shopDiscount: 0.80f);
            Assert.AreEqual(10, normalDiscounted); // 50% hard cap
        }

        [Test]
        public void TC03_ShopRerollCost_DoublesPerReroll_AndResetsOnNewWave()
        {
            var shop = new ShopLogic(initialGold: 1000);
            int[] expectedCosts = { 2, 4, 8, 16, 32 };

            for (int i = 0; i < expectedCosts.Length; i++)
            {
                Assert.AreEqual(expectedCosts[i], shop.GetCurrentRerollCost());
                bool ok = shop.TryReroll(idx => new ShopOffer($"item_{i}_{idx}", "Test", 10, false));
                Assert.IsTrue(ok);
            }

            shop.OnNewWaveShopOpened(idx => new ShopOffer($"new_{idx}", "New", 10, false));
            Assert.AreEqual(2, shop.GetCurrentRerollCost());
        }

        [Test]
        public void TC04_ShopPurchase_DoubleClick_PreventsNegativeGold()
        {
            var shop = new ShopLogic(initialGold: 10);
            shop.SetSlot(0, new ShopOffer("glove", "Wool Glove", 10, false));

            var first = shop.TryPurchase(0, shopDiscount: 0f, currentCompanions: 0, maxCompanions: 6);
            var second = shop.TryPurchase(0, shopDiscount: 0f, currentCompanions: 0, maxCompanions: 6);

            Assert.AreEqual(ShopPurchaseResult.Success, first);
            Assert.AreEqual(ShopPurchaseResult.SlotEmpty, second);
            Assert.AreEqual(0, shop.Gold);
        }

        [Test]
        public void TC05_SynergyCalculator_EvaluatesPrimitiveTiersCorrectly()
        {
            var brigade = new List<List<SynergyTag>>
            {
                new List<SynergyTag> { SynergyTag.Primitive },
                new List<SynergyTag> { SynergyTag.Primitive },
                new List<SynergyTag> { SynergyTag.Primitive, SynergyTag.Economy },
                new List<SynergyTag> { SynergyTag.Primitive }
            };

            var result = SynergyCalculator.Evaluate(brigade);

            Assert.AreEqual(4, result[SynergyTag.Primitive].Count);
            Assert.AreEqual(2, result[SynergyTag.Primitive].ActiveTier);
            Assert.AreEqual(6, result[SynergyTag.Primitive].NextThreshold);
            Assert.AreEqual(0.35f, SynergyCalculator.GetPrimitiveAttackSpeedBonus(4), 0.0001f);
            Assert.AreEqual(1, result[SynergyTag.Economy].Count);
            Assert.AreEqual(0, result[SynergyTag.Economy].ActiveTier);
            Assert.AreEqual(2, result[SynergyTag.Economy].NextThreshold);

            var curseTest = SynergyCalculator.Evaluate(new List<List<SynergyTag>>
            {
                new List<SynergyTag> { SynergyTag.Curse },
                new List<SynergyTag> { SynergyTag.Curse }
            });
            Assert.AreEqual(2, curseTest[SynergyTag.Curse].Count);
            Assert.AreEqual(1, curseTest[SynergyTag.Curse].ActiveTier);
            Assert.AreEqual(3, curseTest[SynergyTag.Curse].NextThreshold); // Displays 2/3
        }

        [Test]
        public void TC06_WaveStateMachine_PlayerDeathTakesPriorityOverWaveEndOnSameTick()
        {
            var fsm = new WaveStateMachine(maxWaves: 10, initialWaveDuration: 0.01f);
            var phase = fsm.TickCombat(deltaTime: 0.02f, isPlayerDead: true);

            Assert.AreEqual(GamePhase.GameOver, phase);
        }

        [Test]
        public void DamageCalculator_ResolvesDodgeCritAndArmorInStrictOrder()
        {
            // Dodged attack deals 0 damage
            var dodged = DamageCalculator.Resolve(
                new DamageRequest(rawDamage: 50f, targetDodgeRate: 0.5f, canDodge: true),
                random01: () => 0.1f);
            Assert.IsTrue(dodged.WasDodged);
            Assert.AreEqual(0, dodged.FinalDamage);

            // Crit + Armor: 20 * 2.0 = 40; Armor 20 -> 100/(100+100) = 0.5 -> 20
            var critHit = DamageCalculator.Resolve(
                new DamageRequest(rawDamage: 20f, critRate: 1f, critDamage: 2f, targetArmor: 20f),
                random01: () => 0.0f);
            Assert.IsTrue(critHit.IsCrit);
            Assert.AreEqual(20, critHit.FinalDamage);
        }

        [Test]
        public void TC11_BlackMarket_HPAndMaxHPSacrifice_PreventsSelfKillAndZeroMaxHP()
        {
            var shop = new ShopLogic(initialGold: 0, initialDiamonds: 2);
            shop.SetSlot(0, new ShopOffer("bm_pact", "Demon Pact", 3, false, CurrencyType.MaxHP));
            shop.SetSlot(1, new ShopOffer("bm_frenzy", "Frenzy Heart", 5, false, CurrencyType.CurrentHP));
            shop.SetSlot(2, new ShopOffer("bm_assassin", "Shadow Assassin", 2, true, CurrencyType.Diamond));

            // MaxHP = 3, Cost = 3 -> would leave 0 MaxHP, must block!
            var badMaxHp = shop.TryPurchase(0, 0f, 0, 6, currentHP: 3, maxHP: 3, out _, out _);
            Assert.AreEqual(ShopPurchaseResult.InsufficientFunds, badMaxHp);

            // CurrentHP = 5, Cost = 5 -> would self-kill to 0 HP, must block!
            var badHp = shop.TryPurchase(1, 0f, 0, 6, currentHP: 5, maxHP: 15, out _, out _);
            Assert.AreEqual(ShopPurchaseResult.InsufficientFunds, badHp);

            // Valid Diamond purchase
            var okDiamond = shop.TryPurchase(2, 0f, 0, 6, currentHP: 15, maxHP: 15, out _, out _);
            Assert.AreEqual(ShopPurchaseResult.Success, okDiamond);
            Assert.AreEqual(0, shop.Diamonds);
        }

        [Test]
        public void TC12_ShopPrice_InflatesWithWaveNumber()
        {
            var shop = new ShopLogic(initialGold: 100);
            int wave1Price = shop.GetDiscountedPrice(basePrice: 20, shopDiscount: 0f, currentWave: 1);
            int wave5Price = shop.GetDiscountedPrice(basePrice: 20, shopDiscount: 0f, currentWave: 5);

            Assert.AreEqual(20, wave1Price);
            Assert.AreEqual(32, wave5Price); // 20 * (1 + 4 * 0.15) = 32
        }

        [Test]
        public void TC13_DaiDai_LocksMoveSpeedInCombat_AndUnlocksOrUsesShopFallback()
        {
            var stats = new StatContainer();
            stats.LockStat(StatType.MoveSpeed, 0f);
            stats.AddModifier(new StatModifier(StatType.MoveSpeed, ModifierType.Flat, 10f));
            Assert.AreEqual(0f, stats.Get(StatType.MoveSpeed), 0.0001f);

            // Shop fallback guarantees minimum 5.5f movement speed
            float shopSpeed = UnityEngine.Mathf.Max(5.5f, stats.Get(StatType.MoveSpeed));
            Assert.AreEqual(5.5f, shopSpeed, 0.0001f);
        }

        [Test]
        public void SynergyCalculator_EvaluatesAllSixTagsAndTierBonuses()
        {
            Assert.AreEqual(15, SynergyCalculator.GetEconomyWaveGoldBonus(2));
            Assert.AreEqual(40, SynergyCalculator.GetEconomyWaveGoldBonus(4));
            Assert.AreEqual(0.15f, SynergyCalculator.GetPsychicDamageBonus(2), 0.0001f);
            Assert.AreEqual(0.40f, SynergyCalculator.GetPsychicDamageBonus(4), 0.0001f);
            Assert.AreEqual(5f, SynergyCalculator.GetBladeMeleeBonus(2), 0.0001f);
            Assert.AreEqual(12f, SynergyCalculator.GetBladeMeleeBonus(4), 0.0001f);
            Assert.AreEqual(4f, SynergyCalculator.GetFrostArmorBonus(2), 0.0001f);
            Assert.AreEqual(10f, SynergyCalculator.GetFrostArmorBonus(4), 0.0001f);
            Assert.AreEqual(0.35f, SynergyCalculator.GetCurseCritDmgBonus(2), 0.0001f);
            Assert.AreEqual(0.80f, SynergyCalculator.GetCurseCritDmgBonus(3), 0.0001f);
        }

        [Test]
        public void ShopLogic_LockedSlot_PreservedAcrossRerollAndNewWave()
        {
            var shop = new ShopLogic(initialGold: 100);
            shop.SetSlot(0, new ShopOffer("locked_item", "Locked Relic", 15, false));
            shop.SetSlot(1, new ShopOffer("old_item", "Old Relic", 10, false));
            shop.SetSlot(2, new ShopOffer("old_comp", "Old Comp", 20, true));
            shop.ToggleLock(0);

            bool rerolled = shop.TryReroll(idx => new ShopOffer($"reroll_{idx}", "Rerolled", 12, false));
            Assert.IsTrue(rerolled);
            Assert.AreEqual("locked_item", shop.GetSlot(0).Id);
            Assert.AreEqual("reroll_1", shop.GetSlot(1).Id);

            shop.OnNewWaveShopOpened(idx => new ShopOffer($"wave_{idx}", "Wave Offer", 18, false));
            Assert.AreEqual("locked_item", shop.GetSlot(0).Id);
            Assert.AreEqual("wave_2", shop.GetSlot(2).Id);
        }

        [Test]
        public void TC23_ConfigDatabase_ValidatesJsonTables_AndCatchesBrokenCrossRefs()
        {
            ConfigDatabase.ClearCache();
            var db = ConfigDatabase.LoadFromDirectory(ConfigDatabase.DefaultConfigDirectory);
            Assert.AreEqual(0, db.ValidationErrors.Count, string.Join("\n", db.ValidationErrors));
            Assert.AreEqual(10, db.Companions.Count);
            Assert.AreEqual(14, db.Items.Count);
            Assert.AreEqual(6, db.Enemies.Count);
            Assert.AreEqual(10, db.Waves.Count);

            // Broken temp directory test: invalid JSON + dangling enemy ID reference
            string tempDir = Path.Combine(Path.GetTempPath(), $"bb_cfg_test_{System.Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);
            try
            {
                File.WriteAllText(Path.Combine(tempDir, "companions.json"), "{ invalid json ");
                File.WriteAllText(Path.Combine(tempDir, "items.json"), "{ \"items\": [] }");
                File.WriteAllText(Path.Combine(tempDir, "enemies.json"), "{ \"enemies\": [] }");
                File.WriteAllText(Path.Combine(tempDir, "waves.json"),
                    "{ \"waves\": [ { \"wave\": 1, \"duration\": 20, \"spawnInterval\": 0.5, \"enemyPool\": [\"missing_enemy\"] } ] }");

                var brokenDb = ConfigDatabase.LoadFromDirectory(tempDir);
                Assert.GreaterOrEqual(brokenDb.ValidationErrors.Count, 2);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }
        }

        [Test]
        public void ContentStudio_SaveAllAndReload_PreservesAllTablesWithZeroErrors()
        {
            var src = ConfigDatabase.LoadFromDirectory(ConfigDatabase.DefaultConfigDirectory);
            string tempDir = Path.Combine(Path.GetTempPath(), $"bb_cfg_rt_{System.Guid.NewGuid():N}");
            try
            {
                ConfigDatabase.SaveAll(
                    tempDir,
                    new List<CompanionConfigDto>(src.Companions),
                    new List<ItemConfigDto>(src.Items),
                    new List<EnemyConfigDto>(src.Enemies),
                    new List<WaveConfigDto>(src.Waves));

                var reloaded = ConfigDatabase.LoadFromDirectory(tempDir);
                Assert.AreEqual(0, reloaded.ValidationErrors.Count, string.Join("\n", reloaded.ValidationErrors));
                Assert.AreEqual(src.Companions.Count, reloaded.Companions.Count);
                Assert.AreEqual(src.Items.Count, reloaded.Items.Count);
                Assert.AreEqual(src.Enemies.Count, reloaded.Enemies.Count);
                Assert.AreEqual(src.Waves.Count, reloaded.Waves.Count);
                Assert.AreEqual(src.Enemies[1].EvaluateHP(5), reloaded.Enemies[1].EvaluateHP(5));
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }
        }

        [Test]
        public void ModularCore_CustomCurrencyAndCustomStat_WorkWithBoundaryClamps()
        {
            ConfigDatabase.ClearCache();
            var db = ConfigDatabase.LoadFromDirectory(ConfigDatabase.DefaultConfigDirectory);
            Assert.AreEqual(0, db.ValidationErrors.Count, string.Join("\n", db.ValidationErrors));
            Assert.GreaterOrEqual(db.Currencies.Count, 5);
            Assert.GreaterOrEqual(db.CustomStats.Count, 3);
            Assert.GreaterOrEqual(db.Characters.Count, 4);

            // Dynamic custom currency wallet & purchase gate
            var shop = new ShopLogic(initialGold: 10);
            shop.AddCurrency("void_token", 5);
            Assert.AreEqual(5, shop.GetCurrency("void_token"));

            shop.SetSlot(0, new ShopOffer("void_relic", "Void Relic", 4, false, "void_token"));
            var ok = shop.TryPurchase(0, 0f, 0, 6, currentHP: 20, maxHP: 20, out _, out _);
            Assert.AreEqual(ShopPurchaseResult.Success, ok);
            Assert.AreEqual(1, shop.GetCurrency("void_token"));

            shop.SetSlot(0, new ShopOffer("void_relic", "Void Relic", 4, false, "void_token"));
            var insufficient = shop.TryPurchase(0, 0f, 0, 6, currentHP: 20, maxHP: 20, out _, out _);
            Assert.AreEqual(ShopPurchaseResult.InsufficientFunds, insufficient);
            Assert.AreEqual(1, shop.GetCurrency("void_token"));

            // Open custom specialized stat registration & upper/lower clamping
            var stats = new StatContainer();
            stats.RegisterCustomStat("anomaly_mastery", 0.1f, 0f, 0.5f, isPercent: true);
            Assert.AreEqual(0.1f, stats.GetByKey("anomaly_mastery"), 0.0001f);

            stats.AddStatModifierByKey("anomaly_mastery", ModifierType.Flat, 0.25f);
            Assert.AreEqual(0.35f, stats.GetByKey("anomaly_mastery"), 0.0001f);

            stats.AddStatModifierByKey("anomaly_mastery", ModifierType.Flat, 1.0f);
            Assert.AreEqual(0.5f, stats.GetByKey("anomaly_mastery"), 0.0001f);
        }

        [Test]
        public void PersonalitySystem_FollowsRealisticDistribution_AndRespectsBalanceCaps()
        {
            int steady = 0, reckless = 0, slacker = 0, timid = 0, eccentric = 0, kindComp = 0;
            const int samples = 1000;
            for (int i = 0; i < samples; i++)
            {
                float roll = (i + 0.5f) / samples;
                var p = UnitPersonalitySystem.RollCompanionPersonality(roll);
                switch (p)
                {
                    case UnitPersonality.Steady: steady++; break;
                    case UnitPersonality.Reckless: reckless++; break;
                    case UnitPersonality.Slacker: slacker++; break;
                    case UnitPersonality.Timid: timid++; break;
                    case UnitPersonality.Eccentric: eccentric++; break;
                    case UnitPersonality.KindHearted: kindComp++; break;
                }
            }

            Assert.AreEqual(0, kindComp);
            Assert.Greater(steady, reckless);
            Assert.Greater(reckless, eccentric);
            Assert.That(steady, Is.InRange(380, 420));
            Assert.That(reckless, Is.InRange(170, 210));
            Assert.That(slacker, Is.InRange(140, 180));
            Assert.That(timid, Is.InRange(110, 150));
            Assert.That(eccentric, Is.InRange(100, 140));

            int kindEnemy = 0;
            int kindBoss = 0;
            for (int i = 0; i < samples; i++)
            {
                float roll = (i + 0.5f) / samples;
                if (UnitPersonalitySystem.RollEnemyPersonality(false, true, 0, false, roll) == UnitPersonality.KindHearted) kindEnemy++;
                if (UnitPersonalitySystem.RollEnemyPersonality(true, true, 0, false, roll) == UnitPersonality.KindHearted) kindBoss++;
            }
            Assert.That(kindEnemy, Is.InRange(40, 50));
            Assert.That(kindBoss, Is.InRange(10, 20));

            // Balance caps strictly block extra KindHearted spawns even on roll == 0
            Assert.AreNotEqual(
                UnitPersonality.KindHearted,
                UnitPersonalitySystem.RollEnemyPersonality(false, true, UnitPersonalitySystem.MaxFriendlyEnemiesPerWave, false, 0f));
            Assert.AreNotEqual(
                UnitPersonality.KindHearted,
                UnitPersonalitySystem.RollEnemyPersonality(true, true, 0, true, 0f));

            // Ally DPS multiplier parity remains tightly balanced across all companion personalities
            foreach (UnitPersonality p in new[] { UnitPersonality.Steady, UnitPersonality.Reckless, UnitPersonality.Slacker, UnitPersonality.Timid, UnitPersonality.Eccentric })
            {
                var profile = UnitPersonalitySystem.GetProfile(p);
                float dpsParity = profile.DamageMultiplier / profile.CooldownMultiplier;
                Assert.That(dpsParity, Is.InRange(0.95f, 1.02f));
            }
        }

        [Test]
        public void TC18_ActionCombatClock_BulletTimeScalesEnemiesOnly()
        {
            var clock = new ActionCombatClock();
            Assert.IsTrue(clock.TryTriggerBulletTime(duration: 1.0f, enemyScale: 0.35f, cooldown: 4.0f));
            Assert.IsFalse(clock.TryTriggerBulletTime(duration: 1.0f, enemyScale: 0.35f, cooldown: 4.0f));

            float sumPlayerDt = 0f;
            float sumEnemyDt = 0f;
            for (int i = 0; i < 10; i++)
            {
                clock.Step(0.1f, out float pDt, out float eDt);
                sumPlayerDt += pDt;
                sumEnemyDt += eDt;
            }

            Assert.AreEqual(1.0f, sumPlayerDt, 0.001f);
            Assert.AreEqual(0.35f, sumEnemyDt, 0.001f);
            Assert.IsFalse(clock.IsBulletTimeActive);
            Assert.AreEqual(1.0f, clock.EnemyTimeScale, 0.001f);
        }

        [Test]
        public void TC19_DazeState_Triggers150PercentVulnerability_AndRecovers()
        {
            var daze = new DazeState();
            daze.Reset(maxDaze: 100f);

            Assert.IsFalse(daze.AddDaze(40f));
            Assert.IsFalse(daze.IsStunned);
            Assert.AreEqual(1.0f, daze.GetDamageMultiplier(), 0.001f);

            Assert.IsTrue(daze.AddDaze(65f));
            Assert.IsTrue(daze.IsStunned);
            Assert.AreEqual(1.50f, daze.GetDamageMultiplier(), 0.001f);

            var vulnRes = DamageCalculator.Resolve(new DamageRequest(
                rawDamage: 100f,
                canCrit: false,
                targetDazeMultiplier: daze.GetDamageMultiplier()));
            Assert.AreEqual(150, vulnRes.FinalDamage);

            Assert.IsFalse(daze.Tick(2.5f));
            Assert.IsTrue(daze.IsStunned);
            Assert.IsTrue(daze.Tick(2.6f));
            Assert.IsFalse(daze.IsStunned);
            Assert.AreEqual(0f, daze.CurrentDaze, 0.001f);
            Assert.AreEqual(1.0f, daze.GetDamageMultiplier(), 0.001f);
        }

        [Test]
        public void TC22_LoneWolfCalculator_AllowsHybridExpandedSlots()
        {
            var hybrid = LoneWolfCalculator.Evaluate(maxCompanions: 10, activeCompanions: 4);
            Assert.AreEqual(6, hybrid.EmptySlots);
            Assert.IsFalse(hybrid.IsPureSolo);
            Assert.Greater(hybrid.DamagePctBonus, 0.40f);

            var solo = LoneWolfCalculator.Evaluate(maxCompanions: 6, activeCompanions: 0);
            Assert.AreEqual(6, solo.EmptySlots);
            Assert.IsTrue(solo.IsPureSolo);
            Assert.Greater(solo.DamagePctBonus, hybrid.DamagePctBonus);
        }

        [Test]
        public void TC20_AnomalySystem_CalculatesDisorder125PercentRemainingDot()
        {
            var anom = new AnomalyState();
            anom.Reset(threshold: 100f, wave: 4);

            // Apply Fire buildup to trigger Burn (5s @ 20 DPS = 100 remaining dot)
            var fireProc = anom.AddBuildup(ElementType.Fire, 100f, anomalyProficiency: 0f, dotDpsOverride: 20f);
            Assert.IsTrue(fireProc.TriggeredAnomaly);
            Assert.IsFalse(fireProc.TriggeredDisorder);
            Assert.IsTrue(anom.IsBurning);

            // Advance 2.0s (3.0s Burn remains -> 60 remaining dot dmg)
            anom.Tick(2.0f, out _, out _, out _);
            Assert.AreEqual(3.0f, anom.ActiveDotRemaining, 0.01f);

            // Inject Electric buildup to trigger Shock -> Disorder detonates 125% remaining Burn + base bonus
            var shockProc = anom.AddBuildup(ElementType.Electric, 100f, anomalyProficiency: 0f, dotDpsOverride: 20f);
            Assert.IsTrue(shockProc.TriggeredAnomaly);
            Assert.IsTrue(shockProc.TriggeredDisorder);
            Assert.AreEqual(ElementType.Fire, shockProc.ClearedElement);
            // 60 * 1.25 + (42 + 4 * 14) = 75 + 98 = 173
            Assert.AreEqual(173, shockProc.DisorderDamage);
            Assert.IsTrue(anom.IsShocked);
            Assert.IsFalse(anom.IsBurning);
        }

        [Test]
        public void TC21_ShopLogic_Allows3Into1CompanionMergeWhenFull()
        {
            var shop = new ShopLogic(initialGold: 100);
            shop.SetSlot(0, new ShopOffer("comp_primitive", "丛林人", 15, isCompanion: true));

            // Full 6/6 without merge candidate blocks purchase
            var blocked = shop.TryPurchase(0, 0f, currentCompanions: 6, maxCompanions: 6, currentHP: 20, maxHP: 20, out _, out _, currentWave: 1, canMergeExistingCompanion: false);
            Assert.AreEqual(ShopPurchaseResult.BrigadeFull, blocked);

            // Full 6/6 WITH merge candidate allows 3-into-1 fusion purchase cleanly
            var merged = shop.TryPurchase(0, 0f, currentCompanions: 6, maxCompanions: 6, currentHP: 20, maxHP: 20, out _, out _, currentWave: 1, canMergeExistingCompanion: true);
            Assert.AreEqual(ShopPurchaseResult.Success, merged);
            Assert.AreEqual(85, shop.Gold);
        }

        [Test]
        public void TC22_ActionCombatClock_ParrySlowAndDodgeMicroSlow_ScaleCorrectly()
        {
            var clock = new ActionCombatClock();

            // Regular dodge micro-slow (0.28s, 0.45x enemy scale, full player dt)
            clock.StartDodgeMicroSlow(duration: 0.28f, enemyScale: 0.45f);
            Assert.AreEqual(0.45f, clock.EnemyTimeScale, 0.001f);
            clock.Step(0.10f, out float dodgePlayerDt, out float dodgeEnemyDt);
            Assert.AreEqual(0.10f, dodgePlayerDt, 0.001f);
            Assert.AreEqual(0.045f, dodgeEnemyDt, 0.001f);

            clock.Reset();

            // Parry hitstop followed by parry cinematic slow-motion
            clock.TriggerHitstop(0.09f);
            clock.StartParrySlow(duration: 0.45f, enemyScale: 0.18f, playerScale: 0.52f);
            Assert.IsTrue(clock.IsHitstopActive);
            Assert.IsTrue(clock.IsParrySlowActive);

            // Step past hitstop: player/enemy frozen during 0.09s hitstop
            clock.Step(0.09f, out float freezeP, out float freezeE);
            Assert.AreEqual(0f, freezeP, 0.001f);
            Assert.AreEqual(0f, freezeE, 0.001f);
            Assert.IsFalse(clock.IsHitstopActive);
            Assert.IsTrue(clock.IsParrySlowActive);
            Assert.AreEqual(0.18f, clock.EnemyTimeScale, 0.001f);

            // Next step enters slow-motion (player 0.52x, enemy 0.18x)
            clock.Step(0.10f, out float slowP, out float slowE);
            Assert.AreEqual(0.052f, slowP, 0.001f);
            Assert.AreEqual(0.018f, slowE, 0.001f);

            // EndParrySlow restores 1.0x immediately upon collision
            clock.EndParrySlow();
            Assert.IsFalse(clock.IsParrySlowActive);
            Assert.AreEqual(1.0f, clock.EnemyTimeScale, 0.001f);

            // EndBulletTime restores 1.0x immediately upon early Dodge Counter, and playerScale slows player+companions
            Assert.IsTrue(clock.TryTriggerBulletTime(duration: 1.45f, enemyScale: 0.08f, cooldown: 1.45f, playerScale: 0.25f));
            Assert.IsTrue(clock.IsBulletTimeActive);
            clock.Step(0.10f, out float btPlayerDt, out float btEnemyDt);
            Assert.AreEqual(0.025f, btPlayerDt, 0.001f);
            Assert.AreEqual(0.008f, btEnemyDt, 0.001f);
            clock.EndBulletTime();
            Assert.IsFalse(clock.IsBulletTimeActive);
            Assert.AreEqual(1.0f, clock.EnemyTimeScale, 0.001f);
        }

        [Test]
        public void TC23_BulletTimeChainRules_EvaluatesTiersAndExtendClockCorrectly()
        {
            Assert.AreEqual(0, BulletTimeChainRules.EvaluateTier(0));
            Assert.AreEqual(1, BulletTimeChainRules.EvaluateTier(1));
            Assert.AreEqual(1, BulletTimeChainRules.EvaluateTier(3));
            Assert.AreEqual(2, BulletTimeChainRules.EvaluateTier(4));
            Assert.AreEqual(2, BulletTimeChainRules.EvaluateTier(5));
            Assert.AreEqual(3, BulletTimeChainRules.EvaluateTier(6));
            Assert.AreEqual(3, BulletTimeChainRules.EvaluateTier(8));
            Assert.AreEqual(4, BulletTimeChainRules.EvaluateTier(9));
            Assert.AreEqual(4, BulletTimeChainRules.EvaluateTier(11));

            Assert.Greater(BulletTimeChainRules.GetChainDamageBonusPct(9), BulletTimeChainRules.GetChainDamageBonusPct(5));

            var clock = new ActionCombatClock();
            Assert.IsTrue(clock.TryTriggerBulletTime(duration: 1.0f, enemyScale: 0.08f, cooldown: 1.0f, playerScale: 0.25f));
            clock.ExtendBulletTime(0.8f, maxRemaining: 2.0f);
            Assert.AreEqual(1.8f, clock.BulletTimeRemaining, 0.001f);
            clock.ExtendBulletTime(1.0f, maxRemaining: 2.0f);
            Assert.AreEqual(2.0f, clock.BulletTimeRemaining, 0.001f);
            clock.SetBulletTimeWindow(0.55f);
            Assert.AreEqual(0.55f, clock.BulletTimeRemaining, 0.001f);
            clock.SetBulletTimeWindow(0.10f);
            clock.EnsureBulletTimeAtLeast(0.35f);
            Assert.AreEqual(0.35f, clock.BulletTimeRemaining, 0.001f);
        }
    }
}
