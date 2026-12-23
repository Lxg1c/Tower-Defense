using UnityEngine;

// One independent drive per hand. Only the barrel child turns about local +Z.
internal struct R07Rotor
{
    private float angle, speed, driveTime, cruise;
    internal float Angle => angle;

    internal void Fire(float rate)
    {
        // At cruise the next of the three bores arrives on each beat.
        cruise = 120f * rate;
        driveTime = 1f / rate + .045f;
    }

    internal bool Advance(float dt)
    {
        if (dt <= 0) return false;
        if (speed <= 0 && driveTime <= 0) return false;
        float powered = Mathf.Min(driveTime, dt);
        driveTime -= powered;
        if (powered > 0) Turn(powered, cruise, .105f);
        if (dt > powered) Turn(dt - powered, 0, .32f);
        return true;
    }

    private void Turn(float dt, float target, float seconds)
    {
        float ramp = Mathf.Min(dt, Mathf.Abs(target - speed) * seconds / cruise);
        float next = Mathf.MoveTowards(speed, target, dt * cruise / seconds);
        angle = Mathf.Repeat(angle + (speed + next) * .5f * ramp + next * (dt - ramp), 360f);
        speed = next;
    }
}
