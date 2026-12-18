using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Controls passage and visual damage for the doors of a built wall.</summary>
[DisallowMultipleComponent]
public sealed class WallGate : MonoBehaviour
{
    internal const string NavigationArea = "Allied Gate";
    private const float InteractionDistance = 4f;
    private const float BreachApproachDistance = 11f;
    private const float BreachFlankWidth = 2f;
    private const float DebrisHoldTime = 0.8f;
    private const float DebrisSinkTime = 0.35f;
    internal static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private static readonly HashSet<WallGate> activeGates = new();

    internal enum GateMode { Automatic, LockedClosed, LockedOpen }

    [System.Serializable]
    private struct DamageStage
    {
        public GameObject left;
        public GameObject right;

        public void SetVisible(bool visible)
        {
            if (left != null) left.SetActive(visible);
            if (right != null) right.SetActive(visible);
        }
    }

    [SerializeField] private Transform visual;
    [SerializeField] private Transform mount;
    [SerializeField] private Transform leftDoor;
    [SerializeField] private Transform rightDoor;
    [SerializeField] private MeshRenderer leftWallSection;
    [SerializeField] private MeshRenderer rightWallSection;
    [SerializeField, Min(0f)] private float slideDistance = 0.8f;
    [SerializeField, Min(0f)] private float approachDistance = 3.2f;
    [SerializeField, Min(0.01f)] private float openingTime = 0.2f;
    [SerializeField, Range(0.1f, 1f)] private float openingWidthRatio = 0.86f;
    [SerializeField, Min(0.1f)] private float fallDuration = 0.68f;
    [SerializeField] private GameObject impactSparks;
    [SerializeField] private DamageStage[] damageStages = System.Array.Empty<DamageStage>();

    private int friendlyMask;
    private int enemyMask;
    private int unitMask;
    private Collider[] enemiesNearEntrance = new Collider[16];
    private NavMeshLinkInstance passageLink;
    private BoxCollider body;
    private BoxCollider leftSide;
    private BoxCollider rightSide;
    private NavMeshObstacle leftSideObstacle;
    private NavMeshObstacle rightSideObstacle;
    private MeshRenderer coveredSection;
    private LayerMask closedExclusions;
    private Vector3 leftClosed;
    private Vector3 rightClosed;
    private Quaternion leftRotation;
    private Quaternion rightRotation;
    private Quaternion leftWallRotation;
    private Quaternion rightWallRotation;
    private Coroutine fallRoutine;
    private float passageCenter;
    private float passageWidth;
    private float progress;
    private bool capturedDoors;
    private bool standing = true;
    private bool passageOpen;
    private int passageMask;
    private float lastHealth;
    private float nextSparks;
    private Renderer leftLight;
    private Renderer rightLight;
    private MaterialPropertyBlock lightProperties;
    private Color automaticLight;
    private Material restorationProjection;

    internal void SetRestorationProjection(Material projection) => restorationProjection = projection;

    internal TowerHealth Health { get; private set; }
    internal Vector3 BreachCenter => leftLight != null && rightLight != null
        ? (leftLight.bounds.center + rightLight.bounds.center) * .5f : transform.position;
    internal GateMode Mode { get; private set; }
    internal bool IsOpenPassageBarrier(Collider collider) => passageOpen && collider == body;
    internal bool CanBeAttacked => standing && body != null && !passageOpen && Mode != GateMode.LockedOpen;
    internal float OpeningWidthRatio => openingWidthRatio;
    internal Vector3 PowerConnection => rightWallSection.bounds.center;
    internal bool HasWallSections => mount != null && mount.parent == transform &&
        visual != null && visual.parent == mount && leftDoor != null && rightDoor != null &&
        leftDoor != rightDoor && leftDoor.IsChildOf(visual) && rightDoor.IsChildOf(visual) &&
        leftWallSection != null && rightWallSection != null && leftWallSection != rightWallSection &&
        leftWallSection.transform.parent == mount && rightWallSection.transform.parent == mount &&
        leftWallSection.enabled && rightWallSection.enabled &&
        leftWallSection.gameObject.activeSelf && rightWallSection.gameObject.activeSelf;

