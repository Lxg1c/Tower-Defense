using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Controls the doors of a built wall and lets friendly units through.</summary>
[DisallowMultipleComponent]
public sealed class WallGate : MonoBehaviour
{
    internal const string NavigationArea = "Allied Gate";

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

    private int friendlyMask;
    private NavMeshLinkInstance friendlyLink;
    private BoxCollider body;
    private BoxCollider leftSide;
    private BoxCollider rightSide;
    private MeshRenderer coveredSection;
    private LayerMask closedExclusions;
    private Vector3 leftClosed;
    private Vector3 rightClosed;
    private Quaternion leftRotation;
    private Quaternion rightRotation;
    private Coroutine fallRoutine;
    private float passageCenter;
    private float passageWidth;
    private float progress;
    private bool capturedDoors;
    private bool standing = true;
    private bool passageOpen;
    private float lastHealth;
    private float nextSparks;

    internal TowerHealth Health { get; private set; }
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
    }

    private void OnEnable()
    {
        lastHealth = Health.CurrentHealth;
        Health.onHealthChanged.AddListener(ShowHit);
        RefreshLink();
    }

    private void RefreshLink()
    {
        if (friendlyLink.valid) friendlyLink.Remove();
        if (!Application.isPlaying || body == null || !standing || !isActiveAndEnabled) return;

        int area = NavMesh.GetAreaFromName(NavigationArea);
        if (area < 0)
        {
            Debug.LogError($"[WallGate] Missing navigation area '{NavigationArea}'.", this);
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
        friendlyLink = NavMesh.AddLink(link);
    }

    internal void DetachVisual()
    {
        if (coveredSection != null) coveredSection.enabled = true;
    }

    internal void Configure(Transform section, BoxCollider wallBody, float cellSize)
    {
        if (!capturedDoors)
        {
            friendlyMask = LayerMask.GetMask("Player", "Ally");
            leftClosed = leftDoor.localPosition;
            rightClosed = rightDoor.localPosition;
            leftRotation = leftDoor.localRotation;
            rightRotation = rightDoor.localRotation;
            capturedDoors = true;
        }
        SetPassageOpen(false);
        body = wallBody;
        closedExclusions = body.excludeLayers;
        progress = standing ? 0f : 1f;
        passageCenter = section.localPosition.x;
        passageWidth = cellSize * openingWidthRatio;
        float wallMin = body.center.x - body.size.x * 0.5f;
        float wallMax = body.center.x + body.size.x * 0.5f;
        ConfigureSide(ref leftSide, wallMin, passageCenter - passageWidth * 0.5f);
        ConfigureSide(ref rightSide, passageCenter + passageWidth * 0.5f, wallMax);

        visual.gameObject.SetActive(true);
        coveredSection = section.GetComponent<MeshRenderer>();
        if (coveredSection != null) coveredSection.enabled = false;
        FollowSection(section);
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

    private void FixedUpdate()
    {
        if (!standing || body == null) return;

        Vector3 center = body.center;
        center.x = passageCenter;
        Vector3 halfSize = new(passageWidth * 0.5f, body.size.y * 0.5f, approachDistance);
        bool near = Physics.CheckBox(transform.TransformPoint(center),
            Vector3.Scale(halfSize, transform.lossyScale), transform.rotation,
            friendlyMask, QueryTriggerInteraction.Ignore);

        float next = Mathf.MoveTowards(progress, near ? 1f : 0f, Time.fixedDeltaTime / openingTime);
        if (next != progress)
        {
            progress = next;
            SetDoorPositions();
        }
        SetPassageOpen(progress >= 0.85f);
    }

    private void OnDisable()
    {
        if (Health != null) Health.onHealthChanged.RemoveListener(ShowHit);
        if (friendlyLink.valid) friendlyLink.Remove();
        SetPassageOpen(false);
    }

    private void ShowHit(float hp)
    {
        if (hp > 0f && hp < lastHealth && body != null && Time.time >= nextSparks)
        {
            SpawnSparks(1.25f);
            nextSparks = Time.time + 0.2f;
        }
        lastHealth = hp;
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
        if (passageOpen == value || body == null) return;

        passageOpen = value;
        body.excludeLayers = value ? closedExclusions.value | friendlyMask : closedExclusions.value;
        SetSideEnabled(leftSide, value);
        SetSideEnabled(rightSide, value);
    }

    private static void SetSideEnabled(BoxCollider side, bool open)
    {
        if (side != null) side.enabled = open && side.size.x > 0.001f;
    }

    private void ConfigureSide(ref BoxCollider side, float min, float max)
    {
        if (side == null)
        {
            if (max - min <= 0.001f) return;
            side = gameObject.AddComponent<BoxCollider>();
            side.excludeLayers = ~friendlyMask;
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
