using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

/// <summary>
/// Drives the Build / Combat phase loop.
///
/// Flow:
///   Start → BuildPhase (idle, waiting for StartNextWave button)
///   Button → CombatPhase (spawn wave, wait for all mobs dead)
///   Wave done → give coin reward → BuildPhase (or AllCompleted)
///
/// UI, PlayerMovement and TowerHealth subscribe to the phase events.
/// </summary>
public class WaveSpawner : MonoBehaviour
{
    public static WaveSpawner Instance { get; private set; }

    public enum Phase { Build, Combat, AllCompleted, Defeated }
    private const float VanguardLeadSeconds = 0.7f;
    private static readonly MobCore.FormationRole[] SpawnOrder =
    {
        MobCore.FormationRole.Vanguard,
        MobCore.FormationRole.Regular,
        MobCore.FormationRole.Rearguard
    };

    [System.Serializable]
    public class MobEntry
    {
        public EnemyOption enemy;
        [Tooltip("Legacy prefab fallback. Used when Enemy is empty.")]
        public MobCore prefab;
        [Min(1)] public int count = 5;
        [Min(0f)] public float spawnInterval = 0.5f;

        public MobCore Prefab => enemy != null && enemy.prefab != null ? enemy.prefab : prefab;
        public Sprite PreviewIcon => enemy != null ? enemy.icon : null;
    }

    [System.Serializable]
    public class SpawnGroup
    {
        [Tooltip("Index in WaveSpawner Spawn Points. Spawn points themselves are configured only once on the spawner.")]
        [Min(0)] public int spawnPointIndex;
        public MobEntry[] entries;
    }

    [System.Serializable]
    public class Wave
    {
        [Tooltip("Legacy entries. Used when Spawn Groups are empty.")]
        public MobEntry[] entries;
        [Tooltip("Use this to choose exact spawn points and enemy counts for this wave.")]
        public SpawnGroup[] spawnGroups;
        [Min(0)] public int coinReward = 50;
        public float approachSpeedMultiplier = 1f;
    }

    public struct WavePreviewEntry
    {
        public Transform spawnPoint;
        public MobCore prefab;
        public Sprite icon;
        public int count;
        public int stackIndex;
        public int stackCount;
    }

    [Header("Session dependencies")]
    [SerializeField] private PlayerWallet wallet;
    [SerializeField] private EnemyLoadout enemyLoadout;

    [Header("Spawning")]
    [SerializeField] private Transform[] spawnPoints;
    [Tooltip("Optional centerline of the street route for ground enemies.")]
    [SerializeField] private Transform[] groundApproach;
    internal System.Collections.Generic.IReadOnlyList<Transform> GroundApproach => groundApproach;

    internal Transform[] ApproachFor(Transform point) =>
        point.TryGetComponent(out SpawnApproach route) ? route.Waypoints : groundApproach;
    // Runtime copy supplied by LevelSetup; authored waves belong to LevelDefinition assets.
    private Wave[] waves;
    [Tooltip("Prewarm this many instances per prefab at startup. 0 = no prewarm.")]
    [SerializeField] private int prewarmPerPrefab = 0;

    [Header("Events (phase-level)")]
    /// <summary>Fired when we enter Build phase. Args: nextWaveIndex (0-based), totalWaves, nextReward.</summary>
    public UnityEvent<int, int, int> onBuildPhaseStarted = new();
    /// <summary>Fired when the Start Wave button is pressed and combat begins. Args: waveIndex, totalWaves, reward.</summary>
    public UnityEvent<int, int, int> onCombatPhaseStarted = new();
    /// <summary>Fired right after a wave is cleared. Args: waveIndex, reward (already added to wallet).</summary>
    public UnityEvent<int, int> onWaveCompleted = new();
    /// <summary>Fired when all waves are cleared.</summary>
    public UnityEvent onAllWavesCompleted = new();
    public UnityEvent onDefeated = new();

    // Runtime
    private readonly Dictionary<int, MobPool> pools = new();
    private readonly List<MobHealth> aliveMobs = new();
    private readonly HashSet<SewerSpawnHatch> openHatches = new();
    private int groundSpawnOrdinal;
    private GameSession session;
    private Base subscribedBase;
    private int nextWaveIndex => session?.NextWaveIndex ?? 0;
    private Coroutine combatRoutine;
    private bool completingWave;
    private float enemyHealthMultiplier = 1f;
    private float enemyDamageMultiplier = 1f;
    private float enemySpeedMultiplier = 1f;

