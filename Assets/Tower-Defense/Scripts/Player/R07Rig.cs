using UnityEngine;

// The same rig, meshes and sockets drive gameplay and the equipment portrait.
[DisallowMultipleComponent]
public sealed class R07Rig : MonoBehaviour
{
    [SerializeField] private Transform leftOriginal, rightOriginal;
    [SerializeField] private MeshFilter left, right, chassis;
    [SerializeField] private Transform leftRotor, rightRotor;
    [SerializeField] private Transform leftA, leftB, rightA, rightB;
    private TwinSlide leftPair, rightPair;
    private PlayerUltimate charging;

    // The pair is one weapon with one timer. Only the barrel that fired moves.
    private struct TwinSlide
    {
        private const float KickTime = .055f;
        private const float ReturnTime = .21f;
        private const float Duration = KickTime + ReturnTime;
        private Transform a, b;
        private float timeA, timeB;
        private bool useB;

        internal void Display(Transform first, Transform second, bool use, Transform tip)
        {
            a = first;
            b = second;
            a.gameObject.SetActive(use);
            b.gameObject.SetActive(use);
            useB = false;
            timeA = timeB = 0;
            if (!use) return;
            Slide(a, 0);
            Slide(b, 0);
            AimNext(tip);
        }

        internal void Fire(Transform tip)
        {
            if (useB) timeB = Duration;
            else timeA = Duration;
            useB = !useB;
            AimNext(tip);
        }

        private void AimNext(Transform tip) =>
            tip.position = (useB ? b : a).TransformPoint(Vector3.forward * 1.32f);

        internal void Both() => timeA = timeB = Duration;

        internal void Step(float dt, Transform tip)
        {
            if (dt <= 0 || (timeA <= 0 && timeB <= 0)) return;
            bool nextBarrelMoving = (useB ? timeB : timeA) > 0;
            if (timeA > 0) Slide(a, timeA = Mathf.Max(0, timeA - dt));
            if (timeB > 0) Slide(b, timeB = Mathf.Max(0, timeB - dt));
            // Both barrels recoil after a volley, even when normal fire resumes immediately.
            if (nextBarrelMoving) AimNext(tip);
        }

        private static void Slide(Transform barrel, float remaining)
        {
            var position = barrel.localPosition;
            float t = Duration - remaining;
            position.z = -.225f * (t < KickTime ? Mathf.SmoothStep(0, 1, t / KickTime)
                : Mathf.SmoothStep(1, 0, (t - KickTime) / ReturnTime));
            barrel.localPosition = position;
        }
    }

    internal int ChargeCount => rightType == PlayerGun.Heavy ? 2 : rightType == PlayerGun.Rapid ? 3 : 1;

    internal Transform ChargeSocket(int index, out Vector3 offset)
    {
        switch (rightType)
        {
            case PlayerGun.Heavy:
                offset = Vector3.forward * 1.35f;
                return index == 0 ? rightA : rightB;
            case PlayerGun.Rapid:
                offset = Quaternion.AngleAxis(-120f * index, Vector3.forward) * new Vector3(0, .143f, 1.35f);
                return rightRotor;
            case PlayerGun.Cryo:
                offset = Vector3.forward * 1.40f;
                return right.transform;
            default:
                offset = Vector3.zero;
                return ultimate;
        }
    }

    internal void UltimateReleased()
    {
        if (rightType == PlayerGun.Heavy) rightPair.Both();
    }

    [SerializeField] private Mesh[] guns, frames;
    [SerializeField] private Transform leftTip, rightTip, ultimate;
    [SerializeField] private MeshRenderer barrier;
    private static readonly int Charge = Shader.PropertyToID("_Charge");
    private static readonly int Hit = Shader.PropertyToID("_Hit");
    private MaterialPropertyBlock properties;
    private PlayerHealth health;
    private Shooter shooter;
    private float lastShield = -1, flash;
    private Vector3 leftRest, rightRest;
    private float leftKick, rightKick;
    private PlayerGun leftType, rightType;
    private R07Rotor leftDrive, rightDrive;
    private float leftRate, rightRate;

