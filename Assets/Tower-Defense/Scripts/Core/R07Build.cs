using System;

// One immutable snapshot for the stat comparison, the two muzzle timers and the player.
internal readonly struct R07Build
{
    internal readonly struct Gun
    {
        public readonly PlayerGun Type;
        public readonly float Damage, Rate, Velocity;
        public float Dps => Damage * Rate;

        internal Gun(PlayerGun type, SkillTreeState state)
        {
            Type = type;
            (float damage, float rate, float velocity) = type switch
            {
                PlayerGun.Standard => (5f, 2f, 1f),
                PlayerGun.Heavy => (12f, .9f, .85f),
                PlayerGun.Rapid => (2.4f, 4f, 1.25f),
                PlayerGun.Cryo => (4f, 1.8f, 1f),
                _ => throw new ArgumentOutOfRangeException(nameof(type))
            };
            Damage = damage * state.DamageMultiplier * state.WeaponDamageMultiplier;
            Rate = rate * state.FireRateMultiplier * state.WeaponFireRateMultiplier;
            Velocity = velocity * (1 + state.Bonus(PlayerSkill.Accelerant) * .15f);
        }
    }

    internal const float BaseSpeed = 7f;
    private readonly long learned;
    public bool Has(PlayerSkill id) => (learned & SkillWeb.Bit(id)) != 0;

    // Situational bonuses use the target and distance at launch. They do
    // not inflate the sustained DPS reported for an unmodified target.
    public float ShotFactor(bool flying, float hpFraction, float distance, int sequence)
    {
        float bonus = 0;
        if (flying && Has(PlayerSkill.Flak)) bonus += .25f;
        if (hpFraction >= .8f && Has(PlayerSkill.Ambush)) bonus += .2f;
        if (distance <= 3f && Has(PlayerSkill.Breach)) bonus += .2f;
        if (hpFraction <= .3f && Has(PlayerSkill.Finisher)) bonus += .25f;
        if (sequence % 5 == 0 && Has(PlayerSkill.Salvo)) bonus += .75f;
        if (distance >= 6f && Has(PlayerSkill.Sniper)) bonus += .25f;
        return 1f + bonus;
    }

    public readonly Gun Left, Right;
    public readonly PlayerChassis Chassis;
    public readonly float Health, Shield, Speed, BuildSpeed, Regeneration, RecoveryTime;
    public readonly float UltimateDamage, UltimateCooldown, UltimateRadius;

    public R07Build(SkillTreeState state) : this(state, state.Chassis, state.LeftGun, state.RightGun) { }

    public R07Build(SkillTreeState state, PlayerChassis chassis, PlayerGun left, PlayerGun right)
    {
        learned = state.Learned;
        Chassis = chassis;
        Left = new Gun(left, state);
        Right = new Gun(right, state);
        (float hp, float speed, float shield) = chassis switch
        {
            PlayerChassis.Standard => (100f, 3f, 0f),
            PlayerChassis.Assault => (140f, 2.6f, 0f),
            PlayerChassis.Scout => (85f, 3.6f, 0f),
            PlayerChassis.Aegis => (95f, 2.8f, 35f),
            _ => throw new ArgumentOutOfRangeException(nameof(chassis))
        };
        Health = hp * state.HealthMultiplier;
        Shield = shield + state.Bonus(PlayerSkill.Barrier) * 6;
        Speed = BaseSpeed * (speed / 3f) * (1 + state.Bonus(PlayerSkill.Drive) * .05f);
        BuildSpeed = 1 + state.Bonus(PlayerSkill.Logistics) * .10f;
        Regeneration = 1 + state.Bonus(PlayerSkill.Repair) * .20f;
        RecoveryTime = 1 - state.Bonus(PlayerSkill.Reassembly) * .10f;
        UltimateDamage = 1 + state.Bonus(PlayerSkill.Capacitor) * .08f;
        UltimateCooldown = 1 - state.Bonus(PlayerSkill.Cooling) * .06f;
        UltimateRadius = 1 + state.Bonus(PlayerSkill.Blast) * .06f;
    }
}
