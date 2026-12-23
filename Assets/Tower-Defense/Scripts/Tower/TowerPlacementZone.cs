using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Tower placement zone.
/// Owns proximity, progress and modal presentation. BuildingSlot owns the
/// building, purchase validation and the one-action-per-build-phase rule.
///   - Player walks in → progress bar fills over enterDelay.
///   - Fills → opens the scene-wide TowerSelectionModal with this zone's options.
///   - Player leaves zone → modal closes, progress resets.
///   - Player picks a tower in the modal → cost deducted, tower built, zone hides.
///   - A built wall's marker opens gate controls in preparation and combat.
/// </summary>
[DisallowMultipleComponent]
public class TowerPlacementZone : MonoBehaviour
{
    [Header("Options")]
    [Tooltip("Player loadout — set of buildable towers. Single source of truth shared across zones.")]
    [SerializeField] private TowerLoadout loadout;
    [Tooltip("Options used on the first location only; other locations keep the shared loadout.")]
    [SerializeField] private TowerLoadout firstLocationLoadout;
    [Tooltip("Hide this point on the first location without changing its availability on later locations.")]
    [SerializeField] private bool unavailableOnFirstLocation;
    [SerializeField] private BuildSlotType allowedType = BuildSlotType.Defense;
    [Tooltip("Required town hall level for this zone to appear. 0 = available before town hall is built. 1 = after town hall is built. 2 = after first town hall upgrade.")]
    [Min(0)] [SerializeField] private int requiredTownHallLevel = 0;
    [Tooltip("Optional point that must be built before this point becomes available.")]
    [SerializeField] private TowerPlacementZone requiredBuiltZone;

    [Header("Placement")]
    [SerializeField] private float enterDelay = 1.5f;
    [SerializeField] private Transform spawnPoint;

    [Header("Zone")]
    [SerializeField] private float zoneRadius = 2f;
    [SerializeField] private Color idleColor      = new Color(1f, 1f, 1f, 0.4f);
    [SerializeField] private Color highlightColor = new Color(0f, 1f, 0f, 0.6f);
    [SerializeField] private Color buildingColor  = new Color(1f, 0.7f, 0f, 0.6f);

    [Header("Visuals (toggled off during combat)")]
    [Tooltip("Parent GO holding the zone's mesh and collider, hidden during a wave.")]
    [SerializeField] private GameObject visualRoot;

    [Header("Zone Icon")]
    [SerializeField] private Sprite townHallIcon;
    [SerializeField] private Sprite defenseIcon;
    [SerializeField] private Sprite mineIcon;
    [SerializeField] private Sprite barracksIcon;
    [SerializeField] private Sprite wallIcon;

    [SerializeField] private Material constructionProjection;
    [SerializeField] private BuildingUpgradeFeedback upgradeFeedback;

    public bool IsBuilt => Slot.IsBuilt;
    public TowerUpgrade BuiltTower => Slot.BuiltTower;
    public BaseUpgrade BuiltBase => Slot.BuiltBase;
    internal GameObject BuiltObject => slot?.BuiltObject;
    internal bool HasCannon => IsBuilt && slot.BuiltOption?.displayName == "Cannon Turret";
    internal Vector3 BuildingPosition => spawnPoint != null ? spawnPoint.position : transform.position;
    public Transform BuildingAnchor => spawnPoint;
    internal TowerLoadout Loadout => loadout;
    internal BuildSlotType BuildingType => allowedType;
    /// <summary>True after the player has used this zone (built or upgraded) in the current build phase.</summary>
    public bool UsedThisPhase => Slot.UsedThisPhase;
    public bool IsAvailable => CanInteractNow;
    public float PlacementProgress => enterDelay > 0f ? Mathf.Clamp01(enterTimer / enterDelay) : 0f;
    public Sprite ZoneIconSprite => allowedType switch
    {
        BuildSlotType.TownHall => townHallIcon,
        BuildSlotType.Defense => defenseIcon,
        BuildSlotType.Mine => mineIcon,
        BuildSlotType.Barracks => barracksIcon,
        BuildSlotType.Wall => wallIcon,
        _ => null
    };