    public void Display(PlayerChassis frame, PlayerGun a, PlayerGun b, bool shield)
    {
        StopRotors();
        leftRotor.gameObject.SetActive(a == PlayerGun.Rapid);
        rightRotor.gameObject.SetActive(b == PlayerGun.Rapid);
        leftType = a;
        rightType = b;
        leftOriginal.gameObject.SetActive(a == PlayerGun.Standard);
        rightOriginal.gameObject.SetActive(b == PlayerGun.Standard);
        SetMesh(left, guns[(int)a]);
        SetMesh(right, guns[(int)b]);
        SetMesh(chassis, frames[(int)frame]);
        leftRest = left.transform.localPosition;
        rightRest = right.transform.localPosition;
        Align(leftTip, left.transform, a);
        Align(rightTip, right.transform, b);
        Align(ultimate, right.transform, b);
        leftPair.Display(leftA, leftB, a == PlayerGun.Heavy, leftTip);
        rightPair.Display(rightA, rightB, b == PlayerGun.Heavy, rightTip);
        barrier.enabled = shield;
        if (shield) ShowShield(1f, 0);
    }

    private static void SetMesh(MeshFilter part, Mesh mesh)
    {
        part.sharedMesh = mesh;
        part.gameObject.SetActive(mesh != null);
    }

    private static void Align(Transform tip, Transform arm, PlayerGun type)
    {
        if (type == PlayerGun.Standard) return;
        float z = type == PlayerGun.Cryo ? 1.34f : 1.32f;
        tip.position = arm.TransformPoint(new Vector3(0, 0, z));
    }

    internal void Bind(PlayerHealth player, Shooter source, R07Build kit)
    {
        Display(kit.Chassis, kit.Left.Type, kit.Right.Type, kit.Shield > 0);
        health = player;
        charging = player.GetComponent<PlayerUltimate>();
        leftRate = kit.Left.Rate;
        rightRate = kit.Right.Rate;
        if (shooter) shooter.MuzzleFired -= Kick;
        shooter = source;
        shooter.MuzzleFired += Kick;
    }

    private void OnDestroy()
    {
        if (shooter) shooter.MuzzleFired -= Kick;
    }

    private void Kick(int index)
    {
        if (index == 0)
        {
            if (leftType == PlayerGun.Rapid) leftDrive.Fire(leftRate);
            if (leftType == PlayerGun.Heavy) leftPair.Fire(leftTip);
            else leftKick = .042f;
        }
        else
        {
            if (rightType == PlayerGun.Rapid) rightDrive.Fire(rightRate);
            if (rightType == PlayerGun.Heavy) rightPair.Fire(rightTip);
            else rightKick = .042f;
        }
    }

    private void OnDisable() => StopRotors();

    private void StopRotors()
    {
        leftDrive = rightDrive = default;
        if (leftRotor) leftRotor.localRotation = Quaternion.identity;
        if (rightRotor) rightRotor.localRotation = Quaternion.identity;
    }

    private void LateUpdate()
    {
        if (!health) return;
        if (rightType == PlayerGun.Rapid && charging && charging.IsCharging) rightDrive.Fire(rightRate);
        leftPair.Step(Time.deltaTime, leftTip);
        rightPair.Step(Time.deltaTime, rightTip);
        if (leftDrive.Advance(Time.deltaTime))
            leftRotor.localRotation = Quaternion.AngleAxis(leftDrive.Angle, Vector3.forward);
        if (rightDrive.Advance(Time.deltaTime))
            rightRotor.localRotation = Quaternion.AngleAxis(-rightDrive.Angle, Vector3.forward);
        Recoil(left.transform, leftRest, ref leftKick);
        Recoil(right.transform, rightRest, ref rightKick);
        if (health.MaxShield <= 0) return;
        float value = health.Shield / health.MaxShield;
        if (value < lastShield) flash = 1;
        if (value == lastShield && flash <= 0) return;
        flash = Mathf.MoveTowards(flash, 0, Time.deltaTime * 5);
        barrier.enabled = !health.IsGhost && (value > 0 || flash > 0);
        ShowShield(value, flash);
    }

    private static void Recoil(Transform part, Vector3 rest, ref float kick)
    {
        if (kick <= 0) return;
        kick = Mathf.MoveTowards(kick, 0, Time.deltaTime * .68f);
        part.localPosition = rest - part.localRotation * Vector3.forward * (kick * part.localScale.z);
    }

    private void ShowShield(float charge, float hit)
    {
        lastShield = charge;
        properties ??= new MaterialPropertyBlock();
        properties.SetFloat(Charge, charge);
        properties.SetFloat(Hit, hit);
        barrier.SetPropertyBlock(properties);
    }
}
