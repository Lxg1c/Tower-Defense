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
    private int unitMask;
    private NavMeshLinkInstance passageLink;
    private BoxCollider body;
    private BoxCollider leftSide;
    private BoxCollider rightSide;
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

    internal TowerHealth Health { get; private set; }
    internal GateMode Mode { get; private set; }
    internal bool IsOpenPassageBarrier(Collider collider) => passageOpen && collider == body;
    internal float OpeningWidthRatio => openingWidthRatio;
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
            unitMask = friendlyMask | LayerMask.GetMask("Enemy");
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
        ConfigureSide(ref leftSide, wallMin, passageCenter - passageWidth * 0.5f);
        ConfigureSide(ref rightSide, passageCenter + passageWidth * 0.5f, wallMax);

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
        RefreshLink();
        if (fallRoutine != null) StopCoroutine(fallRoutine);
        if (standing)
        {
            fallRoutine = null;
            progress = 0f;
            SetDoorPositions();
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
        if (!CanInteract(player) || DistanceToPlayerSquared(player) > InteractionDistance * InteractionDistance)
            return false;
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

    private bool CanInteract(PlayerHealth player) =>
        isActiveAndEnabled && standing && body != null && Health.IsAlive &&
        player != null && player.IsAlive && !player.IsGhost && player.gameObject.scene == gameObject.scene;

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
                friendlyMask, QueryTriggerInteraction.Ignore);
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

    private void OnDisable()
    {
        activeGates.Remove(this);
        if (Health != null) Health.onHealthChanged.RemoveListener(ShowHit);
        if (passageLink.valid) passageLink.Remove();
        SetPassageOpen(false);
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
        Vector3 leftStart = leftDoor.localPosition;
        Vector3 rightStart = rightDoor.localPosition;
        float elapsed = 0f;
        while (elapsed < fallDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fallDuration);
            float fall = t * t;
            Quaternion tilt = Quaternion.AngleAxis(-89f * fall, Vector3.right);
            Vector3 landing = Vector3.back * (.62f * fall) + Vector3.up * (.09f * fall);
            leftDoor.SetLocalPositionAndRotation(leftStart + landing + Vector3.left * (.14f * t), tilt * leftRotation);
            rightDoor.SetLocalPositionAndRotation(rightStart + landing + Vector3.right * (.14f * t), tilt * rightRotation);
            yield return null;
        }
        fallRoutine = null;
    }

    private void SetPassageOpen(bool value)
    {
        int mask = !value ? 0 : Mode == GateMode.LockedOpen ? unitMask : friendlyMask;
        if ((passageOpen == value && passageMask == mask) || body == null) return;

        passageOpen = value;
        passageMask = mask;
        body.excludeLayers = closedExclusions.value | mask;
        SetSideEnabled(leftSide, value);
        SetSideEnabled(rightSide, value);
    }

    private void SetSideEnabled(BoxCollider side, bool open)
    {
        if (side == null) return;
        side.excludeLayers = ~passageMask | closedExclusions.value;
        side.enabled = open && side.size.x > 0.001f;
    }

    private void ConfigureSide(ref BoxCollider side, float min, float max)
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
    }
}