    public UnityEvent onTowerBuilt;

    private bool playerInZone;
    private bool wasPlayerInZone;
    private PlayerWallet wallet;
    private float enterTimer;
    private bool modalOpenedByMe;
    private Color currentColor;
    private SpriteRenderer worldIcon;
    private SpriteRenderer outsideIcon;
    private bool usingOutside;
    private LineRenderer worldProgressTrack;
    private LineRenderer worldProgressFill;
    private BuildingSlot slot;
    private BuildingUpgradeFeedback currentUpgradeFeedback;
    private WallGate builtGate;
    private bool gateControlsDismissed;
    private PlayerHealth gateUpgradePlayer;
    private LevelSetup levelSetup;
    private bool IsFirstLocation => (levelSetup ??= FindFirstObjectByType<LevelSetup>()) != null &&
        levelSetup.IsFirstLocation;
    private TowerLoadout ActiveLoadout => IsFirstLocation && firstLocationLoadout != null
        ? firstLocationLoadout : loadout;
    private BuildingSlot Slot => slot ??= new BuildingSlot(ActiveLoadout, allowedType,
        requiredTownHallLevel);
    private bool IsBuildPhase => !(IsFirstLocation && unavailableOnFirstLocation) &&
        (WaveSpawner.Instance == null || WaveSpawner.Instance.IsBuildPhase);
    private bool PrerequisiteBuilt => requiredBuiltZone == null ||
        (requiredBuiltZone != this && requiredBuiltZone.IsBuilt);
    private bool CanInteractNow => PrerequisiteBuilt &&
        Slot.CanInteract(IsBuildPhase, GetTownHallLevel());
    private bool MarkerAvailable => builtGate == null ? CanInteractNow :
        builtGate.Health.IsAlive && (WaveSpawner.Instance == null ||
            WaveSpawner.Instance.CurrentPhase is WaveSpawner.Phase.Build or WaveSpawner.Phase.Combat);
    private int BuildingLevel => BuiltBase != null ? BuiltBase.TownHallLevel : (BuiltTower?.CurrentLevel ?? 0) + 1;

    public int GetOptionCost(TowerOption option) => Slot.GetCost(option);

    internal bool TryPlaceInitialBase(int townHallLevel)
    {
        if (allowedType != BuildSlotType.TownHall || !isActiveAndEnabled) return false;
        var anchor = spawnPoint != null ? spawnPoint : transform;
        var building = Slot.PlaceInitialTestBase(anchor.position, anchor.rotation, townHallLevel);
        if (building == null) return false;
        SyncWithPhase();
        return true;
    }

    private void Awake()
    {
        if (allowedType != BuildSlotType.Wall)
            return;
        LevelGridPlacedZone placement = GetComponent<LevelGridPlacedZone>();
        if (placement != null && placement.SourceGrid != null
            && placement.BuildingCells.width > 0 && placement.BuildingCells.height > 0)
            return;
        Debug.LogError("[TowerPlacementZone] Wall zones must be placed with LevelGrid.", this);
        enabled = false;
    }

    private void Start()
    {
        currentColor = idleColor;
        CreateWorldMarker();
        SyncWithPhase();

        if (WaveSpawner.Instance != null)
        {
            WaveSpawner.Instance.onBuildPhaseStarted.AddListener(OnBuildPhase);
            WaveSpawner.Instance.onCombatPhaseStarted.AddListener(OnCombatPhase);
        }

        BaseUpgrade.OnTownHallChanged += OnTownHallChanged;
        Base.OnBaseChanged += OnTownHallChanged;
    }