    public Phase CurrentPhase => session == null ? Phase.Build : (Phase)session.CurrentPhase;
    public int   WaveCount    => waves != null ? waves.Length : 0;
    public int   NextWaveIndex => nextWaveIndex;
    internal int DisplayWaveNumber => Mathf.Clamp(nextWaveIndex + 1, 0, WaveCount);
    public bool  IsBuildPhase  => CurrentPhase == Phase.Build;
    public bool  IsCombatPhase => CurrentPhase == Phase.Combat;
    public int   AliveMobCount => aliveMobs.Count;

    public int CalculateDefeatReward(int fullReward)
    {
        if (session == null) throw new System.InvalidOperationException("Session has not started.");
        return session.CalculateDefeatReward(fullReward);
    }

    public Wave NextWave =>
        (waves != null && nextWaveIndex >= 0 && nextWaveIndex < waves.Length) ? waves[nextWaveIndex] : null;

    public Wave GetWave(int index)
    {
        return waves != null && index >= 0 && index < waves.Length ? waves[index] : null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void OnEnable()
    {
        Base.OnBaseChanged += BindBase;
        BindBase();
    }

    private void OnDisable()
    {
        Base.OnBaseChanged -= BindBase;
        if (subscribedBase != null) subscribedBase.onDied.RemoveListener(Defeat);
        subscribedBase = null;
    }

    private void BindBase()
    {
        if (subscribedBase != null) subscribedBase.onDied.RemoveListener(Defeat);
        subscribedBase = Base.Instance;
        if (subscribedBase != null)
        {
            subscribedBase.onDied.AddListener(Defeat);
            if (!subscribedBase.IsAlive) Defeat();
        }
    }

    private void Defeat()
    {
        if (session == null || !session.TryDefeat()) return;
        StopAllCoroutines();
        combatRoutine = null;
        CloseSpawnHatches();
        onDefeated.Invoke();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (wallet == null)
        {
            Debug.LogError("[WaveSpawner] Assign the session wallet.", this);
            enabled = false;
            return;
        }
        if (waves == null || waves.Length == 0)
        {
            Debug.LogError("[WaveSpawner] Configure a LevelDefinition through LevelSetup before starting the session.", this);
            enabled = false;
            return;
        }
        var rewards = new int[WaveCount];
        for (int i = 0; i < rewards.Length; i++) rewards[i] = waves[i].coinReward;
        session = new GameSession(rewards, wallet.AwardWave, RunSelection.TestSettings?.WaveIndex ?? 0);
        if (subscribedBase != null && !subscribedBase.IsAlive) Defeat();
        if (prewarmPerPrefab > 0 && spawnPoints != null && spawnPoints.Length > 0 && waves != null)
        {
            Vector3 pos = spawnPoints[0].position;
            foreach (var wave in waves)
            {
                if (wave == null) continue;
                PrewarmEntries(wave.entries, pos);

                if (wave.spawnGroups == null) continue;
                foreach (var group in wave.spawnGroups)
                    PrewarmEntries(group?.entries, pos);
            }
        }

        NotifyPhase();
    }

    // ── Public API ─────────────────────────────────────────────────────────────

    internal void SetSpawnPoints(Transform[] points, Transform[] approach = null)
    {
        spawnPoints = points;
        groundApproach = approach ?? System.Array.Empty<Transform>();
    }

    public void ConfigureLevel(LevelDefinition level, int difficulty = 1)
    {
        if (session != null) throw new System.InvalidOperationException("Cannot replace a running level.");
        if (level == null) throw new System.ArgumentNullException(nameof(level));
        if (spawnPoints == null || spawnPoints.Length == 0 || System.Array.Exists(spawnPoints, p => p == null))
            throw new System.ArgumentException("Assign every spawn point before configuring the level.");
        foreach (var point in spawnPoints)
            if (point.TryGetComponent(out SpawnApproach route)) route.ValidateRoute();
        var configuredWaves = level.CreateWaves(spawnPoints.Length, difficulty);
        if (enemyLoadout == null) throw new System.ArgumentException("Assign EnemyLoadout to the spawner.");
        enemyLoadout.Validate();
        foreach (var wave in configuredWaves)
            foreach (var group in wave.spawnGroups)
                foreach (var entry in group.entries)
                    if (!enemyLoadout.TryGetEntry(entry.enemy, out _))
                        throw new System.ArgumentException($"{enemyLoadout.name}: {entry.enemy.name} has no enemy entry.");
        waves = configuredWaves;
        enemyHealthMultiplier = level.GetEnemyHealthMultiplier(difficulty);
        enemyDamageMultiplier = level.GetEnemyDamageMultiplier(difficulty);
        enemySpeedMultiplier = level.GetEnemySpeedMultiplier(difficulty);
    }

    /// <summary>
    /// Hook this to the UI "Start Wave" button. Does nothing if already in combat
    /// or if no waves remain.
    /// </summary>
    public void StartNextWave()
    {
        if (RunSelection.IsPerformanceBenchmark || !isActiveAndEnabled || completingWave || session == null || !session.TryStartWave(
            subscribedBase != null && subscribedBase.IsAlive,
            TowerSelectionModal.Instance != null && TowerSelectionModal.Instance.IsOpen)) return;

        if (combatRoutine != null) StopCoroutine(combatRoutine);
        combatRoutine = StartCoroutine(RunCombat(nextWaveIndex));
    }

    public Transform GetClosestSpawnPoint(Vector3 position)
    {
        if (spawnPoints == null || spawnPoints.Length == 0)
            return null;

        Transform closest = null;
        float closestSqrDistance = float.MaxValue;

        for (int i = 0; i < spawnPoints.Length; i++)
        {
            Transform point = spawnPoints[i];
            if (point == null)
                continue;

            float sqrDistance = (point.position - position).sqrMagnitude;
            if (sqrDistance < closestSqrDistance)
            {
                closestSqrDistance = sqrDistance;
                closest = point;
            }
        }

        return closest;
    }

    internal int GetSpawnPointNumber(Transform point) => System.Array.IndexOf(spawnPoints, point) + 1;

    public void GetWavePreviewEntries(int waveIndex, List<WavePreviewEntry> results)
    {
        results.Clear();

        Wave wave = GetWave(waveIndex);
        if (wave == null)
            return;

        if (wave.spawnGroups != null && wave.spawnGroups.Length > 0)
        {
            for (int i = 0; i < wave.spawnGroups.Length; i++)
            {
                SpawnGroup group = wave.spawnGroups[i];
                if (group == null)
                    continue;

                AddPreviewEntries(GetSpawnPoint(group.spawnPointIndex), group.entries, results);
            }

            AssignPreviewStacks(results);
            return;
        }

        Transform point = GetDefaultSpawnPoint();
        AddPreviewEntries(point, wave.entries, results);
        AssignPreviewStacks(results);
    }

    // ── Phase transitions ──────────────────────────────────────────────────────

    private void NotifyPhase()
    {
        if (CurrentPhase == Phase.Build)
            onBuildPhaseStarted.Invoke(nextWaveIndex, WaveCount, NextWave.coinReward);
        else if (CurrentPhase == Phase.AllCompleted)
            onAllWavesCompleted.Invoke();
    }

    private IEnumerator RunCombat(int waveIndex)
    {
        Wave wave = waves[waveIndex];
        onCombatPhaseStarted.Invoke(waveIndex, WaveCount, wave.coinReward);
        if (!IsCombatPhase) yield break;
        OpenSpawnHatches(wave);
        while (IsOpeningSpawnHatch()) yield return null;
        if (!IsCombatPhase) yield break;
        yield return SpawnWave(wave);
        while (aliveMobs.Count > 0 && IsCombatPhase) yield return null;
        completingWave = true;
        try
        {
            if (!session.TryCompleteWave(waveIndex)) yield break;
            combatRoutine = null;
            CloseSpawnHatches();
            onWaveCompleted.Invoke(waveIndex, wave.coinReward);
            NotifyPhase();
        }
        finally { completingWave = false; }
    }

    private void OpenSpawnHatches(Wave wave)
    {
        if (wave.spawnGroups == null) return;
        foreach (var group in wave.spawnGroups)
        {
            if (group == null) continue;
            Transform point = GetSpawnPoint(group.spawnPointIndex);
            if (point != null && point.TryGetComponent(out SewerSpawnHatch hatch) && openHatches.Add(hatch))
                hatch.Open();
        }
    }

    private bool IsOpeningSpawnHatch()
    {
        foreach (var hatch in openHatches)
            if (hatch != null && hatch.IsOpening) return true;
        return false;
    }

    private void CloseSpawnHatches()
    {
        foreach (var hatch in openHatches)
            if (hatch != null) hatch.Close();
        openHatches.Clear();
    }

    private IEnumerator SpawnWave(Wave wave)
    {
        if (wave == null) yield break;
        groundSpawnOrdinal = 0;

        foreach (var (entry, point) in SpawnSequence(wave))
        {
            MobCore prefab = entry.Prefab;
            SpawnOne(prefab, point != null ? point : GetRandomSpawnPoint());
            float interval = prefab.ProvidesCover ? Mathf.Max(VanguardLeadSeconds, entry.spawnInterval) : entry.spawnInterval;
            if (interval > 0f)
                yield return new WaitForSeconds(interval);
        }
    }

    internal IEnumerable<(MobEntry entry, Transform point)> SpawnSequence(Wave wave)
    {
        var front = new List<(MobEntry entry, Transform point)>();
        var rear = new List<(MobEntry entry, Transform point)>();
        int vanguardCount = 0;
        foreach (var item in OrderedEntries(wave))
        {
            var role = item.entry.Prefab.Role;
            var group = role == MobCore.FormationRole.Rearguard ? rear : front;
            for (int i = 0; i < item.entry.count; i++)
                group.Add(item);
            if (role == MobCore.FormationRole.Vanguard)
                vanguardCount += item.entry.count;
        }

        // Keep the vanguard and the first half of the column ahead of the ranged enemies.
        int lead = vanguardCount + (front.Count - vanguardCount + 1) / 2;
        int frontIndex = 0;
        for (int i = 0; i < rear.Count; i++)
        {
            int beforeShooter = lead + (front.Count - lead) * (i + 1) / rear.Count;
            while (frontIndex < beforeShooter)
                yield return front[frontIndex++];
            yield return rear[i];
        }
        while (frontIndex < front.Count)
            yield return front[frontIndex++];
    }

    private IEnumerable<(MobEntry entry, Transform point)> OrderedEntries(Wave wave)
    {
        // Stable within each role, including entries from different spawn points.
        foreach (var role in SpawnOrder)
        {
            if (wave.spawnGroups != null && wave.spawnGroups.Length > 0)
            {
                foreach (var group in wave.spawnGroups)
                {
                    if (group?.entries == null) continue;
                    foreach (var entry in group.entries)
                        if (MatchesRole(entry, role))
                            yield return (entry, GetSpawnPoint(group.spawnPointIndex));
                }
            }
            else if (wave.entries != null)
            {
                foreach (var entry in wave.entries)
                    if (MatchesRole(entry, role))
                        yield return (entry, null);
            }
        }
    }

    private static bool MatchesRole(MobEntry entry, MobCore.FormationRole role) =>
        entry?.Prefab != null && entry.count > 0 && entry.Prefab.Role == role;

    private void SpawnOne(MobCore prefab, Transform point)
    {
        if (point == null)
        {
            Debug.LogWarning("[WaveSpawner] No spawn points configured.");
            return;
        }

        Vector3 pos = point.position;
        Transform[] approach = null;
        int ordinal = 0;

        if (prefab.TryGetComponent(out FlyingNav flight))
        {
            if (point.TryGetComponent(out SewerSpawnHatch hatch))
                pos = flight.PositionAbove(hatch.FlightExit);
        }
        else if (prefab.TryGetComponent(out NavMeshAgent template))
        {
            approach = ApproachFor(point);
            ordinal = groundSpawnOrdinal++;
            var filter = new NavMeshQueryFilter { agentTypeID = template.agentTypeID, areaMask = template.areaMask };
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 2f, filter))
            {
                Vector3 forward = approach != null && approach.Length > 1 &&
                    approach[0] != null && approach[1] != null
                    ? approach[1].position - approach[0].position : point.forward;
                forward.y = 0f;
                Vector3 side = Vector3.Cross(Vector3.up, forward.normalized);
                pos = DefaultNav.SampleLane(hit.position, side * (0.65f * DefaultNav.LaneOffset(ordinal)), filter);
            }
        }

