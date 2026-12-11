using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using BizarreBrigade.Core;
using BizarreBrigade.Gameplay;
using BizarreBrigade.Gameplay.Modules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BizarreBrigade.Tests.PlayMode
{
    public class GameplayIntegrationTests
    {
        [UnityTest]
        public IEnumerator TC07_EnemyPoolStress_500SpawnAndClear_ZeroUnexpectedErrors()
        {
            var root = new GameObject("TestRoot");
            var player = root.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();
            var projMgr = root.AddComponent<ProjectileManager>();

            var shop = new ShopLogic(0);
            dropMgr.Initialize(player, shop);
            enemyMgr.Initialize(player, dropMgr);
            projMgr.Initialize(enemyMgr);
            player.Initialize(enemyMgr, projMgr);

            for (int round = 0; round < 2; round++)
            {
                for (int i = 0; i < 250; i++)
                {
                    enemyMgr.TrySpawnAroundPlayer(immediate: true);
                }
                Assert.AreEqual(EnemyManager.MaxActiveEnemies, enemyMgr.ActiveCount);
                yield return null;
                enemyMgr.Tick(0.016f);
                enemyMgr.ClearAll(dropLoot: false);
                Assert.AreEqual(0, enemyMgr.ActiveCount);
            }

            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void TC10_SaveManager_CorruptedJson_SafelyFallsBackToDefaults()
        {
            string tempPath = Path.Combine(Path.GetTempPath(), $"bb_test_save_{System.Guid.NewGuid():N}.json");
            try
            {
                File.WriteAllText(tempPath, "{ \"version\": 1, \"bestScore\": 9999 "); // broken JSON
                LogAssert.Expect(LogType.Warning, new Regex("Corrupted save file"));
                PlayerSaveData data = SaveManager.Load(tempPath);

                Assert.NotNull(data);
                Assert.AreEqual(SaveManager.CurrentVersion, data.version);
                Assert.AreEqual(0, data.bestScore);
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        }

        [Test]
        public void CharacterTrait_DaiDai_LocksMoveSpeedZero_AndFullMapPickup()
        {
            var go = new GameObject("TestDaiDai");
            var player = go.AddComponent<PlayerController>();
            player.ApplyCharacter(CharacterId.DaiDai);
            player.Stats.AddModifier(new StatModifier(StatType.MoveSpeed, ModifierType.Flat, 5f));

            Assert.AreEqual(0f, player.Stats.Get(StatType.MoveSpeed), 0.0001f);
            Assert.GreaterOrEqual(player.Stats.Get(StatType.PickupRange), 999f);

            Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator TC14_CompanionSynergyAndCombatTick_ActivatesBuffsWithZeroErrors()
        {
            var root = new GameObject("TestSynergyRoot");
            var player = root.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();
            var projMgr = root.AddComponent<ProjectileManager>();
            var compMgr = root.AddComponent<CompanionManager>();

            var shop = new ShopLogic(50);
            dropMgr.Initialize(player, shop);
            enemyMgr.Initialize(player, dropMgr);
            projMgr.Initialize(enemyMgr);
            player.Initialize(enemyMgr, projMgr);
            compMgr.Initialize(player, enemyMgr, projMgr, dropMgr);

            player.ApplyCharacter(CharacterId.CardKing);
            compMgr.SpawnStarterCompanion("comp_primitive");
            compMgr.SpawnStarterCompanion("comp_bull");
            enemyMgr.TrySpawnAroundPlayer(hp: 30, speed: 2f, contactDmg: 3f, immediate: true);

            Assert.IsTrue(compMgr.ActiveSynergies.ContainsKey(SynergyTag.Primitive));
            Assert.AreEqual(2, compMgr.ActiveSynergies[SynergyTag.Primitive].Count);
            Assert.AreEqual(1, compMgr.ActiveSynergies[SynergyTag.Blade].ActiveTier);
            Assert.GreaterOrEqual(player.Stats.Get(StatType.BrigadeAttackSpeed), 0.15f);
            Assert.GreaterOrEqual(player.Stats.Get(StatType.BrigadeMeleeDmg), 5f);

            yield return null;
            compMgr.Tick(0.016f);
            enemyMgr.Tick(0.016f);
            projMgr.Tick(0.016f);

            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TC15_ShopPurchaseAndBlackMarketFlow_ExecutesWithoutErrors()
        {
            var root = new GameObject("TestShopFlowRoot");
            var player = root.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();
            var projMgr = root.AddComponent<ProjectileManager>();
            var compMgr = root.AddComponent<CompanionManager>();

            var shop = new ShopLogic(initialGold: 100, initialDiamonds: 5);
            dropMgr.Initialize(player, shop);
            enemyMgr.Initialize(player, dropMgr);
            projMgr.Initialize(enemyMgr);
            player.Initialize(enemyMgr, projMgr);
            compMgr.Initialize(player, enemyMgr, projMgr, dropMgr);
            player.ApplyCharacter(CharacterId.AGong);

            shop.OnNewWaveShopOpened(idx => compMgr.GenerateRandomOffer(idx, isBlackMarket: idx == 1), isBlackMarket: true);
            ShopOffer normalOffer = shop.GetSlot(0);
            ShopOffer bmOffer = shop.GetSlot(1);

            Assert.NotNull(normalOffer);
            Assert.NotNull(bmOffer);

            int maxComp = player.Stats.GetInt(StatType.MaxCompanions);
            var r0 = shop.TryPurchase(0, player.Stats.Get(StatType.ShopDiscount), compMgr.Companions.Count, maxComp,
                player.CurrentHP, player.Stats.GetInt(StatType.MaxHP), out int hpCost0, out int maxHpCost0, currentWave: 1);
            Assert.AreEqual(ShopPurchaseResult.Success, r0);
            Assert.AreEqual(0, hpCost0);
            Assert.AreEqual(0, maxHpCost0);
            compMgr.ApplyPurchasedOffer(normalOffer);

            yield return null;
            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TC16_SpriteHitFlash_BindsAndUpdatesPropertyBlockOnHit()
        {
            var root = new GameObject("TestShaderRoot");
            var player = root.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();

            dropMgr.Initialize(player, new ShopLogic(0));
            enemyMgr.Initialize(player, dropMgr);
            enemyMgr.TrySpawnAroundPlayer(hp: 100, speed: 2f, contactDmg: 3f, immediate: true);

            EnemyAgent enemy = enemyMgr.ActiveEnemies[0];
            SpriteRenderer sr = enemy.GetComponent<SpriteRenderer>();
            Assert.NotNull(sr);
            Assert.NotNull(sr.sharedMaterial);
            Assert.AreEqual("BizarreBrigade/SpriteHitFlash", sr.sharedMaterial.shader.name);

            enemy.TakeDamage(5);
            var mpb = new MaterialPropertyBlock();
            sr.GetPropertyBlock(mpb);
            Assert.AreEqual(1.0f, mpb.GetFloat("_FlashAmount"), 0.001f);

            yield return null;
            enemy.TickVisual(0.04f);
            sr.GetPropertyBlock(mpb);
            Assert.AreEqual(0.5f, mpb.GetFloat("_FlashAmount"), 0.05f);

            enemy.TickVisual(0.05f);
            sr.GetPropertyBlock(mpb);
            Assert.AreEqual(0.0f, mpb.GetFloat("_FlashAmount"), 0.001f);

            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TC17_EnemyManager_250EnemiesTickFrameBudget_Under16ms()
        {
            var root = new GameObject("TestPerfRoot");
            var player = root.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();

            dropMgr.Initialize(player, new ShopLogic(0));
            enemyMgr.Initialize(player, dropMgr);
            for (int i = 0; i < EnemyManager.MaxActiveEnemies; i++)
            {
                enemyMgr.TrySpawnAroundPlayer(hp: 100, speed: 2f, contactDmg: 0f, immediate: true);
            }
            Assert.AreEqual(EnemyManager.MaxActiveEnemies, enemyMgr.ActiveCount);
            yield return null;

            var sw = Stopwatch.StartNew();
            const int frames = 60;
            for (int f = 0; f < frames; f++)
            {
                enemyMgr.Tick(0.016f);
            }
            sw.Stop();

            double avgMs = sw.Elapsed.TotalMilliseconds / frames;
            Assert.Less(avgMs, 16.0, $"250-enemy logic Tick exceeded 16ms budget: {avgMs:F3}ms");

            enemyMgr.ClearAll(dropLoot: false);
            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator P1_MultiArchetypeEnemies_AndShieldMitigation_WorkCleanly()
        {
            var root = new GameObject("TestArchetypesRoot");
            var player = root.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();

            dropMgr.Initialize(player, new ShopLogic(0));
            enemyMgr.Initialize(player, dropMgr);
            var db = ConfigDatabase.GetOrLoadDefault();

            enemyMgr.SpawnFromConfig(db.GetEnemy("enemy_charger"), wave: 2, immediate: true);
            enemyMgr.SpawnFromConfig(db.GetEnemy("enemy_shooter"), wave: 3, immediate: true);
            enemyMgr.SpawnFromConfig(db.GetEnemy("enemy_bomber"), wave: 4, immediate: true);
            enemyMgr.SpawnFromConfig(db.GetEnemy("enemy_shield_elite"), wave: 3, immediate: true);
            Assert.AreEqual(4, enemyMgr.ActiveCount);

            yield return null;
            for (int f = 0; f < 5; f++)
            {
                enemyMgr.Tick(0.05f);
            }

            // ShieldElite mitigates frontal hits by 50%, takes full damage from behind
            EnemyAgent shieldElite = enemyMgr.ActiveEnemies[3];
            shieldElite.FacingDirection = Vector3.right;
            int hpBefore = shieldElite.CurrentHP;
            shieldElite.TakeDamage(20, shieldElite.transform.position + Vector3.right * 2f);
            int frontalDamageTaken = hpBefore - shieldElite.CurrentHP;
            Assert.AreEqual(10, frontalDamageTaken);

            int hpMid = shieldElite.CurrentHP;
            shieldElite.TakeDamage(20, shieldElite.transform.position + Vector3.left * 2f);
            Assert.AreEqual(20, hpMid - shieldElite.CurrentHP);

            enemyMgr.ClearAll(dropLoot: false);
            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ModularEngine_ReflectionModulesAndCustomCurrencyDrop_WorkEndToEnd()
        {
            AbilityModuleRegistry.Refresh();
            Assert.GreaterOrEqual(AbilityModuleRegistry.All.Count, 12);
            Assert.IsTrue(AbilityModuleRegistry.IsRegistered("chain_lightning"));
            Assert.IsTrue(AbilityModuleRegistry.IsRegistered("periodic_drop_currency"));

            var root = new GameObject("TestModularRoot");
            var player = root.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();
            var projMgr = root.AddComponent<ProjectileManager>();
            var compMgr = root.AddComponent<CompanionManager>();

            var shop = new ShopLogic(initialGold: 0);
            dropMgr.Initialize(player, shop);
            enemyMgr.Initialize(player, dropMgr);
            projMgr.Initialize(enemyMgr);
            player.Initialize(enemyMgr, projMgr, dropMgr);
            compMgr.Initialize(player, enemyMgr, projMgr, dropMgr);

            player.ApplyCharacter("ThunderRanger");
            Assert.AreEqual(0.2f, player.Stats.GetByKey("anomaly_mastery"), 0.0001f);

            enemyMgr.TrySpawnAroundPlayer(hp: 100, speed: 0f, contactDmg: 0f, immediate: true);
            dropMgr.SpawnCurrency("void_token", player.transform.position + Vector3.right * 3f, 2);

            yield return null;
            player.Tick(0.8f);
            dropMgr.CollectAllAtWaveEnd();

            for (int i = 0; i < 40; i++)
            {
                dropMgr.Tick(0.05f);
            }

            Assert.GreaterOrEqual(shop.GetCurrency("void_token"), 2);

            enemyMgr.ClearAll(dropLoot: false);
            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator CompanionAI_MultiPersonalityAndSeparation_SpreadAndStayInBounds()
        {
            var root = new GameObject("TestCompanionAIRoot");
            var player = root.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();
            var projMgr = root.AddComponent<ProjectileManager>();
            var compMgr = root.AddComponent<CompanionManager>();

            var shop = new ShopLogic(initialGold: 0);
            dropMgr.Initialize(player, shop);
            enemyMgr.Initialize(player, dropMgr);
            projMgr.Initialize(enemyMgr);
            player.Initialize(enemyMgr, projMgr, dropMgr);
            compMgr.Initialize(player, enemyMgr, projMgr, dropMgr);
            player.ApplyCharacter("AGong");

            compMgr.SpawnStarterCompanion("comp_primitive");
            compMgr.SpawnStarterCompanion("comp_fox");
            compMgr.SpawnStarterCompanion("comp_cat");
            compMgr.SpawnStarterCompanion("bm_assassin");

            // Force start at same coordinate to verify separation solver spreads them out cleanly
            for (int i = 0; i < compMgr.Companions.Count; i++)
            {
                compMgr.Companions[i].ViewObject.transform.position = Vector3.zero;
            }
            enemyMgr.TrySpawnAroundPlayer(hp: 200, speed: 0f, contactDmg: 0f, immediate: true);

            yield return null;
            for (int f = 0; f < 60; f++)
            {
                compMgr.Tick(0.033f);
            }

            for (int i = 0; i < compMgr.Companions.Count; i++)
            {
                Vector3 p = compMgr.Companions[i].ViewObject.transform.position;
                Assert.LessOrEqual(Mathf.Abs(p.x), ArenaBounds.PlayableHalfX + 0.01f);
                Assert.LessOrEqual(Mathf.Abs(p.y), ArenaBounds.PlayableHalfY + 0.01f);
                for (int j = i + 1; j < compMgr.Companions.Count; j++)
                {
                    float dist = Vector3.Distance(p, compMgr.Companions[j].ViewObject.transform.position);
                    Assert.Greater(dist, 0.25f, $"Companions {i} and {j} clumped together at dist {dist:F2}");
                }
            }

            enemyMgr.ClearAll(dropLoot: false);
            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator EnemyAI_And_AllyAuraDistinction_ExecuteCleanly()
        {
            var root = new GameObject("TestEnemyAndAuraRoot");
            root.AddComponent<VfxManager>();
            var player = root.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();
            var projMgr = root.AddComponent<ProjectileManager>();
            var compMgr = root.AddComponent<CompanionManager>();

            var shop = new ShopLogic(initialGold: 0);
            dropMgr.Initialize(player, shop);
            enemyMgr.Initialize(player, dropMgr);
            projMgr.Initialize(enemyMgr);
            player.Initialize(enemyMgr, projMgr, dropMgr);
            compMgr.Initialize(player, enemyMgr, projMgr, dropMgr);
            player.ApplyCharacter("AGong");
            string starterId = player.CharacterConfig != null && !string.IsNullOrEmpty(player.CharacterConfig.starterCompanionId)
                ? player.CharacterConfig.starterCompanionId
                : "comp_fox";
            compMgr.SpawnStarterCompanion(starterId);

            Assert.NotNull(player.transform.Find("AllyAura"));
            Assert.NotNull(player.transform.Find("PlayerMarker"));
            Assert.GreaterOrEqual(compMgr.Companions.Count, 1);
            Assert.NotNull(compMgr.Companions[0].ViewObject.transform.Find("AllyAura"));

            var db = ConfigDatabase.GetOrLoadDefault();
            for (int i = 0; i < db.Enemies.Count; i++)
            {
                enemyMgr.TrySpawnFromConfig(db.Enemies[i], wave: 4, immediate: true);
            }

            yield return null;
            for (int f = 0; f < 45; f++)
            {
                enemyMgr.Tick(0.033f);
            }

            Assert.GreaterOrEqual(enemyMgr.ActiveCount, 1);
            enemyMgr.ClearAll(dropLoot: false);
            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator KindHeartedEnemyAndBoss_HelpPlayerFightHostiles_WithoutHurtingPlayer()
        {
            var root = new GameObject("TestKindHeartedRoot");
            root.AddComponent<VfxManager>();
            var player = root.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();
            var projMgr = root.AddComponent<ProjectileManager>();
            var compMgr = root.AddComponent<CompanionManager>();

            var shop = new ShopLogic(initialGold: 0);
            dropMgr.Initialize(player, shop);
            enemyMgr.Initialize(player, dropMgr, projMgr);
            projMgr.Initialize(enemyMgr);
            player.Initialize(enemyMgr, projMgr, dropMgr);
            compMgr.Initialize(player, enemyMgr, projMgr, dropMgr);
            player.ApplyCharacter("DaiDai");

            int startHp = player.CurrentHP;
            Assert.IsTrue(enemyMgr.TrySpawnAroundPlayer(hp: 60, speed: 3.5f, contactDmg: 10f, immediate: true, forcePersonality: UnitPersonality.KindHearted));
            Assert.IsTrue(enemyMgr.TrySpawnAroundPlayer(hp: 80, speed: 0.1f, contactDmg: 5f, immediate: true, forcePersonality: UnitPersonality.Steady));

            var friendly = enemyMgr.ActiveEnemies[0];
            var hostile = enemyMgr.ActiveEnemies[1];
            Assert.IsTrue(friendly.IsFriendlyKind);
            Assert.IsFalse(hostile.IsFriendlyKind);
            Assert.NotNull(friendly.transform.Find("AllyAura"));

            // Friendly unit is immune to player/companion damage and ignored by hostile targeting
            Assert.IsFalse(friendly.TakeDamage(50));
            Assert.AreEqual(60, friendly.CurrentHP);
            Assert.AreSame(hostile, enemyMgr.FindNearestEnemy(player.transform.position, 25f));

            // Contact with player deals zero damage while friendly engages hostile
            friendly.transform.position = player.transform.position;
            hostile.transform.position = friendly.transform.position + Vector3.right * 1.1f;

            yield return null;
            for (int f = 0; f < 30; f++)
            {
                enemyMgr.Tick(0.04f);
                projMgr.Tick(0.04f);
            }

            Assert.AreEqual(startHp, player.CurrentHP);
            Assert.Less(hostile.CurrentHP, 80);

            // KindHearted Boss Easter-egg spawns with AllyAura and assists cleanly
            Assert.IsTrue(enemyMgr.TrySpawnAroundPlayer(hp: 400, speed: 2.5f, contactDmg: 12f, immediate: true, isBoss: true, bossName: "善良梦魇", forcePersonality: UnitPersonality.KindHearted));
            Assert.NotNull(enemyMgr.ActiveBoss);
            Assert.IsTrue(enemyMgr.ActiveBoss.IsFriendlyKind);
            Assert.NotNull(enemyMgr.ActiveBoss.transform.Find("AllyAura"));

            enemyMgr.ClearAll(dropLoot: false);
            projMgr.ClearAll();
            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PlayerMovement_FacesCorrectDirection_AndAnimatesSmoothly()
        {
            var root = new GameObject("TestPlayerLocomotionRoot");
            root.AddComponent<SpriteRenderer>();
            root.AddComponent<VfxManager>();
            var player = root.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();
            var projMgr = root.AddComponent<ProjectileManager>();

            dropMgr.Initialize(player, new ShopLogic(0));
            enemyMgr.Initialize(player, dropMgr, projMgr);
            projMgr.Initialize(enemyMgr);
            player.Initialize(enemyMgr, projMgr, dropMgr);
            player.ApplyCharacter("ThunderRanger");

            Assert.IsTrue(player.SpriteFacesLeft, "External flow hero PNGs natively face left.");
            Assert.IsTrue(player.IsSpriteFlippedX, "Default right-facing must flip left-facing hero sprites.");

            yield return null;
            for (int f = 0; f < 10; f++) player.TickMovementStep(Vector2.right, 0.02f);
            Assert.IsTrue(player.IsSpriteFlippedX, "Moving right with a left-facing sprite must set flipX = true.");
            Assert.Greater(player.CurrentVelocity.x, 1f);

            for (int f = 0; f < 10; f++) player.TickMovementStep(Vector2.left, 0.02f);
            Assert.IsFalse(player.IsSpriteFlippedX, "Moving left with a left-facing sprite must keep flipX = false.");
            Assert.Less(player.CurrentVelocity.x, -1f);

            // Release keys: inertia smoothly brakes to zero
            for (int f = 0; f < 25; f++) player.TickMovementStep(Vector2.zero, 0.02f);
            Assert.Less(player.CurrentVelocity.magnitude, 0.05f);

            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator P2_ParryDodgeDazeAndChainQTE_ExecuteCleanly()
        {
            var root = new GameObject("TestP2CombatRoot");
            root.AddComponent<VfxManager>();
            var playerGo = new GameObject("TestP2Player");
            playerGo.transform.SetParent(root.transform);
            playerGo.AddComponent<SpriteRenderer>();
            var player = playerGo.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();
            var projMgr = root.AddComponent<ProjectileManager>();
            var compMgr = root.AddComponent<CompanionManager>();
            var clock = new ActionCombatClock();

            dropMgr.Initialize(player, new ShopLogic(0));
            enemyMgr.Initialize(player, dropMgr, projMgr);
            projMgr.Initialize(enemyMgr);
            player.Initialize(enemyMgr, projMgr, dropMgr);
            player.CombatClock = clock;
            compMgr.Initialize(player, enemyMgr, projMgr, dropMgr);
            player.ApplyCharacter("AGong");

            // 1. Lone-Wolf empty-slot bonuses work seamlessly even alongside a companion (no hard lock)
            compMgr.SpawnStarterCompanion("comp_primitive");
            Assert.AreEqual(1, compMgr.Companions.Count);
            Assert.Greater(player.CurrentLoneWolfBonus.DamagePctBonus, 0f);

            // 2. Empty dodge without Red threat MUST NOT grant Bullet Time or Chaining
            Assert.IsTrue(player.TryTriggerDodge(Vector2.up));
            Assert.IsFalse(clock.IsBulletTimeActive);
            Assert.IsFalse(player.IsBulletTimeChainTargeting);
            player.Tick(0.65f);
            player.Tick(0.65f);

            // Spawn Boss + extra companions to test Bullet-Time Companion Pinball Chain (once per companion + landing dodge)
            compMgr.SpawnStarterCompanion("comp_cat");
            compMgr.SpawnStarterCompanion("comp_fox");
            for (int i = 0; i < compMgr.Companions.Count; i++)
            {
                // Keep >= 3.0u spacing (> 2.25u reticle pickRadius) so hovering a chained ally doesn't pick its neighbor
                compMgr.Companions[i].ViewObject.transform.position = player.transform.position + new Vector3(-1.5f - i * 3.0f, 0f, 0f);
            }

            Assert.IsTrue(enemyMgr.TrySpawnAroundPlayer(hp: 600, speed: 2f, contactDmg: 10f, immediate: true, isBoss: true, bossName: "测试梦魇", forcePersonality: UnitPersonality.Steady));
            var boss = enemyMgr.ActiveBoss;
            Assert.NotNull(boss);
            boss.transform.position = player.transform.position + Vector3.right * 1.8f;
            boss.WarningKind = TelegraphWarningKind.RedDodge;

            // Verify X-shaped telegraph lines activate instead of circular loop rings
            boss.ShowTelegraphX(boss.transform.position, 0.8f, Color.red);
            var lineA = boss.transform.Find("TelegraphLine")?.GetComponent<LineRenderer>();
            var lineB = boss.transform.Find("TelegraphLineB")?.GetComponent<LineRenderer>();
            Assert.NotNull(lineA);
            Assert.NotNull(lineB);
            Assert.IsTrue(lineA.enabled && lineB.enabled);
            Assert.IsFalse(lineA.loop || lineB.loop);
            Assert.AreEqual(2, lineA.positionCount);
            Assert.AreEqual(2, lineB.positionCount);

            Assert.IsTrue(player.TryTriggerDodge(Vector2.up));
            Assert.IsTrue(clock.IsBulletTimeActive);
            Assert.IsTrue(player.IsBulletTimeChainTargeting);
            Assert.AreEqual(0.08f, clock.EnemyTimeScale, 0.001f);
            clock.Step(0.02f, out float btPlayerDt, out float btEnemyDt);
            Assert.AreEqual(0.02f * 0.25f, btPlayerDt, 0.0005f);
            Assert.AreEqual(0.02f * 0.08f, btEnemyDt, 0.0005f);

            // Clicking empty ground should NOT consume or break Bullet Time
            player.TestCursorWorldPosOverride = Vector3.one * 50f;
            Assert.IsFalse(player.TryTriggerBump());
            Assert.IsTrue(clock.IsBulletTimeActive);

            // Hover Companion 0 -> highlight & click -> invincible dash launches Companion 0, advances Tier 1, refreshes Dodge
            Vector3 comp0Pos = compMgr.Companions[0].ViewObject.transform.position;
            player.TestCursorWorldPosOverride = comp0Pos;
            player.Tick(0.005f);
            Assert.IsTrue(player.HasHoveredChainCompanion);
            Assert.IsTrue(player.TryTriggerBump());
            for (int s = 0; s < 10; s++)
            {
                clock.Step(0.015f, out float cPDt, out _);
                player.Tick(cPDt);
            }
            Assert.AreEqual(1, player.BulletTimeChainCount);
            Assert.AreEqual(1, player.BulletTimeChainTier);
            Assert.Greater(player.ChainEdgeFlashTimer, 0f);
            Assert.Greater(compMgr.Companions[0].BumpActiveTimer, 0f);
            Assert.Greater(player.LandingDodgeWindowRemaining, 0f);
            Assert.AreEqual(0f, player.DodgeCooldownRemaining, 0.001f);

            // Same companion CANNOT be chained a second time in the same chain
            player.TestCursorWorldPosOverride = compMgr.Companions[0].ViewObject.transform.position;
            player.Tick(0.01f);
            Assert.AreNotEqual(compMgr.Companions[0].ChainId, player.HoveredChainId);
            Assert.IsFalse(player.HasHoveredChainCompanion);

            // Strictly 1 strike per dodge: hovering Companion 1 BEFORE Landing Dodge MUST NOT allow chaining
            Assert.IsFalse(player.IsChainStrikeReady);
            player.TestCursorWorldPosOverride = compMgr.Companions[1].ViewObject.transform.position;
            player.Tick(0.01f);
            Assert.IsFalse(player.HasHoveredChainCompanion);
            Assert.IsFalse(player.TryTriggerBump());
            Assert.AreEqual(1, player.BulletTimeChainCount);

            // Anti-cheese: the SAME already-evaded RedDodge boss cannot grant a 2nd Extreme Evasion
            player.transform.position = boss.transform.position + Vector3.left * 1.8f;
            Assert.IsTrue(boss.RedTelegraphEvaded);
            Assert.IsFalse(enemyMgr.TryConsumeExtremeEvasionThreat(player.transform.position));

            // A fresh Red threat refreshes/extends Bullet Time cleanly on Landing Dodge and unlocks the next strike
            enemyMgr.ForceTriggerTrainingTelegraph(TelegraphWarningKind.RedDodge);
            Assert.IsFalse(boss.RedTelegraphEvaded);
            Assert.IsTrue(player.TryTriggerDodge(Vector2.left));
            Assert.IsTrue(clock.IsBulletTimeActive);
            Assert.IsTrue(player.IsChainStrikeReady);

            // Now hover Companion 1 -> link count reaches 2, then consumes strike again
            player.TestCursorWorldPosOverride = compMgr.Companions[1].ViewObject.transform.position;
            player.Tick(0.01f);
            Assert.IsTrue(player.HasHoveredChainCompanion);
            Assert.IsTrue(player.TryTriggerBump());
            for (int s = 0; s < 10; s++)
            {
                clock.Step(0.015f, out float cPDt, out _);
                player.Tick(cPDt);
            }
            Assert.AreEqual(2, player.BulletTimeChainCount);
            Assert.IsFalse(player.IsChainStrikeReady);

            // Let Bullet Time and active pinball flight expire cleanly before testing Parry
            player.TestCursorWorldPosOverride = null;
            for (int i = 0; i < 30 && clock.IsBulletTimeActive; i++)
            {
                clock.Step(0.1f, out float pDt, out _);
                player.Tick(pDt);
                compMgr.Tick(pDt);
            }
            Assert.IsFalse(clock.IsBulletTimeActive);
            for (int i = 0; i < 12 && compMgr.Companions[0].BumpActiveTimer > 0f; i++)
            {
                compMgr.Tick(0.1f);
            }
            Assert.LessOrEqual(compMgr.Companions[0].BumpActiveTimer, 0f);

            // 3. Hero Solo Parry on YellowParry Boss -> Hero Invincible + Slow-Mo Clash + Companions Stationary Spin Frenzy
            boss.KnockbackVelocity = Vector3.zero;
            boss.transform.position = player.transform.position + Vector3.right * 3.0f;
            Vector3 comp0BeforeParry = compMgr.Companions[0].ViewObject.transform.position;
            Vector3 comp2BeforeParry = compMgr.Companions[2].ViewObject.transform.position;

            boss.WarningKind = TelegraphWarningKind.YellowParry;
            boss.TelegraphTimer = 0.5f;
            Assert.IsTrue(player.TryTriggerParry());
            Assert.IsTrue(player.IsInvincible);
            Assert.IsTrue(clock.IsHitstopActive);
            Assert.IsTrue(clock.IsParrySlowActive);

            // Companions stayed in place and entered Cheer Frenzy immediately
            Assert.Less(Vector3.Distance(comp0BeforeParry, compMgr.Companions[0].ViewObject.transform.position), 0.1f);
            Assert.Greater(compMgr.Companions[0].FrenzyTimer, 0.8f);
            Assert.AreEqual(0f, compMgr.Companions[0].CooldownTimer, 0.001f);

            // Step clock & player through Hero Solo Parry clash -> Ends Parry Slow + Boss Recoil
            // Meanwhile Frenzy companions spin in place & fire barrage
            projMgr.ClearAll();
            float dazeOnOpen = boss.Daze.CurrentDaze;
            for (int step = 0; step < 80 && clock.IsParrySlowActive; step++)
            {
                clock.Step(0.02f, out float pDt, out float eDt);
                player.Tick(pDt);
                compMgr.Tick(pDt);
                enemyMgr.Tick(eDt);
            }
            Assert.IsFalse(clock.IsParrySlowActive);
            Assert.Greater(boss.Daze.CurrentDaze, dazeOnOpen);
            Assert.Greater(boss.KnockbackVelocity.magnitude, 12f);
            Vector3 bossPosAtParryClash = boss.transform.position;
            for (int k = 0; k < 5; k++) enemyMgr.Tick(0.05f);
            Assert.Greater(Vector3.Distance(bossPosAtParryClash, boss.transform.position), 1.0f);

            // Light multi-hit attacks on heavy Boss cap knockback speed cleanly (zero teleport)
            boss.KnockbackVelocity = Vector3.zero;
            for (int k = 0; k < 10; k++) boss.ApplyKnockback(Vector3.right * 2.5f, massIgnore: 0f, stackCap: 9f);
            Assert.LessOrEqual(boss.KnockbackVelocity.magnitude, 2.2f);

            Assert.Less(Vector3.Distance(comp0BeforeParry, compMgr.Companions[0].ViewObject.transform.position), 0.05f);
            Assert.Less(Vector3.Distance(comp2BeforeParry, compMgr.Companions[2].ViewObject.transform.position), 0.05f);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, compMgr.Companions[0].ViewObject.transform.localRotation), 5f);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, compMgr.Companions[2].ViewObject.transform.localRotation), 5f);
            Assert.Greater(projMgr.ActiveCount, 0);

            yield return null;
            enemyMgr.ClearAll(dropLoot: false);
            projMgr.ClearAll();
            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TrainingMode_SpawnsSingleTarget_AndAllowsSoloSwitch_WithoutWaveInterference()
        {
            var root = new GameObject("TestTrainingModeRoot");
            root.AddComponent<SpriteRenderer>();
            root.AddComponent<VfxManager>();
            var player = root.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();
            var projMgr = root.AddComponent<ProjectileManager>();
            var compMgr = root.AddComponent<CompanionManager>();

            dropMgr.Initialize(player, new ShopLogic(0));
            enemyMgr.Initialize(player, dropMgr, projMgr);
            projMgr.Initialize(enemyMgr);
            player.Initialize(enemyMgr, projMgr, dropMgr);
            compMgr.Initialize(player, enemyMgr, projMgr, dropMgr);
            player.ApplyCharacter("AGong");

            // Spawn training dummy cleanly
            var dummy = enemyMgr.SpawnTrainingTarget(null, wave: 4, isDummy: true, explicitPos: player.transform.position + Vector3.right * 4f);
            Assert.NotNull(dummy);
            Assert.IsTrue(dummy.IsTrainingDummy);
            Assert.IsTrue(dummy.Daze.HasDazeBar);
            Assert.AreEqual(1, enemyMgr.ActiveCount);

            // Dummy recovers HP below threshold and does not die
            Assert.IsFalse(dummy.TakeDamage(900000));
            Assert.AreEqual(dummy.MaxHP, dummy.CurrentHP);

            // Replace cleanly with a single Boss from config with ImmortalInTraining enabled
            enemyMgr.ClearAll(dropLoot: false);
            var bossCfg = ConfigDatabase.GetOrLoadDefault().GetEnemy("enemy_boss");
            var boss = enemyMgr.SpawnTrainingTarget(bossCfg, wave: 4, isDummy: false, forcePersonality: UnitPersonality.Steady, explicitPos: player.transform.position + Vector3.right * 4.5f, immortal: true);
            Assert.NotNull(boss);
            Assert.IsTrue(boss.IsBoss);
            Assert.IsTrue(boss.ImmortalInTraining);
            Assert.AreEqual(1, enemyMgr.ActiveCount);
            Assert.IsFalse(boss.TakeDamage(900000));
            Assert.AreEqual(boss.MaxHP, boss.CurrentHP);

            // Immortal Sparring Bot spawns cleanly and alternates Yellow/Red telegraphs + responds to ForceTriggerTrainingTelegraph
            enemyMgr.ClearAll(dropLoot: false);
            var sparring = enemyMgr.SpawnTrainingTarget(null, wave: 4, isDummy: false, explicitPos: player.transform.position + Vector3.right * 3.2f, immortal: true, isSparringBot: true);
            Assert.NotNull(sparring);
            Assert.IsTrue(sparring.IsTrainingSparringBot);
            Assert.IsTrue(sparring.ImmortalInTraining);
            Assert.IsFalse(sparring.TakeDamage(900000));
            for (int t = 0; t < 15 && sparring.WarningKind == TelegraphWarningKind.None; t++)
            {
                enemyMgr.Tick(0.1f);
            }
            Assert.AreEqual(TelegraphWarningKind.YellowParry, sparring.WarningKind);
            enemyMgr.ForceTriggerTrainingTelegraph(TelegraphWarningKind.RedDodge);
            Assert.AreEqual(TelegraphWarningKind.RedDodge, sparring.WarningKind);

            // Full training squad helper fills distinct companions & clears cleanly for Lone-Wolf toggle
            compMgr.SpawnFullTrainingSquad();
            Assert.GreaterOrEqual(compMgr.Companions.Count, 6);
            compMgr.ClearAllCompanions();
            Assert.AreEqual(0, compMgr.Companions.Count);
            Assert.IsTrue(player.CurrentLoneWolfBonus.IsPureSolo);

            yield return null;
            enemyMgr.ClearAll(dropLoot: false);
            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator P3_StarMergeAnomalyDisorder_And_ResoniaWorkCleanly()
        {
            var root = new GameObject("TestP3Root");
            root.AddComponent<SpriteRenderer>();
            root.AddComponent<VfxManager>();
            var player = root.AddComponent<PlayerController>();
            var dropMgr = root.AddComponent<DropManager>();
            var enemyMgr = root.AddComponent<EnemyManager>();
            var projMgr = root.AddComponent<ProjectileManager>();
            var compMgr = root.AddComponent<CompanionManager>();
            var shop = new ShopLogic(initialGold: 200);

            dropMgr.Initialize(player, shop);
            enemyMgr.Initialize(player, dropMgr, projMgr);
            projMgr.Initialize(enemyMgr);
            player.Initialize(enemyMgr, projMgr, dropMgr);
            compMgr.Initialize(player, enemyMgr, projMgr, dropMgr);
            player.ApplyCharacter("AGong");

            // 1. 3-into-1 Companion Merge even at 6/6 cap (TC-21)
            for (int i = 0; i < 4; i++) compMgr.SpawnStarterCompanion("comp_fox");
            compMgr.SpawnStarterCompanion("comp_primitive");
            compMgr.SpawnStarterCompanion("comp_primitive");
            Assert.AreEqual(4, compMgr.Companions.Count); // 3 foxes already merged into 1x 2-star + 1x 1-star + 2 primitives = 4
            Assert.IsTrue(compMgr.CanMergeCompanionWhenFull("comp_primitive"));

            // Fill remaining 2 slots up to 6/6 max, then buy 3rd comp_primitive through ShopLogic
            compMgr.SpawnStarterCompanion("comp_cat");
            compMgr.SpawnStarterCompanion("comp_tv");
            Assert.AreEqual(6, compMgr.Companions.Count);

            shop.SetSlot(0, new ShopOffer("comp_primitive", "丛林人", 15, isCompanion: true));
            var buyRes = shop.TryPurchase(0, 0f, compMgr.Companions.Count, 6, player.CurrentHP, player.Stats.GetInt(StatType.MaxHP), out _, out _, currentWave: 1, canMergeExistingCompanion: compMgr.CanMergeCompanionWhenFull("comp_primitive"));
            Assert.AreEqual(ShopPurchaseResult.Success, buyRes);
            compMgr.ApplyPurchasedOffer(shop.GetSlot(0));
            Assert.AreEqual(5, compMgr.Companions.Count);
            Assert.AreEqual(1, compMgr.GetOwnedCopyCount("comp_primitive", 2));
            Assert.AreEqual(0, compMgr.GetOwnedCopyCount("comp_primitive", 1));

            // 2. Elemental Anomaly + Disorder triggers cleanly on live enemy
            Assert.IsTrue(enemyMgr.TrySpawnAroundPlayer(hp: 500, speed: 0.1f, contactDmg: 2f, immediate: true, forcePersonality: UnitPersonality.Steady));
            var target = enemyMgr.ActiveEnemies[0];
            target.ApplyElementalBuildup(ElementType.Fire, 100f);
            Assert.IsTrue(target.Anomaly.IsBurning);

            bool disorderFired = false;
            void OnDisorder(EnemyAgent e, AnomalyProcResult p) { if (p.TriggeredDisorder) disorderFired = true; }
            EnemyAgent.OnAnyDisorderTriggered += OnDisorder;
            try
            {
                target.ApplyElementalBuildup(ElementType.Ether, 100f);
                Assert.IsTrue(disorderFired);
                Assert.Less(target.CurrentHP, 500);
            }
            finally
            {
                EnemyAgent.OnAnyDisorderTriggered -= OnDisorder;
            }

            // 3. Resonia 3-choose-1 roll & 4-piece awakening
            var choices = player.Resonia.RollChoices(3);
            Assert.AreEqual(3, choices.Count);
            player.AcquireResonia(choices[0]);
            Assert.AreEqual(1, player.Resonia.OwnedCards.Count);

            yield return null;
            enemyMgr.ClearAll(dropLoot: false);
            projMgr.ClearAll();
            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator P2_DodgeCounterWindow_RequiresSuccess_AndExpiresAfterTimeout()
        {
            var root = new GameObject("TestDodgeWindowRoot");
            root.AddComponent<SpriteRenderer>();
            root.AddComponent<VfxManager>();
            var player = root.AddComponent<PlayerController>();
            var enemyMgr = root.AddComponent<EnemyManager>();
            var projMgr = root.AddComponent<ProjectileManager>();
            var dropMgr = root.AddComponent<DropManager>();
            var clock = new ActionCombatClock();

            enemyMgr.Initialize(player, dropMgr, projMgr);
            projMgr.Initialize(enemyMgr);
            player.CombatClock = clock;
            player.Initialize(enemyMgr, projMgr, dropMgr);
            player.ApplyCharacter("AGong");

            // Red threat triggers Extreme Evasion -> counter window active
            Assert.IsTrue(enemyMgr.TrySpawnAroundPlayer(hp: 300, speed: 0.1f, contactDmg: 5f, immediate: true, forcePersonality: UnitPersonality.Steady));
            var foe = enemyMgr.ActiveEnemies[0];
            foe.transform.position = player.transform.position + Vector3.right * 1.5f;
            foe.WarningKind = TelegraphWarningKind.RedDodge;

            Assert.IsTrue(player.TryTriggerDodge(Vector2.up));
            Assert.IsTrue(player.HasCounterShotReady);
            Assert.Greater(player.DodgeCounterTimeRemaining, 1.0f);

            // Stepping past Bullet Time / Dodge Counter window causes HasCounterShotReady to expire cleanly
            for (int i = 0; i < 20; i++)
            {
                clock.Step(0.1f, out float pDt, out _);
                player.Tick(pDt);
            }
            Assert.IsFalse(clock.IsBulletTimeActive);
            Assert.IsFalse(player.HasCounterShotReady);
            Assert.AreEqual(0f, player.DodgeCounterTimeRemaining, 0.001f);

            // Pressing Left-Click / Bump after expiration performs regular swing, NOT Dodge Counter
            int hpBefore = foe.CurrentHP;
            Assert.IsTrue(player.TryTriggerBump(Vector2.right));
            Assert.AreEqual(hpBefore, foe.CurrentHP);

            yield return null;
            enemyMgr.ClearAll(dropLoot: false);
            projMgr.ClearAll();
            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator P2_DodgeCounter_RushesDirectlyToEnemyFace_OnTrigger()
        {
            var root = new GameObject("TestDodgeRushRoot");
            root.AddComponent<VfxManager>();
            var playerGo = new GameObject("TestDodgeRushPlayer");
            playerGo.transform.SetParent(root.transform);
            playerGo.AddComponent<SpriteRenderer>();
            var player = playerGo.AddComponent<PlayerController>();
            var enemyMgr = root.AddComponent<EnemyManager>();
            var projMgr = root.AddComponent<ProjectileManager>();
            var dropMgr = root.AddComponent<DropManager>();
            var clock = new ActionCombatClock();

            enemyMgr.Initialize(player, dropMgr, projMgr);
            projMgr.Initialize(enemyMgr);
            player.CombatClock = clock;
            player.Initialize(enemyMgr, projMgr, dropMgr);
            player.ApplyCharacter("AGong");

            Assert.IsTrue(enemyMgr.TrySpawnAroundPlayer(hp: 300, speed: 0.1f, contactDmg: 5f, immediate: true, forcePersonality: UnitPersonality.Steady));
            var foe = enemyMgr.ActiveEnemies[0];
            foe.transform.position = player.transform.position + Vector3.right * 1.6f;
            foe.WarningKind = TelegraphWarningKind.RedDodge;

            // Dodge away to distance ~5.0 units from target
            Assert.IsTrue(player.TryTriggerDodge(Vector2.left));
            player.transform.position = foe.transform.position + Vector3.left * 5.0f;
            Assert.IsTrue(player.HasCounterShotReady);

            int hpBefore = foe.CurrentHP;
            Assert.IsTrue(player.TryTriggerBump(Vector2.right));
            for (int i = 0; i < 6; i++)
            {
                clock.Step(0.025f, out float pDt, out _);
                player.Tick(pDt);
            }

            float finalDist = Vector3.Distance(player.transform.position, foe.transform.position);
            Assert.LessOrEqual(finalDist, foe.Radius + 0.80f);
            Assert.Less(foe.CurrentHP, hpBefore);
            Assert.AreEqual(1, player.BulletTimeChainCount);
            Assert.Greater(player.ChainEdgeFlashTimer, 0f);

            // Verify GodMode + active Dodge window still registers mid-dodge incoming graze cleanly
            clock.Reset();
            player.ResetActionCooldowns();
            player.GodMode = true;
            player.transform.position = foe.transform.position + Vector3.left * 6.0f;
            foe.WarningKind = TelegraphWarningKind.None;
            Assert.IsTrue(player.TryTriggerDodge(Vector2.right));
            Assert.IsFalse(player.HasCounterShotReady);
            player.ReceiveDamage(8f);
            Assert.IsTrue(player.HasCounterShotReady);

            // Verify un-parameterized TryTriggerDodge dashes toward mouse cursor direction (ignoring old facing)
            clock.Reset();
            player.ResetActionCooldowns();
            player.transform.position = Vector3.zero;
            player.TestCursorWorldPosOverride = new Vector3(0f, 5f, 0f);
            Assert.IsTrue(player.TryTriggerDodge());
            for (int d = 0; d < 6; d++)
            {
                clock.Step(0.03f, out float dDt, out _);
                player.Tick(dDt);
            }
            Assert.Greater(player.transform.position.y, 1.0f);
            Assert.Less(Mathf.Abs(player.transform.position.x), 0.05f);

            yield return null;
            enemyMgr.ClearAll(dropLoot: false);
            projMgr.ClearAll();
            Object.Destroy(root);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