    private void OnDestroy()
    {
        BaseUpgrade.OnTownHallChanged -= OnTownHallChanged;
        Base.OnBaseChanged -= OnTownHallChanged;

        if (WaveSpawner.Instance != null)
        {
            WaveSpawner.Instance.onBuildPhaseStarted.RemoveListener(OnBuildPhase);
            WaveSpawner.Instance.onCombatPhaseStarted.RemoveListener(OnCombatPhase);
        }
    }

    private void OnDisable()
    {
        CloseModal();
        CancelProgress();
        if (worldIcon != null) worldIcon.enabled = false;
        if (outsideIcon != null) outsideIcon.enabled = false;
        wasPlayerInZone = false;
        gateControlsDismissed = false;
    }

    private void OnEnable()
    {
        if (worldIcon != null) SyncWithPhase();
    }

    private void OnBuildPhase(int nextIdx, int total, int reward)
    {
        Slot.BeginBuildPhase();
        SyncWithPhase();
    }
    private void OnCombatPhase(int idx, int total, int reward)
    {
        SyncWithPhase();
    }

    private void OnTownHallChanged()
    {
        SyncWithPhase();
    }

    private void SyncWithPhase()
    {
        var modal = TowerSelectionModal.Instance;
        if (MarkerAvailable && builtGate != null && modal != null && modal.Owner == this && modal.IsGateControls)
            OpenGateControls();
        else if (!CanInteractNow) CloseModal();
        SetVisualActive(MarkerAvailable);
    }

    internal void ConfigurePlacement(Vector3 position, Quaternion facing, TowerLoadout catalog, int requiredLevel)
    {
        spawnPoint.SetPositionAndRotation(position, facing);
        if (catalog != null) loadout = catalog;
        requiredBuiltZone = null;
        requiredTownHallLevel = requiredLevel;
    }

    public bool IsUnlocked()
    {
        return !(IsFirstLocation && unavailableOnFirstLocation) &&
            PrerequisiteBuilt && Slot.IsUnlocked(GetTownHallLevel());
    }

    // Include previously unlocked types even if their pad is occupied.
    internal void CollectBuildOptions(int coreLevel, Dictionary<GameObject, TowerOption> byPrefab)
    {
        if (!isActiveAndEnabled || (IsFirstLocation && unavailableOnFirstLocation) ||
            !PrerequisiteBuilt || !Slot.IsUnlocked(coreLevel)) return;
        foreach (var option in Slot.GetOptions(coreLevel))
            byPrefab.TryAdd(option.prefab, option);
    }

    private void SetVisualActive(bool on)
    {
        // LevelGrid points use this GameObject as visualRoot. Disabling it would
        // also disable the controller, preventing a later unlock from appearing.
        if (visualRoot != null && visualRoot != gameObject) visualRoot.SetActive(on);
        if (worldIcon != null) worldIcon.enabled = on;
        if (outsideIcon != null) outsideIcon.enabled = on;
        if (!on) CancelProgress();
    }

    private void Update()
    {
        if (!MarkerAvailable)
        {
            CloseModal();
            SetVisualActive(false);
            wasPlayerInZone = false;
            gateControlsDismissed = false;
            return;
        }

        if ((visualRoot != null && visualRoot != gameObject && !visualRoot.activeSelf) ||
            (worldIcon != null && !worldIcon.enabled))
            SetVisualActive(true);

        DetectPlayer();
        if (builtGate != null && modalOpenedByMe && TowerSelectionModal.Instance?.Owner != this)
        {
            CloseModal();
            CancelProgress();
        }

        if (!playerInZone)
        {
            if (modalOpenedByMe) CloseModal();
            if (wasPlayerInZone)
                CancelProgress();

            wasPlayerInZone = false;
            gateControlsDismissed = false;
            currentColor = idleColor;
            return;
        }

        if (!wasPlayerInZone)
            wasPlayerInZone = true;

        if (modalOpenedByMe)
        {
            currentColor = buildingColor;
            UpdateWorldProgress();
            return;
        }

        if (builtGate != null && gateControlsDismissed) return;

        currentColor = highlightColor;
        enterTimer = Mathf.Min(enterDelay, enterTimer + Time.deltaTime);
        UpdateWorldProgress();

        if (enterTimer >= enterDelay)
        {
            // A shared menu belongs to one zone until its interaction ends.
            if (TowerSelectionModal.Instance != null && TowerSelectionModal.Instance.IsOpen) return;
            if (builtGate != null) OpenGateControls();
            else if (IsBuilt) OpenBuiltObjectModal();
            else         OpenModal();
        }
    }