        var pool = GetOrCreatePool(prefab);
        var mob  = pool.Get(pos, point.rotation);
        if (mob.NavigationModifier is DefaultNav ground && mob.Agent != null)
        {
            ground.SetApproachRoute(approach, ordinal, NextWave?.approachSpeedMultiplier ?? 1f);
            mob.Agent.avoidancePriority = (mob.ProvidesCover ? 44 : 48) + ordinal % 11;
        }
        mob.ConfigureDifficulty(prefab.GetComponent<MobHealth>().MaxHealth * enemyHealthMultiplier,
            enemyDamageMultiplier, enemySpeedMultiplier);

        var member = mob.GetComponent<MobPoolMember>();
        if (member == null) member = mob.gameObject.AddComponent<MobPoolMember>();
        member.Pool = pool;

        var health = mob.Health;
        health.OnDeathHandled -= HandleMobDeath;
        health.OnDeathHandled += HandleMobDeath;
        aliveMobs.Add(health);
    }

    private Transform GetDefaultSpawnPoint()
    {
        if (spawnPoints == null || spawnPoints.Length == 0)
            return null;

        for (int i = 0; i < spawnPoints.Length; i++)
            if (spawnPoints[i] != null)
                return spawnPoints[i];

        return null;
    }

    private Transform GetSpawnPoint(int index)
    {
        if (spawnPoints == null || spawnPoints.Length == 0)
            return null;

        if (index >= 0 && index < spawnPoints.Length && spawnPoints[index] != null)
            return spawnPoints[index];

        return GetDefaultSpawnPoint();
    }

    private Transform GetRandomSpawnPoint()
    {
        if (spawnPoints == null || spawnPoints.Length == 0)
            return null;

        for (int attempt = 0; attempt < spawnPoints.Length; attempt++)
        {
            Transform point = spawnPoints[Random.Range(0, spawnPoints.Length)];
            if (point != null)
                return point;
        }

        return GetDefaultSpawnPoint();
    }

    private static void AddPreviewEntries(Transform point, MobEntry[] entries, List<WavePreviewEntry> results)
    {
        if (entries == null)
            return;

        for (int i = 0; i < entries.Length; i++)
        {
            MobEntry entry = entries[i];
            if (entry == null || entry.Prefab == null || entry.count <= 0)
                continue;

            int existing = results.FindIndex(preview => preview.spawnPoint == point
                && preview.prefab == entry.Prefab);
            if (existing >= 0)
            {
                WavePreviewEntry combined = results[existing];
                combined.count += entry.count;
                results[existing] = combined;
                continue;
            }

            results.Add(new WavePreviewEntry
            {
                spawnPoint = point,
                prefab = entry.Prefab,
                icon = entry.PreviewIcon,
                count = entry.count,
            });
        }
    }

    private static void AssignPreviewStacks(List<WavePreviewEntry> results)
    {
        for (int i = 0; i < results.Count; i++)
        {
            WavePreviewEntry current = results[i];
            int preceding = 0;
            int total = 0;
            for (int j = 0; j < results.Count; j++)
            {
                if (results[j].spawnPoint != current.spawnPoint)
                    continue;
                if (j < i)
                    preceding++;
                total++;
            }
            current.stackIndex = preceding;
            current.stackCount = total;
            results[i] = current;
        }
    }

    private void PrewarmEntries(MobEntry[] entries, Vector3 position)
    {
        if (entries == null)
            return;

        foreach (var e in entries)
        {
            MobCore prefab = e?.Prefab;
            if (prefab != null)
                GetOrCreatePool(prefab).Prewarm(prewarmPerPrefab, position);
        }
    }

    private void HandleMobDeath(MobHealth mob)
    {
        if (mob == null) return;
        aliveMobs.Remove(mob);
        StartCoroutine(ReturnNextFrame(mob));
    }

    private IEnumerator ReturnNextFrame(MobHealth mob)
    {
        yield return null;
        if (mob == null) yield break;

        var member = mob.GetComponent<MobPoolMember>();
        var core   = mob.GetComponent<MobCore>();
        if (member != null && member.Pool != null && core != null)
            member.Pool.Return(core);
        else if (core != null)
            Destroy(core.gameObject);
    }

    private MobPool GetOrCreatePool(MobCore prefab)
    {
        int key = prefab.GetInstanceID();
        if (!pools.TryGetValue(key, out var pool))
        {
            pool = new MobPool(prefab, transform);
            pools[key] = pool;
        }
        return pool;
    }
}
