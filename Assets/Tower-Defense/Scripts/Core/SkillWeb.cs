using System;

// Persisted bit indices. Keep them stable when extending the web.
public enum PlayerSkill
{
    Vitality = 0,
    Firepower = 1,
    RapidFire = 2,
    Flak = 3,
    Ambush = 4,
    Breach = 5,
    Finisher = 6,
    Salvo = 7,
    Barrier = 8,
    Repair = 9,
    Reassembly = 10,
    Relay = 11,
    Flux = 12,
    Plating = 13,
    Sanctuary = 14,
    Failsafe = 15,
    Drive = 16,
    Logistics = 17,
    Accelerant = 18,
    Servo = 19,
    Drift = 20,
    Radar = 21,
    Evasion = 22,
    Strafe = 23,
    Capacitor = 24,
    Cooling = 25,
    Blast = 26,
    Ignition = 27,
    Rail = 28,
    Surge = 29,
    Siphon = 30,
    Afterglow = 31,
    Leech = 32,
    ShieldBurst = 33,
    DualCore = 34,
    Sniper = 35,
}

internal static class SkillWeb
{
    internal const int Count = 36;
    internal const int PathLength = 8;
    internal const int Junction = 32;
    internal const long All = (1L << Count) - 1;
    private static readonly int[] Costs = { 50, 75, 75, 100, 125, 150, 175, 225 };

    internal static long Bit(PlayerSkill skill)
    {
        if ((uint)skill >= Count) throw new ArgumentOutOfRangeException(nameof(skill));
        return 1L << (int)skill;
    }

    internal static long Parents(PlayerSkill skill) => skill switch
    {
        PlayerSkill.Leech => Bit(PlayerSkill.Ambush) | Bit(PlayerSkill.Flux),
        PlayerSkill.ShieldBurst => Bit(PlayerSkill.Failsafe) | Bit(PlayerSkill.Afterglow),
        PlayerSkill.DualCore => Bit(PlayerSkill.Drift) | Bit(PlayerSkill.Rail),
        PlayerSkill.Sniper => Bit(PlayerSkill.Salvo) | Bit(PlayerSkill.Strafe),
        _ => (int)skill % PathLength == 0 ? 0 : Bit(skill) >> 1
    };

    internal static int Cost(PlayerSkill skill)
    {
        int id = (int)skill;
        if (id < 3) return 100;
        return id >= Junction ? 250 : Costs[id % PathLength];
    }
}