    // Reflect the authored pad across the threshold. This also handles the side entrances.
    private Vector3 OutsidePad
    {
        get
        {
            Vector3 offset = BuildingPosition - transform.position;
            offset.y = 0;
            return transform.position + offset * 2;
        }
    }

    // Reserve the area used by R-07 even before a plot becomes affordable or visible.
    internal bool OverlapsInteraction(Vector3 position, float clearance)
    {
        float radius = zoneRadius + clearance;
        bool Near(Vector3 pad)
        {
            Vector3 delta = position - pad;
            return delta.x * delta.x + delta.z * delta.z < radius * radius;
        }
        return Near(transform.position) || (allowedType == BuildSlotType.Wall && Near(OutsidePad));
    }

    internal bool OverlapsBuildingPlot(Vector3 position, float clearance)
    {
        if (allowedType == BuildSlotType.Wall) return false;
        int cells = allowedType is BuildSlotType.Barracks or BuildSlotType.TownHall ? 2 : 1;
        float halfSize = cells * CampaignLayouts.Cell * .5f + clearance;
        Vector3 offset = BuildingPosition - position;
        return Mathf.Abs(offset.x) < halfSize && Mathf.Abs(offset.z) < halfSize;
    }

    private void SelectGateSide()
    {
        var player = PlayerWallet.Instance;
        if (player == null) return;
        Vector3 position = player.transform.position;
        bool outside = (position - OutsidePad).sqrMagnitude < (position - transform.position).sqrMagnitude;
        if (outside == usingOutside) return;
        usingOutside = outside;
        CloseModal();
        CancelProgress();
        gateControlsDismissed = false;
        wasPlayerInZone = false;
        if (worldProgressTrack == null) return;
        var offset = outside ? transform.InverseTransformPoint(OutsidePad) : Vector3.zero;
        worldProgressTrack.transform.localPosition = worldProgressFill.transform.localPosition =
            offset + Vector3.up * .10f;
    }

    private void DetectPlayer()
    {
        if (builtGate != null) SelectGateSide();
        Collider[] hits = Physics.OverlapSphere(usingOutside ? OutsidePad : transform.position, zoneRadius);
        PlayerWallet foundWallet = null;
        foreach (Collider c in hits)
        {
            var w = c.GetComponentInParent<PlayerWallet>();
            if (w == null) continue;
            var player = w.GetComponentInParent<PlayerHealth>();
            if (player is { IsGhost: true } || (builtGate != null && !builtGate.IsInInteractionRange(player))) continue;
            foundWallet = w;
            break;
        }

        wallet = foundWallet;
        playerInZone = foundWallet != null;
    }

    private void OpenModal()
    {
        if (TowerSelectionModal.Instance == null)
        {
            Debug.LogWarning("[TowerPlacementZone] No TowerSelectionModal in scene.", this);
            CancelProgress();
            return;
        }
        TowerLoadout activeLoadout = ActiveLoadout;
        if (activeLoadout == null || activeLoadout.options == null || activeLoadout.options.Length == 0)
        {
            Debug.LogWarning("[TowerPlacementZone] No loadout assigned or empty.", this);
            CancelProgress();
            return;
        }

        IReadOnlyList<TowerOption> options = Slot.GetOptions(GetTownHallLevel());
        if (options.Count == 0)
        {
            Debug.LogWarning($"[TowerPlacementZone] No build options for slot type {allowedType}.", this);
            CancelProgress();
            return;
        }

        modalOpenedByMe = true;
        TowerSelectionModal.Instance.Open(options, HandleOptionPicked, this);
        modalOpenedByMe = TowerSelectionModal.Instance.Owner == this;
    }

