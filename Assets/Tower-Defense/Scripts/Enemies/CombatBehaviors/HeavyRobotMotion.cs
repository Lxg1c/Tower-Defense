using UnityEngine;

/// <summary>Drives the Destroyer's rigid joints from movement and committed combat events.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(MobCore), typeof(MobAttackWindup))]
public sealed class HeavyRobotMotion : MonoBehaviour
{
    [SerializeField] private Transform torso, leftArm, rightArm, leftLeg, rightLeg;

    private const float StepCycle = 2.24f;
    private const float Contact = .45f;
    private HeavyRobotPose rig;
    private MobCore mob;
    private Vector3 previous;
    private float phase, moving, reach, clock;
    private float contactTime;
    private bool recovering;

    private void Awake()
    {
        mob = GetComponent<MobCore>();
        rig = new HeavyRobotPose(transform, torso, leftArm, rightArm, leftLeg, rightLeg);
    }

    private void OnEnable()
    {
        previous = transform.position;
        phase = moving = clock = 0;
        recovering = false;
    }

    private void OnDisable() => rig?.Reset();

    private float Reach(Damageable target)
    {
        Vector3 offset = mob.GetTargetPoint(target) - transform.position;
        offset.y = 0;
        return Mathf.Clamp(offset.magnitude, 1.05f, 4.1f);
    }

    internal void Strike(Damageable target)
    {
        reach = Reach(target);
        contactTime = Time.time;
        recovering = true;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0 || !mob.Health.IsAlive) return;
        var travel = transform.position - previous;
        previous = transform.position;
        travel.y = 0;
        float metres = travel.magnitude;
        phase = Mathf.Repeat(phase + metres / StepCycle, 1);
        moving = Mathf.MoveTowards(moving, Mathf.Clamp01(metres / (dt * 2)), dt * 7);
        if (mob.Windup.IsPreparing && mob.CurrentTarget != null)
        {
            recovering = false;
            reach = Reach(mob.CurrentTarget);
            clock = Contact * mob.Windup.Progress;
        }
        else if (recovering)
        {
            clock = Contact + (Time.time - contactTime);
            if (clock >= .95f)
            {
                recovering = false;
                clock = 0;
            }
        }
        else
        {
            // Leaving range aborts a swing without playing the contact pose.
            clock = Mathf.MoveTowards(clock, 0, dt * 3);
        }
        rig.Pose(phase, moving, clock, reach);
    }
}

// The heavy robot has rigid, single-piece legs and two links in each arm.
// All distances below are in metres, with +Z toward the opponent.
internal sealed class HeavyRobotPose
{
    private readonly struct Joint
    {
        public readonly Transform bone;
        private readonly Vector3 position;
        private readonly Quaternion rotation;

        public Joint(Transform bone)
        {
            this.bone = bone;
            position = bone.localPosition;
            rotation = bone.localRotation;
        }

        public void Reset() => bone.SetLocalPositionAndRotation(position, rotation);

        public void Point(Vector3 direction)
        {
            var axis = bone.GetChild(0).position - bone.position;
            bone.rotation = Quaternion.FromToRotation(axis, direction) * bone.rotation;
        }
    }

    private readonly Transform root;
    private readonly Joint body, left, right, guard, hammer, stepLeft, stepRight;
    private readonly float upper, lower;

    internal HeavyRobotPose(Transform root, Transform torso, Transform leftArm, Transform rightArm,
        Transform leftLeg, Transform rightLeg)
    {
        this.root = root;
        body = new Joint(torso);
        left = new Joint(leftArm);
        right = new Joint(rightArm);
        guard = new Joint(leftArm.GetChild(0));
        hammer = new Joint(rightArm.GetChild(0));
        stepLeft = new Joint(leftLeg);
        stepRight = new Joint(rightLeg);
        upper = Vector3.Distance(rightArm.position, hammer.bone.position);
        lower = Vector3.Distance(hammer.bone.position, hammer.bone.GetChild(0).position);
    }

    internal void Reset()
    {
        body.Reset();
        left.Reset();
        right.Reset();
        guard.Reset();
        hammer.Reset();
        stepLeft.Reset();
        stepRight.Reset();
    }