    private void Awake()
    {
        Health = GetComponent<TowerHealth>();
        leftLight = leftDoor != null ? leftDoor.GetComponent<Renderer>() : null;
        rightLight = rightDoor != null ? rightDoor.GetComponent<Renderer>() : null;
        if (leftLight != null && leftLight.sharedMaterial != null && leftLight.sharedMaterial.HasProperty(EmissionColor))
            automaticLight = leftLight.sharedMaterial.GetColor(EmissionColor);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetActiveGates() => activeGates.Clear();

    private void OnEnable()
    {
        activeGates.Add(this);
        lastHealth = Health.CurrentHealth;
        Health.onHealthChanged.AddListener(ShowHit);
        UpdateDamageMarks(lastHealth);
        UpdateModeLights();
        RefreshLink();
        SetLeavesVisible(standing);
    }

    private void RefreshLink()
    {
        if (passageLink.valid) passageLink.Remove();
        if (!Application.isPlaying || body == null || !standing || !isActiveAndEnabled ||
            Mode == GateMode.LockedClosed || (Mode == GateMode.LockedOpen && !passageOpen))
            return;

        string areaName = Mode == GateMode.LockedOpen ? "Walkable" : NavigationArea;
        int area = NavMesh.GetAreaFromName(areaName);
        if (area < 0)
        {
            Debug.LogError($"[WallGate] Missing navigation area '{areaName}'.", this);
            return;
        }

        float distanceFromCenter = body.size.z * 0.5f + 1.2f;
        Vector3 floor = new(passageCenter, body.center.y - body.size.y * 0.5f, body.center.z);
        var link = new NavMeshLinkData
        {
            startPosition = transform.TransformPoint(floor - Vector3.forward * distanceFromCenter),
            endPosition = transform.TransformPoint(floor + Vector3.forward * distanceFromCenter),
            width = Mathf.Max(0f, passageWidth * transform.lossyScale.x - 1f),
            bidirectional = true,
            area = area,
            costModifier = -1
        };
        passageLink = NavMesh.AddLink(link);
    }

    internal void DetachVisual()
    {
        if (coveredSection != null) coveredSection.enabled = true;
    }

    internal void Configure(Transform section, BoxCollider wallBody, float sectionWidth, Quaternion facade)
    {
        if (!capturedDoors)
        {
            friendlyMask = LayerMask.GetMask("Player", "Ally");
            enemyMask = LayerMask.GetMask("Enemy");
            unitMask = friendlyMask | enemyMask;
            leftClosed = leftDoor.localPosition;
            rightClosed = rightDoor.localPosition;
            leftRotation = leftDoor.localRotation;
            rightRotation = rightDoor.localRotation;
            leftWallRotation = leftWallSection.transform.localRotation;
            rightWallRotation = rightWallSection.transform.localRotation;
            capturedDoors = true;
        }
        SetPassageOpen(false);
        body = wallBody;
        closedExclusions = body.excludeLayers;
        progress = standing ? 0f : 1f;
        passageCenter = section.localPosition.x;
        passageWidth = sectionWidth * OpeningWidthRatio;
        float wallMin = body.center.x - body.size.x * 0.5f;
        float wallMax = body.center.x + body.size.x * 0.5f;
        ConfigureSide(ref leftSide, ref leftSideObstacle, wallMin, passageCenter - passageWidth * 0.5f);
        ConfigureSide(ref rightSide, ref rightSideObstacle, passageCenter + passageWidth * 0.5f, wallMax);
        SyncSides();

        visual.gameObject.SetActive(true);
        coveredSection = section.GetComponent<MeshRenderer>();
        if (coveredSection != null) coveredSection.enabled = false;
        FollowSection(section);
        leftWallSection.transform.localRotation = leftWallRotation * facade;
        rightWallSection.transform.localRotation = rightWallRotation * facade;
        SetDoorPositions();
        RefreshLink();
    }

    internal void FollowSection(Transform section)
    {
        if (coveredSection == null || coveredSection.transform != section) return;
        mount.SetLocalPositionAndRotation(section.localPosition, section.localRotation);
        mount.localScale = section.localScale;
    }

    internal void SetStanding(bool value)
    {
        if (standing == value) return;
        standing = value;
        if (body == null) return;
        SetPassageOpen(false);
        SyncSides();
        RefreshLink();
        if (fallRoutine != null) StopCoroutine(fallRoutine);
        if (standing)
        {
            fallRoutine = null;
            SetLeavesVisible(true);
            progress = 0f;
            SetDoorPositions();
            if (restorationProjection != null)
            {
                if (!TryGetComponent(out BuildingProjection projection))
                    projection = gameObject.AddComponent<BuildingProjection>();
                projection.PlayGate(restorationProjection, leftLight, rightLight);
            }
        }
        else
        {
            SpawnSparks(2.2f);
            fallRoutine = StartCoroutine(Fall());
        }
    }

    internal bool TryCycleMode(PlayerHealth player)
    {
        GateMode next = Mode switch
        {
            GateMode.Automatic => GateMode.LockedClosed,
            GateMode.LockedClosed => GateMode.LockedOpen,
            _ => GateMode.Automatic
        };
        return TrySetMode(player, next);
    }

    internal bool TrySetMode(PlayerHealth player, GateMode mode)
    {
        if (!IsInInteractionRange(player)) return false;
        if (Mode == mode) return true;

        Mode = mode;
        // Moving from manual open to automatic re-enables enemy collisions immediately.
        SetPassageOpen(passageOpen && Mode != GateMode.LockedClosed);
        RefreshLink();
        UpdateModeLights();
        return true;
    }

    internal static WallGate FindNearby(PlayerHealth player)
    {
        WallGate nearby = null;
        float nearestSqr = InteractionDistance * InteractionDistance;
        foreach (WallGate gate in activeGates)
        {
            if (!gate.CanInteract(player)) continue;
            float distanceSqr = gate.DistanceToPlayerSquared(player);
            if (distanceSqr > nearestSqr) continue;
            nearby = gate;
            nearestSqr = distanceSqr;
        }
        return nearby;
    }

    internal static WallGate FindEnemyBreach(MobCore mob, Damageable desiredTarget)
    {
        WallGate nearest = null;
        float distance = float.PositiveInfinity;
        foreach (var gate in activeGates)
        {
            if (!gate.CanBreachFrom(mob)) continue;
            if (desiredTarget is PlayerHealth player && gate.IsOutside(player.transform.position)) continue;
            float gap = (mob.transform.position - gate.GetBreachPoint(mob.transform.position)).sqrMagnitude;
            if (gap >= distance) continue;
            nearest = gate;
            distance = gap;
        }
        return nearest;
    }

    internal bool CanBreachFrom(MobCore mob)
    {
        if (!isActiveAndEnabled || !CanBeAttacked || !Health.IsTargetable ||
            mob.gameObject.scene != gameObject.scene || !IsOutside(mob.transform.position)) return false;
        float range = Mathf.Min(BreachApproachDistance, mob.AwarenessRadius);
        return (GetBreachPoint(mob.transform.position) - mob.transform.position).sqrMagnitude <= range * range;
    }

    internal Vector3 GetBreachPoint(Vector3 position)
    {
        if (body == null) return transform.position;
        Vector3 local = transform.InverseTransformPoint(position);
        Vector3 half = body.size * 0.5f;
        float halfFrontage = passageWidth * 0.5f + BreachFlankWidth / transform.lossyScale.x;
        local.x = Mathf.Clamp(local.x, Mathf.Max(body.center.x - half.x, passageCenter - halfFrontage),
            Mathf.Min(body.center.x + half.x, passageCenter + halfFrontage));
        local.y = Mathf.Clamp(local.y, body.center.y - half.y, body.center.y + half.y);
        local.z = body.center.z + half.z * OutsideSign;
        return transform.TransformPoint(local);
    }

    internal Vector3 GetBreachDestination(MobCore mob, Vector3 contact) =>
        contact + transform.forward * (OutsideSign * mob.Agent.radius);

    private bool IsOutside(Vector3 position) =>
        (transform.InverseTransformPoint(position).z - body.center.z) * OutsideSign > 0f;

    private float OutsideSign
    {
        get
        {
            var core = Base.Instance;
            return core != null && core.gameObject.scene == gameObject.scene &&
                transform.InverseTransformPoint(core.transform.position).z > body.center.z ? -1f : 1f;
        }
    }

    private bool CanInteract(PlayerHealth player) =>
        isActiveAndEnabled && standing && body != null && Health.IsAlive &&
        player != null && player.IsAlive && !player.IsGhost && player.gameObject.scene == gameObject.scene;

    internal bool IsInInteractionRange(PlayerHealth player) =>
        CanInteract(player) && DistanceToPlayerSquared(player) <= InteractionDistance * InteractionDistance;

    private float DistanceToPlayerSquared(PlayerHealth player)
    {
        Vector3 center = body.center;
        center.x = passageCenter;
        return (player.transform.position - transform.TransformPoint(center)).sqrMagnitude;
    }

    private void UpdateModeLights()
    {
        Color color = Mode switch
        {
            GateMode.LockedClosed => new Color(2.4f, .036f, .024f),
            GateMode.LockedOpen => new Color(.07f, 1.45f, .21f),
            _ => automaticLight
        };
        lightProperties ??= new MaterialPropertyBlock();
        ApplyLight(leftLight, color);
        ApplyLight(rightLight, color);
    }

    private void ApplyLight(Renderer light, Color color)
    {
        if (light == null) return;
        light.GetPropertyBlock(lightProperties);
        lightProperties.SetColor(EmissionColor, color);
        light.SetPropertyBlock(lightProperties);
    }

    private void FixedUpdate()
    {
        if (!standing || body == null) return;

        bool open = Mode == GateMode.LockedOpen;
        if (Mode == GateMode.Automatic)
        {
            Vector3 center = body.center;
            center.x = passageCenter;
            Vector3 halfSize = new(passageWidth * 0.5f, body.size.y * 0.5f, approachDistance);
            open = Physics.CheckBox(transform.TransformPoint(center),
                Vector3.Scale(halfSize, transform.lossyScale), transform.rotation,
                friendlyMask, QueryTriggerInteraction.Ignore) && !HasGroundEnemiesNearEntrance(center, halfSize);
        }

        float next = Mathf.MoveTowards(progress, open ? 1f : 0f, Time.fixedDeltaTime / openingTime);
        if (next != progress)
        {
            progress = next;
            SetDoorPositions();
        }
        bool previousPassageOpen = passageOpen;
        SetPassageOpen(Mode != GateMode.LockedClosed && progress >= 0.85f);
        if (Mode == GateMode.LockedOpen && previousPassageOpen != passageOpen)
            RefreshLink();
    }

    private bool HasGroundEnemiesNearEntrance(Vector3 center, Vector3 halfSize)
    {
        halfSize.x += BreachFlankWidth / transform.lossyScale.x;
        halfSize.z += 2f / transform.lossyScale.z;
        Vector3 position = transform.TransformPoint(center);
        Vector3 extents = Vector3.Scale(halfSize, transform.lossyScale);
        int count;
        while ((count = Physics.OverlapBoxNonAlloc(position, extents, enemiesNearEntrance, transform.rotation,
                   enemyMask, QueryTriggerInteraction.Ignore)) == enemiesNearEntrance.Length)
            System.Array.Resize(ref enemiesNearEntrance, enemiesNearEntrance.Length * 2);

        for (int i = 0; i < count; i++)
        {
            var collider = enemiesNearEntrance[i];
            if (collider.GetComponentInParent<MobCore>() is { NavigationModifier: DefaultNav, Health: { IsAlive: true } } mob &&
                IsOutside(mob.transform.position)) return true;
        }
        return false;
    }

    private void OnDisable()
    {
        activeGates.Remove(this);
        if (Health != null) Health.onHealthChanged.RemoveListener(ShowHit);
        if (passageLink.valid) passageLink.Remove();
        SetPassageOpen(false);
        if (fallRoutine != null)
        {
            StopCoroutine(fallRoutine);
            fallRoutine = null;
        }
    }

    private void ShowHit(float hp)
    {
        UpdateDamageMarks(hp);
        if (hp > 0f && hp < lastHealth && body != null && Time.time >= nextSparks)
        {
            SpawnSparks(1.25f);
            nextSparks = Time.time + 0.2f;
        }
        lastHealth = hp;
    }

    private void UpdateDamageMarks(float hp)
    {
        float remaining = hp / Health.MaxHealth;
        int visibleStages = remaining < 1f ? 1 : 0;
        if (remaining <= 0.5f) visibleStages++;
        if (remaining <= 0.25f) visibleStages++;
        for (int i = 0; i < damageStages.Length; i++)
            damageStages[i].SetVisible(i < visibleStages);
    }

    private void SpawnSparks(float scale)
    {
        if (impactSparks == null) return;
        Vector3 position = transform.TransformPoint(new Vector3(passageCenter, body.center.y,
            body.center.z + body.size.z * 0.5f));
        var sparks = Instantiate(impactSparks, position, transform.rotation);
        sparks.transform.localScale *= scale;
    }

    private void SetDoorPositions()
    {
        float shift = slideDistance * Mathf.SmoothStep(0f, 1f, progress);
        leftDoor.SetLocalPositionAndRotation(leftClosed - Vector3.right * shift, leftRotation);
        rightDoor.SetLocalPositionAndRotation(rightClosed + Vector3.right * shift, rightRotation);
    }

    private IEnumerator Fall()
    {
        var leftStart = new Pose(leftDoor.position, leftDoor.rotation);
        var rightStart = new Pose(rightDoor.position, rightDoor.rotation);
        Vector3 inward = Vector3.ProjectOnPlane(-OutsideSign * transform.forward, Vector3.up).normalized;
        Vector3 tiltAxis = Vector3.Cross(Vector3.up, inward);
        Vector3 leftPivot = GetFallPivot(leftLight, inward);
        Vector3 rightPivot = GetFallPivot(rightLight, inward);
        float ground = transform.TransformPoint(body.center - Vector3.up * (body.size.y * 0.5f)).y;
        float elapsed = 0f;
        while (elapsed < fallDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fallDuration);
            float fall = t * t;
            Quaternion tilt = Quaternion.AngleAxis(90f * fall, tiltAxis);
            ApplyFall(leftDoor, leftStart, leftPivot, tilt, fall);
            ApplyFall(rightDoor, rightStart, rightPivot, tilt, fall);
            yield return null;
        }
        yield return new WaitForSeconds(DebrisHoldTime);

        Vector3 leftLanding = leftDoor.localPosition;
        Vector3 rightLanding = rightDoor.localPosition;
        float top = Mathf.Max(leftLight.bounds.max.y, rightLight.bounds.max.y);
        Vector3 sink = visual.InverseTransformVector(Vector3.down * Mathf.Max(.2f, top - ground + .15f));
        elapsed = 0f;
        while (elapsed < DebrisSinkTime)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / DebrisSinkTime);
            leftDoor.localPosition = leftLanding + sink * t;
            rightDoor.localPosition = rightLanding + sink * t;
            yield return null;
        }
        SetLeavesVisible(false);
        fallRoutine = null;

        void ApplyFall(Transform door, Pose start, Vector3 pivot, Quaternion tilt, float progress)
        {
            Vector3 settle = Vector3.down * (Mathf.Max(0f, pivot.y - ground) * progress);
            door.SetPositionAndRotation(pivot + tilt * (start.position - pivot) + settle, tilt * start.rotation);
        }
    }

    private void SetLeavesVisible(bool visible)
    {
        if (leftDoor != null) leftDoor.gameObject.SetActive(visible);
        if (rightDoor != null) rightDoor.gameObject.SetActive(visible);
    }

    private static Vector3 GetFallPivot(Renderer leaf, Vector3 inward)
    {
        Transform door = leaf.transform;
        Bounds local = leaf.localBounds;
        Vector3 center = door.TransformPoint(local.center);
        center.y = leaf.bounds.min.y;
        float halfDepth = Mathf.Abs(Vector3.Dot(inward, door.TransformVector(Vector3.right * local.extents.x))) +
            Mathf.Abs(Vector3.Dot(inward, door.TransformVector(Vector3.up * local.extents.y))) +
            Mathf.Abs(Vector3.Dot(inward, door.TransformVector(Vector3.forward * local.extents.z)));
        return center + inward * halfDepth;
    }

    private void SetPassageOpen(bool value)
    {
        int mask = !value ? 0 : Mode == GateMode.LockedOpen ? unitMask : friendlyMask;
        if ((passageOpen == value && passageMask == mask) || body == null) return;

        passageOpen = value;
        passageMask = mask;
        body.excludeLayers = closedExclusions.value | mask;
        SyncSides();
    }

    private void SyncSides()
    {
        SyncSide(leftSide, leftSideObstacle);
        SyncSide(rightSide, rightSideObstacle);
    }

    private void SyncSide(BoxCollider side, NavMeshObstacle obstacle)
    {
        if (side == null) return;
        side.excludeLayers = standing ? ~passageMask | closedExclusions.value : closedExclusions.value;
        side.enabled = (!standing || passageOpen) && side.size.x > 0.001f;
        if (obstacle != null) obstacle.enabled = !standing && side.enabled;
    }

    private void ConfigureSide(ref BoxCollider side, ref NavMeshObstacle obstacle, float min, float max)
    {
        if (side == null)
        {
            if (max - min <= 0.001f) return;
            side = gameObject.AddComponent<BoxCollider>();
            side.layerOverridePriority = body.layerOverridePriority + 1;
        }
        side.enabled = false;
        Vector3 size = body.size;
        size.x = Mathf.Max(0f, max - min);
        side.size = size;
        Vector3 center = body.center;
        center.x = (max + min) * 0.5f;
        side.center = center;
        if (!Application.isPlaying) return;
        if (obstacle == null)
        {
            var obstacleObject = new GameObject("Wall beside gate (navigation)");
            obstacleObject.SetActive(false);
            obstacleObject.transform.SetParent(transform, false);
            obstacle = obstacleObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;
        }
        obstacle.center = center;
        obstacle.size = size;
        obstacle.enabled = false;
        obstacle.gameObject.SetActive(true);
    }
}