    private void CloseModal()
    {
        if (modalOpenedByMe)
        {
            if (TowerSelectionModal.Instance != null && TowerSelectionModal.Instance.Owner == this)
                TowerSelectionModal.Instance.Close();
        }
        modalOpenedByMe = false;
        gateUpgradePlayer = null;
    }

    private void OpenGateControls()
    {
        DetectPlayer();
        var modal = TowerSelectionModal.Instance;
        if (!playerInZone || !MarkerAvailable || modal == null)
        {
            CloseModal();
            return;
        }
        modal.OpenGateControls(this, builtGate, wallet.GetComponentInParent<PlayerHealth>());
        modalOpenedByMe = true;
        gateControlsDismissed = true;
    }

    internal bool TrySetGateMode(WallGate gate, PlayerHealth player, WallGate.GateMode mode)
    {
        DetectPlayer();
        return isActiveAndEnabled && playerInZone && gate == builtGate && gate.TrySetMode(player, mode);
    }

    internal bool CanUpgradeGate(WallGate gate, PlayerHealth player) =>
        isActiveAndEnabled && CanInteractNow && gate.gameObject == Slot.BuiltObject &&
        gate.IsInInteractionRange(player) && BuiltTower != null &&
        BuiltTower.NextLevelData != null && BuiltTower.IsNextLevelUnlocked;

    internal void OpenGateUpgrade(WallGate gate, PlayerHealth player)
    {
        DetectPlayer();
        if (!playerInZone || !CanUpgradeGate(gate, player)) return;
        gateUpgradePlayer = player;
        OpenBuiltObjectModal();
        if (!modalOpenedByMe) gateUpgradePlayer = null;
    }

    private void OpenBuiltObjectModal()
    {
        var modal = TowerSelectionModal.Instance;
        if (modal == null || Slot.BuiltOption == null || !CanInteractNow) return;
        // Buildings without an upgrade component have a single inspectable level.
        int? cost = BuiltBase != null ? BuiltBase.NextLevelData?.upgradeCost : BuiltTower?.NextLevelData?.upgradeCost;
        if (!cost.HasValue && Slot.BuiltObject != null && Slot.BuiltObject.TryGetComponent<WallGate>(out _))
            return;
        bool unlocked = BuiltBase != null || (BuiltTower != null && BuiltTower.IsNextLevelUnlocked);
        modal.OpenUpgrade(Slot.BuiltOption, BuildingLevel, cost, unlocked, TryUpgradeBuilding, this);
        modalOpenedByMe = modal.Owner == this;
    }
    private bool TryUpgradeBuilding()
    {
        if (gateUpgradePlayer == null) DetectPlayer();
        bool inRange = gateUpgradePlayer != null
            ? Slot.BuiltObject != null && Slot.BuiltObject.TryGetComponent(out WallGate gate) &&
                CanUpgradeGate(gate, gateUpgradePlayer)
            : playerInZone;
        if (!isActiveAndEnabled || !inRange)
        {
            CloseModal();
            return false;
        }
        bool upgraded = Slot.TryUpgrade(IsBuildPhase && PrerequisiteBuilt, GetTownHallLevel());
        if (upgraded)
        {
            modalOpenedByMe = false;
            gateUpgradePlayer = null;
            SyncWithPhase();
            if (upgradeFeedback != null && Slot.BuiltObject != null)
            {
                if (currentUpgradeFeedback != null)
                {
                    currentUpgradeFeedback.gameObject.SetActive(false);
                    Destroy(currentUpgradeFeedback.gameObject);
                }
                currentUpgradeFeedback = Instantiate(upgradeFeedback);
                currentUpgradeFeedback.Play(Slot.BuiltObject.transform, BuildingLevel);
            }
        }
        return upgraded;
    }