    private void Plant(Joint leg, float phase, float moving, float offset, float raise)
    {
        float p = Mathf.Repeat(phase, 1f);
        float swing = Mathf.Max(0, p * 2 - 1);
        float step = p < .5f ? 1 - 4 * p : Mathf.SmoothStep(-1, 1, swing);
        float lift = Mathf.Sin(swing * Mathf.PI);
        float stride = step * .56f * moving;
        leg.bone.position += root.rotation * new Vector3(0, lift * moving * .23f + raise,
            offset + stride * .48f);
        leg.bone.rotation = Quaternion.AngleAxis(-stride * 23, root.right) * leg.bone.rotation;
    }

    private static float Ease(float a, float b, float t) =>
        Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

    internal void Pose(float phase, float moving, float t, float reach)
    {
        Reset();
        float rise = Ease(0, .28f, t);
        float drive = Ease(.285f, .45f, t);
        float release = Ease(.51f, .9f, t);
        float wind = rise * (1 - drive);
        float hit = drive * (1 - release);
        float brace = Ease(.03f, .32f, t) - Ease(.60f, .94f, t);
        float flex = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.45f, .64f, t));
        float distance = Mathf.InverseLerp(1.45f, 3.55f, reach);
        float walk = moving * (1 - rise);
        float sway = Mathf.Sin(phase * 2 * Mathf.PI) * walk;
        float bounce = Mathf.Abs(sway);
        Plant(stepLeft, phase, walk, brace * .39f, .15f * Mathf.Sin(brace * Mathf.PI));
        Plant(stepRight, phase + .5f, walk, .22f * brace, 0);
        stepRight.bone.rotation = Quaternion.AngleAxis(14 * brace, root.right) * stepRight.bone.rotation;
        body.bone.position += root.rotation * new Vector3(.105f * (wind - hit + sway),
            -.1f * bounce - .08f * wind - .18f * hit - .075f * flex,
            .06f * walk - .14f * wind + (-.12f + .63f * distance) * hit);
        var tilt = Quaternion.Euler(5 * walk - 4 * wind + (11 + 12 * distance) * hit + 3 * flex,
            11 * sway + 19 * wind - (11 + 24 * distance) * hit, 3 * sway + 3 * wind - 6 * hit);
        body.bone.rotation = root.rotation * tilt * Quaternion.Inverse(root.rotation) * body.bone.rotation;

        Vector3 World(float x, float y, float z) => root.rotation * new Vector3(x, y, z).normalized;
        left.Point(World(-.56f - .35f * hit, -.85f, .18f + .42f * wind - .62f * hit - .4f * sway));
        guard.Point(World(.09f + .33f * wind, .06f + .42f * wind - .40f * hit - .26f * sway, 1));

        if (rise <= 0 || release >= 1)
        {
            right.Point(World(.55f, -.84f, .2f + .45f * sway));
            hammer.Point(World(.07f, .04f + .22f * sway, 1));
            return;
        }

        var shoulder = right.bone.position;
        // Solve for a bent elbow at the near gate and extend toward a distant target.
        var target = root.position + root.forward * (reach - .21f * (1 - distance))
            + root.right * (.72f * (1 - distance)) - Vector3.up * .32f;
        // Pull the piston back, then drive the striking face along a level line.
        var chamber = root.position + root.right * 1.16f + root.forward * .50f - Vector3.up * .32f;
        var aim = Vector3.Lerp(chamber, target, drive) - shoulder;
        float length = Mathf.Clamp(aim.magnitude, Mathf.Abs(upper - lower) + .05f, upper + lower - .015f);
        aim.Normalize();
        float along = (upper * upper + length * length - lower * lower) / (2 * length);
        var pole = root.right * .73f - Vector3.up * .42f - root.forward * (1.25f - distance);
        var bend = Vector3.ProjectOnPlane(pole, aim).normalized;
        var elbow = aim * along + bend * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
        float punch = rise * (1 - release);
        right.Point(Vector3.Slerp(World(.55f, -.84f, .2f + .45f * sway), elbow.normalized, punch));
        hammer.Point(Vector3.Slerp(World(.07f, .04f + .22f * sway, 1),
            (aim * length - elbow).normalized, punch));
    }
}
