using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TowerDefense.Tests
{
    public class LevelSetupTests
    {
        private GameObject root, enemy;
        private EnemyOption option;
        private EnemyLoadout loadout;
        private LevelDefinition level;
        static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        [UnitySetUp]
        public IEnumerator Setup()
        {
            RunSelection.Clear();
            enemy = new GameObject("Inactive test enemy");
            enemy.SetActive(false);
            enemy.AddComponent<MobHealth>();
            var core = enemy.AddComponent<MobCore>();
            option = ScriptableObject.CreateInstance<EnemyOption>();
            option.prefab = core;
            loadout = ScriptableObject.CreateInstance<EnemyLoadout>();
            loadout.enemies = new[] { new EnemyLoadout.EnemyEntry
                { enemy = option } };
            level = ScriptableObject.CreateInstance<LevelDefinition>();
            level.displayName = "Test Level";
            level.progressionId = "test-level";
            level.startingCoins = 17;
            level.waves = new[] { new LevelDefinition.LevelWave {
                coinReward = 6,
                spawnGroups = new[] { new LevelDefinition.LevelSpawnGroup {
                    spawnPointIndex = 0,
                    entries = new[] { new LevelDefinition.LevelEnemyEntry { enemy = option, count = 3, spawnInterval = .5f } }
                } }
            } };
            yield return null;
        }

        private void CreateSceneObjects()
        {
            root = new GameObject("Level setup fixture");
            root.SetActive(false);
            var walletObject = new GameObject("Wallet");
            walletObject.transform.SetParent(root.transform);
            var wallet = walletObject.AddComponent<PlayerWallet>();
            var spawnerObject = new GameObject("Spawner");
            spawnerObject.transform.SetParent(root.transform);
            var spawner = spawnerObject.AddComponent<WaveSpawner>();
            Set(spawner, "wallet", wallet);
            Set(spawner, "enemyLoadout", loadout);
            Set(spawner, "spawnPoints", new[] { root.transform });
            var setup = root.AddComponent<LevelSetup>();
            Set(setup, "wallet", wallet);
            Set(setup, "spawner", spawner);
            Set(setup, "directPlayLevel", level);
        }

        [UnityTest]
        public IEnumerator SelectedLevelInitializesCoinsAndFreshWavesOnRestart()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            RunSelection.SelectTest(level, sceneName, 1, new TestRunSettings(0, 0, 0));
            CreateSceneObjects();
            root.SetActive(true);
            Assert.That(root.GetComponentInChildren<PlayerWallet>().Coins, Is.Zero);
            Object.Destroy(root);
            yield return null;

            RunSelection.Select(level, sceneName);
            int playerLayer = LayerMask.NameToLayer("Player");
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            bool originallyIgnored = Physics.GetIgnoreLayerCollision(playerLayer, enemyLayer);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                CreateSceneObjects();
                root.SetActive(true);
                yield return null;
                Assert.That(Physics.GetIgnoreLayerCollision(playerLayer, enemyLayer), Is.True,
                    "The player must not stand on enemy colliders.");
                var wallet = root.GetComponentInChildren<PlayerWallet>();
                var spawner = root.GetComponentInChildren<WaveSpawner>();
                Assert.That(wallet.Coins, Is.EqualTo(17));
                Assert.That(spawner.WaveCount, Is.EqualTo(1));
                Assert.That(spawner.NextWave.coinReward, Is.EqualTo(6));
                Assert.That(spawner.NextWave.spawnGroups[0].entries[0].count, Is.EqualTo(3));
                Assert.That(spawner.CurrentPhase, Is.EqualTo(WaveSpawner.Phase.Build));
                wallet.TrySpend(5);
                spawner.NextWave.spawnGroups[0].entries[0].count = 99;
                Object.Destroy(root);
                yield return null;
                Assert.That(Physics.GetIgnoreLayerCollision(playerLayer, enemyLayer), Is.EqualTo(originallyIgnored));
            }
        }

        [UnityTest]
        public IEnumerator SewerGateOpensBeforeSpawningAndClosesAfterTheWave()
        {
            RunSelection.SelectTest(level, SceneManager.GetActiveScene().name, 1, new TestRunSettings(17, 0, 0));
            CreateSceneObjects();
            var core = enemy.GetComponent<MobCore>();
            Set(core, "targetSelectorRef", enemy.AddComponent<BaseOnlySelector>());
            Set(core, "combatBehaviorRef", enemy.AddComponent<StandardAttack>());
            Set(core, "navigationModifierRef", enemy.AddComponent<DefaultNav>());
            var entry = level.waves[0].spawnGroups[0].entries[0];
            entry.count = 1;
            entry.spawnInterval = 0f;

            var baseObject = new GameObject("Defended base");
            baseObject.transform.SetParent(root.transform);
            baseObject.transform.localPosition = Vector3.forward * 20f;
            baseObject.AddComponent<Base>();
            var left = new GameObject("Left hatch panel").transform;
            var right = new GameObject("Right hatch panel").transform;
            left.SetParent(root.transform);
            right.SetParent(root.transform);
            left.localPosition = Vector3.left;
            right.localPosition = Vector3.right;
            var warning = new GameObject("Warning lights");
            warning.transform.SetParent(root.transform);
            var hatch = root.AddComponent<SewerSpawnHatch>();
            Set(hatch, "leftPanel", left);
            Set(hatch, "rightPanel", right);
            Set(hatch, "warningLights", warning);
            Set(hatch, "travel", 2f);
            Set(hatch, "openingTime", .15f);
            root.SetActive(true);
            yield return null;

            var spawner = root.GetComponentInChildren<WaveSpawner>();
            spawner.StartNextWave();
            Assert.That(hatch.IsOpening, Is.True);
            Assert.That(warning.activeSelf, Is.True);
            Assert.That(spawner.AliveMobCount, Is.Zero);

            float deadline = Time.time + 2f;
            while (spawner.AliveMobCount == 0 && Time.time < deadline) yield return null;
            Assert.That(spawner.AliveMobCount, Is.EqualTo(1));
            Assert.That(left.localPosition.x, Is.EqualTo(-3f));
            Assert.That(right.localPosition.x, Is.EqualTo(3f));

            var mob = spawner.GetComponentInChildren<MobHealth>();
            mob.TakeDamage(mob.CurrentHealth);
            deadline = Time.time + 2f;
            while (warning.activeSelf && Time.time < deadline) yield return null;
            Assert.That(spawner.CurrentPhase, Is.EqualTo(WaveSpawner.Phase.AllCompleted));
            Assert.That(warning.activeSelf, Is.False);
            Assert.That(left.localPosition.x, Is.EqualTo(-1f));
            Assert.That(right.localPosition.x, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator CampaignVictoryAwardsMoneyAndUnlocksNextDifficultyWithoutAnOutcomeScreen()
        {
            const string saveKey = PlayerProgression.SaveKey;
            string originalSave = PlayerPrefs.HasKey(saveKey) ? PlayerPrefs.GetString(saveKey) : null;
            var stateField = typeof(PlayerProgression).GetField("state", BindingFlags.Static | BindingFlags.NonPublic);
            var originalState = stateField.GetValue(null);
            var progress = new SkillTreeState();
            stateField.SetValue(null, progress);

            try
            {
                level.moneyReward = 100;
                CreateSceneObjects();
                root.SetActive(true);
                yield return null;

                var wallet = root.GetComponentInChildren<PlayerWallet>();
                var spawner = root.GetComponentInChildren<WaveSpawner>();
                var setup = root.GetComponent<LevelSetup>();
                var session = new GameSession(new[] { 6 }, wallet.AddCoins);
                Set(spawner, "session", session);
                Assert.That(session.TryStartWave(true, false), Is.True);
                Assert.That(session.TryCompleteWave(0), Is.True);
                Assert.That(wallet.Coins, Is.EqualTo(23));

                spawner.onAllWavesCompleted.Invoke();
                spawner.onAllWavesCompleted.Invoke();
                Assert.That(setup.VictoryMoneyReward, Is.EqualTo(100));
                Assert.That(progress.Money, Is.EqualTo(100));
                Assert.That(progress.IsDifficultyUnlocked(level.progressionId, 2), Is.True);
                var saved = JsonUtility.FromJson<SkillTreeState>(PlayerPrefs.GetString(saveKey));
                Assert.That(saved.Money, Is.EqualTo(100));
                Assert.That(saved.IsDifficultyUnlocked(level.progressionId, 2), Is.True);
            }
            finally
            {
                stateField.SetValue(null, originalState);
                if (originalSave == null) PlayerPrefs.DeleteKey(saveKey);
                else PlayerPrefs.SetString(saveKey, originalSave);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator CampaignRetryAfterDefeatKeepsRewardsAndResetsConstruction()
        {
            const string key = PlayerProgression.SaveKey;
            var previousSave = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
            var cache = typeof(PlayerProgression).GetField("state", BindingFlags.Static | BindingFlags.NonPublic);
            var previousProfile = cache.GetValue(null);
            cache.SetValue(null, new SkillTreeState());
            try
            {
                level.moneyReward = 100;
                level.waves = new[] { level.waves[0], level.waves[0] };
                level.additionalDifficulties = new[] {
                    new LevelDefinition.DifficultyVariant { waves = level.waves, startingCoins = 17, moneyReward = 150 },
                    new LevelDefinition.DifficultyVariant { waves = level.waves, startingCoins = 17, moneyReward = 225 }
                };
                RunSelection.Select(level, SceneManager.GetActiveScene().name);
                int[] rewards = { 50, 100, 100, 150, 225 };
                int balance = 0;
                for (int attempt = 0; attempt < rewards.Length; attempt++)
                {
                    CreateSceneObjects();
                    root.SetActive(true);
                    yield return null;
                    var wallet = root.GetComponentInChildren<PlayerWallet>();
                    var spawner = root.GetComponentInChildren<WaveSpawner>();
                    var setup = root.GetComponent<LevelSetup>();
                    Assert.That(wallet.Coins, Is.EqualTo(17));
                    Assert.That(spawner.NextWaveIndex, Is.Zero);
                    Assert.That(setup.EnemiesDestroyed, Is.Zero);
                    Assert.That(wallet.TrySpend(5), Is.True);
                    var session = new GameSession(new[] { 6, 6 }, wallet.AddCoins);
                    Set(spawner, "session", session);
                    Assert.That(session.TryStartWave(true, false) && session.TryCompleteWave(0), Is.True);
                    Assert.That(session.TryStartWave(true, false), Is.True);
                    if (attempt == 0)
                    {
                        Assert.That(session.TryDefeat(), Is.True);
                        spawner.onDefeated.Invoke();
                        spawner.onDefeated.Invoke();
                        Assert.That(setup.DefeatMoneyReward, Is.EqualTo(50));
                        Assert.That(setup.TryAwardVictory(), Is.False);
                    }
                    else
                    {
                        Assert.That(session.TryCompleteWave(1), Is.True);
                        spawner.onAllWavesCompleted.Invoke();
                        spawner.onAllWavesCompleted.Invoke();
                        Assert.That(setup.VictoryMoneyReward, Is.EqualTo(rewards[attempt]));
                        Assert.That(setup.PreviousBestDefense, Is.EqualTo(attempt == 2 ? (int?)2 : null));
                        Assert.That(setup.TryAwardDefeat(), Is.False);
                    }
                    var screenObject = new GameObject("Continuation");
                    screenObject.transform.SetParent(root.transform);
                    screenObject.SetActive(false);
                    var screen = screenObject.AddComponent<VictoryScreen>();
                    Set(screen, "levelSetup", setup);
                    Set(screen, "spawner", spawner);
                    // Defeat, win, repeat, advance to Hard, then finish Nightmare.
                    bool canAdvance = attempt > 0 && attempt < 4;
                    Assert.That(screen.CanRaiseDifficulty, Is.EqualTo(canAdvance));
                    if (attempt != 1)
                    {
                        Assert.That(screen.TrySelectContinuation(root.scene.name), Is.EqualTo(canAdvance));
                        Assert.That(RunSelection.Difficulty, Is.EqualTo(Mathf.Clamp(attempt, 1, 3)));
                    }
                    Object.Destroy(root);
                    yield return null;
                    cache.SetValue(null, null);
                    balance += rewards[attempt];
                    Assert.That(PlayerProgression.State.Money, Is.EqualTo(balance));
                    if (attempt == 0) Assert.That(PlayerProgression.State.BestDefense(level.progressionId, 1, 2), Is.Null);
                    else Assert.That(PlayerProgression.State.BestDefense(level.progressionId, 1, 2), Is.EqualTo(2));
                    Assert.That(PlayerProgression.State.IsDifficultyUnlocked(level.progressionId, 2), Is.EqualTo(attempt > 0));
                }
            }
            finally
            {
                cache.SetValue(null, previousProfile);
                if (previousSave == null) PlayerPrefs.DeleteKey(key);
                else PlayerPrefs.SetString(key, previousSave);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator RunStatsCountActualCombatDamageAndLethalHits()
        {
            CreateSceneObjects();
            var mob = new GameObject("Damage target").AddComponent<MobHealth>();
            mob.transform.SetParent(root.transform);
            var defense = new GameObject("Defense target").AddComponent<CombatTestTarget>();
            defense.transform.SetParent(root.transform);
            root.SetActive(true);
            yield return null;

            var spawner = root.GetComponentInChildren<WaveSpawner>();
            var setup = root.GetComponent<LevelSetup>();
            var session = new GameSession(new[] { 0 }, _ => { });
            Set(spawner, "session", session);
            defense.TakeDamage(10);
            Assert.That(session.TryStartWave(true, false), Is.True);

            mob.TakeDamage(20);
            mob.TakeDamage(200);
            mob.TakeDamage(50);
            defense.TakeDamage(35);
            defense.Heal(10);
            Assert.That(session.TryDefeat(), Is.True);
            defense.TakeDamage(5);

            const BindingFlags properties = BindingFlags.Instance | BindingFlags.NonPublic;
            Assert.That(typeof(LevelSetup).GetProperty("DamageDealt", properties).GetValue(setup), Is.EqualTo(100f));
            Assert.That(typeof(LevelSetup).GetProperty("DamageTaken", properties).GetValue(setup), Is.EqualTo(35f));
            Assert.That(typeof(LevelSetup).GetProperty("EnemiesDestroyed", properties).GetValue(setup), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MissingLevelSetupStopsSessionWithoutVictoryOrReward()
        {
            CreateSceneObjects();
            Object.DestroyImmediate(root.GetComponent<LevelSetup>());
            var spawner = root.GetComponentInChildren<WaveSpawner>(true);
            var wallet = root.GetComponentInChildren<PlayerWallet>(true);
            wallet.ConfigureStartingCoins(0);
            int victories = 0;
            spawner.onAllWavesCompleted.AddListener(() => victories++);
            LogAssert.Expect(LogType.Error, "[WaveSpawner] Configure a LevelDefinition through LevelSetup before starting the session.");
            root.SetActive(true);
            int initialCoins = wallet.Coins;
            yield return null;
            spawner.StartNextWave();
            Assert.That(spawner.enabled, Is.False);
            Assert.That(victories, Is.Zero);
            Assert.That(wallet.Coins, Is.EqualTo(initialCoins));
        }

        [UnityTest]
        public IEnumerator LockedMapCannotBeStartedBySkippingTheMenu()
        {
            var previous = ScriptableObject.CreateInstance<LevelDefinition>();
            try
            {
                previous.progressionId = "uncleared-prerequisite";
                level.unlockAfter = previous;
                CreateSceneObjects();
                root.GetComponentInChildren<PlayerWallet>(true).ConfigureStartingCoins(0);
                RunSelection.Select(level, root.scene.name);
                LogAssert.Expect(LogType.Error, "[LevelSetup] Location Test Level is locked.");
                root.SetActive(true);
                yield return null;
                Assert.That(root.GetComponentInChildren<WaveSpawner>().enabled, Is.False);
                Assert.That(root.GetComponent<LevelSetup>().CurrentLevel, Is.Null);
            }
            finally { Object.Destroy(previous); }
        }

        [UnityTest]
        public IEnumerator InvalidSpawnPointStopsSessionInsteadOfChoosingAnotherPoint()
        {
            level.waves[0].spawnGroups[0].spawnPointIndex = 1;
            CreateSceneObjects();
            root.GetComponentInChildren<PlayerWallet>(true).ConfigureStartingCoins(0);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[LevelSetup\\].*invalid spawn point"));
            root.SetActive(true);
            yield return null;
            Assert.That(root.GetComponentInChildren<WaveSpawner>().enabled, Is.False);
            Assert.That(root.GetComponentInChildren<LevelSetup>().enabled, Is.False);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            RunSelection.Clear();
            if (root != null) Object.Destroy(root);
            Object.Destroy(enemy);
            Object.Destroy(level);
            Object.Destroy(option);
            Object.Destroy(loadout);
            Time.timeScale = 1;
            yield return null;
        }
    }
}