    private void CancelProgress()
    {
        enterTimer = 0f;
        if (worldProgressTrack != null) worldProgressTrack.enabled = false;
        if (worldProgressFill != null) worldProgressFill.enabled = false;
    }

    private void CreateWorldMarker()
    {
        Sprite icon = ZoneIconSprite;
        if (icon == null) return;

        var iconObject = new GameObject("Building point icon");
        iconObject.transform.SetParent(transform, false);
        iconObject.transform.localPosition = Vector3.up * 0.04f;
        iconObject.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        worldIcon = iconObject.AddComponent<SpriteRenderer>();
        worldIcon.sprite = icon;
        worldIcon.sortingOrder = 10;

        worldProgressTrack = CreateWorldRing("Building point progress track", 0.07f,
            new Color(0.04f, 0.16f, 0.22f, 0.9f), 11);
        worldProgressFill = CreateWorldRing("Building point progress fill", 0.10f,
            new Color(0.51f, 1f, 0.88f, 1f), 12);
        worldProgressTrack.positionCount = 65;
        for (int i = 0; i < 65; i++)
            worldProgressTrack.SetPosition(i, RingPoint(i / 64f));
        worldProgressTrack.enabled = false;
        worldProgressFill.enabled = false;
    }

    private LineRenderer CreateWorldRing(string ringName, float width, Color color, int order)
    {
        var ringObject = new GameObject(ringName);
        ringObject.transform.SetParent(transform, false);
        ringObject.transform.localPosition = Vector3.up * 0.10f;
        ringObject.transform.rotation = Quaternion.identity;
        var ring = ringObject.AddComponent<LineRenderer>();
        ring.sharedMaterial = worldIcon.sharedMaterial;
        ring.useWorldSpace = false;
        ring.widthMultiplier = width;
        ring.startColor = color;
        ring.endColor = color;
        ring.sortingOrder = order;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        return ring;
    }

    private void UpdateWorldProgress()
    {
        if (worldProgressTrack == null) return;
        worldProgressTrack.enabled = true;
        float progress = PlacementProgress;
        worldProgressFill.enabled = progress > 0f;
        if (!worldProgressFill.enabled) return;
        int count = Mathf.Max(2, Mathf.CeilToInt(progress * 64f) + 1);
        worldProgressFill.positionCount = count;
        for (int i = 0; i < count; i++)
            worldProgressFill.SetPosition(i, RingPoint(progress * i / (count - 1)));
    }

    private static Vector3 RingPoint(float fraction)
    {
        float angle = fraction * Mathf.PI * 2f;
        return new Vector3(Mathf.Sin(angle) * 1.39f, 0f, Mathf.Cos(angle) * 1.39f);
    }

    private void HandleOptionPicked(TowerOption opt)
    {
        modalOpenedByMe = false;
        DetectPlayer();
        if (!isActiveAndEnabled || !playerInZone) return;

        LevelGridPlacedZone gridPlacement = null;
        if (opt.slotType == BuildSlotType.Wall)
        {
            gridPlacement = GetComponent<LevelGridPlacedZone>();
            if (gridPlacement == null || gridPlacement.SourceGrid == null
                || opt.prefab.GetComponent<WallSpan>() == null)
            {
                Debug.LogError("[TowerPlacementZone] A wall needs a LevelGrid placement and a WallSpan prefab.", this);
                return;
            }
        }

        Vector3 pos = spawnPoint != null ? spawnPoint.position : transform.position;
        Quaternion rot = spawnPoint != null ? spawnPoint.rotation : transform.rotation;

        if (!isActiveAndEnabled || !Slot.TryBuild(opt, wallet, IsBuildPhase && PrerequisiteBuilt,
                GetTownHallLevel(), pos, rot, out GameObject building))
            return;

        if (gridPlacement != null)
        {
            RectInt cells = gridPlacement.BuildingCells;
            building.GetComponent<WallSpan>().Configure(Mathf.Max(cells.width, cells.height),
                gridPlacement.SourceGrid.CellSize, gridPlacement.WallGateCells, gridPlacement.WallPassageWidth,
                gridPlacement.WallPerimeterFloor);
        }

        GraphicsMaterialProfiles.Apply(building);
        if (allowedType is BuildSlotType.Defense or BuildSlotType.Mine or BuildSlotType.Barracks)
            building.GetComponentInChildren<TowerHealth>()?.SetRestorationProjection(constructionProjection);
        if (allowedType == BuildSlotType.Wall && building.TryGetComponent(out WallGate gate))
        {
            builtGate = gate;
            if (worldIcon != null)
            {
                outsideIcon = Instantiate(worldIcon, transform);
                outsideIcon.name = "Outside gate icon";
                outsideIcon.transform.position = OutsidePad + (worldIcon.transform.position - transform.position);
            }
            gate.SetRestorationProjection(constructionProjection);
            gateControlsDismissed = true;
            CancelProgress();
        }
        if (wallSector != null && !wallSector.activeSelf)
        {
            wallSector.SetActive(true);
            if (constructionProjection != null)
                wallSector.AddComponent<BuildingProjection>().PlayPerimeter(constructionProjection);
        }
        PlayBuildingSpawnAnimation(building);
        PlayConstructionSound(building.transform);
        SyncWithPhase();
        onTowerBuilt?.Invoke();
    }

    private void PlayConstructionSound(Transform building)
    {
        TowerLoadout activeLoadout = ActiveLoadout;
        TowerLoadout soundLoadout = activeLoadout != null && activeLoadout.ConstructionSound != null
            ? activeLoadout
            : loadout;
        AudioClip clip = soundLoadout != null ? soundLoadout.ConstructionSound : null;
        if (clip == null) return;

        var emitter = new GameObject("Construction sound");
        emitter.transform.SetParent(building, false);
        var audioSource = emitter.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.clip = clip;
        audioSource.outputAudioMixerGroup = soundLoadout.ConstructionAudioGroup;
        audioSource.priority = 72;
        audioSource.spatialBlend = 0.3f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
        audioSource.minDistance = 14f;
        audioSource.maxDistance = 38f;
        audioSource.dopplerLevel = 0f;
        audioSource.Play();
        Destroy(emitter, clip.length);
    }

    private GameObject wallSector;
    internal void SetWallSector(GameObject sector) => wallSector = sector;

    private void PlayBuildingSpawnAnimation(GameObject builtObject)
    {
        if (builtObject == null)
            return;

        if (constructionProjection != null)
        {
            builtObject.AddComponent<BuildingProjection>().Play(constructionProjection, allowedType);
            return;
        }

        if (builtObject.TryGetComponent(out WallSpan wall))
        {
            wall.PlayBuildReveal();
            return;
        }

        BuildingSpawnAnimation animation = builtObject.GetComponentInChildren<BuildingSpawnAnimation>();
        if (animation == null)
            animation = builtObject.AddComponent<BuildingSpawnAnimation>();

        animation.Play(animation.transform.position);
    }

    private static int GetTownHallLevel()
    {
        if (BaseUpgrade.Instance != null)
            return BaseUpgrade.Instance.TownHallLevel;

        return Base.Instance != null ? 1 : 0;
    }

    private void OnDrawGizmos()
    {
        Color c = Application.isPlaying ? currentColor : idleColor;
        Gizmos.color = c;
        Gizmos.DrawSphere(transform.position, zoneRadius);

        Gizmos.color = new Color(c.r, c.g, c.b, 1f);
        Gizmos.DrawWireSphere(transform.position, zoneRadius);
    }
}
