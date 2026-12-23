using System;
using System.Collections.Generic;
using UnityEngine;

public enum PlayerGun { Standard, Heavy, Rapid, Cryo }
public enum PlayerChassis { Standard, Assault, Scout, Aegis }
public enum PlayerWeaponModule { Standard, Overdrive }

/// <summary>Permanent upgrades and replayable victory rewards.</summary>
[Serializable]
public sealed class SkillTreeState
{
    private const int Version = 3;

    [Serializable]
    private sealed class LevelClear
    {
        public string levelId;
        public int highestDifficulty;
        public DefenseScore[] defense;
    }

    [Serializable]
    private struct DefenseScore
    {
        public int waves;
        public int best;
    }

    [Serializable]
    private sealed class LegacySave
    {
        public int version;
        public int points;
        public int vitalityRank;
        public int firepowerRank;
        public int rapidFireRank;
        public List<string> claimedLevels;
    }

    [SerializeField] private int version = Version;
    [SerializeField] private long learned;
    internal long Learned => learned;

    // Previous profiles store one rank per skill. Read only during migration.
    [SerializeField] private int money;
    [SerializeField] private int vitalityRank;
    [SerializeField] private int firepowerRank;
    [SerializeField] private int rapidFireRank;
    [SerializeField] private int barrierRank, repairRank, reassemblyRank;
    [SerializeField] private int driveRank, logisticsRank, accelerantRank;
    [SerializeField] private int capacitorRank, coolingRank, blastRank;
    [SerializeField] private PlayerGun leftGun, rightGun;
    [SerializeField] private PlayerChassis chassis;
    [SerializeField] private bool overdriveUnlocked;
    [SerializeField] private PlayerWeaponModule equippedWeaponModule;
    [SerializeField] private List<LevelClear> clearedLevels = new();

    public int Money => money;
    public PlayerGun LeftGun => leftGun;
    public PlayerGun RightGun => rightGun;
    public PlayerChassis Chassis => chassis;

    public bool TryEquip(PlayerChassis frame, PlayerGun left, PlayerGun right)
    {
        if (!Enum.IsDefined(typeof(PlayerChassis), frame) || !Enum.IsDefined(typeof(PlayerGun), left) ||
            !Enum.IsDefined(typeof(PlayerGun), right) ||
            frame == chassis && left == leftGun && right == rightGun) return false;
        chassis = frame;
        leftGun = left;
        rightGun = right;
        return true;
    }
    public float HealthMultiplier => 1f + .15f * Bonus(PlayerSkill.Vitality);
    public float DamageMultiplier => 1f + .10f * Bonus(PlayerSkill.Firepower);
    public float FireRateMultiplier => 1f + .08f * Bonus(PlayerSkill.RapidFire);
    public const int OverdriveCost = 300;
    public PlayerWeaponModule EquippedWeaponModule => equippedWeaponModule;
    public float WeaponDamageMultiplier => equippedWeaponModule == PlayerWeaponModule.Overdrive ? .85f : 1f;
    public float WeaponFireRateMultiplier => equippedWeaponModule == PlayerWeaponModule.Overdrive ? 1.4f : 1f;
    public bool IsWeaponModuleUnlocked(PlayerWeaponModule module) => module switch
    {
        PlayerWeaponModule.Standard => true,
        PlayerWeaponModule.Overdrive => overdriveUnlocked,
        _ => throw new ArgumentOutOfRangeException(nameof(module))
    };

    public bool TryPurchaseOverdrive()
    {
        if (overdriveUnlocked || !TrySpend(OverdriveCost)) return false;
        overdriveUnlocked = true;
        return true;
    }

    public bool TryEquipWeaponModule(PlayerWeaponModule module)
    {
        if (!IsWeaponModuleUnlocked(module) || equippedWeaponModule == module) return false;
        equippedWeaponModule = module;
        return true;
    }

    public bool Has(PlayerSkill skill) => (learned & SkillWeb.Bit(skill)) != 0;
    internal int Bonus(PlayerSkill skill) => Has(skill) ? 1 : 0;

    // Keep every purchased effect, grant missing steps on old forks, and
    // refund only the extra ranks at the exact price paid in v1/v2.
    private void MigrateRanks()
    {
        var ranks = new[] { vitalityRank, firepowerRank, rapidFireRank, barrierRank, repairRank,
            reassemblyRank, driveRank, logisticsRank, accelerantRank, capacitorRank, coolingRank, blastRank };
        if (learned != 0) throw new InvalidOperationException("Mixed skill schemas.");
        long bits = 0;
        int refund = 0;
        for (int i = 0; i < ranks.Length; i++)
        {
            int rank = ranks[i];
            if (rank == 0) continue;
            if (rank < 0 || rank > 3 || i > 2 && ranks[i / 3 * 3] == 0)
                throw new InvalidOperationException("Invalid legacy skill rank.");
            int pathStart = i / 3 * SkillWeb.PathLength;
            for (int j = 0; j <= i % 3; j++) bits |= SkillWeb.Bit((PlayerSkill)(pathStart + j));
            int price = i < 3 ? 100 : i % 3 == 0 ? 50 : 75;
            refund += price * (rank == 3 ? 5 : rank == 2 ? 2 : 0);
        }
        money = checked(money + refund);
        learned = bits;
        version = Version;
        vitalityRank = firepowerRank = rapidFireRank = barrierRank = repairRank = reassemblyRank = 0;
        driveRank = logisticsRank = accelerantRank = capacitorRank = coolingRank = blastRank = 0;
    }

    public static SkillTreeState MigrateLegacy(string json)
    {
        var old = JsonUtility.FromJson<LegacySave>(json);
        if (old == null || old.version != 1 || old.points < 0 ||
            old.vitalityRank < 0 || old.vitalityRank > 3 ||
            old.firepowerRank < 0 || old.firepowerRank > 3 ||
            old.rapidFireRank < 0 || old.rapidFireRank > 3 || old.claimedLevels == null)
            throw new InvalidOperationException("Saved skill progression is invalid.");
        var result = new SkillTreeState
        {
            version = 2,
            money = checked(old.points * 100),
            vitalityRank = old.vitalityRank,
            firepowerRank = old.firepowerRank,
            rapidFireRank = old.rapidFireRank
        };
        foreach (string id in old.claimedLevels)
        {
            if (string.IsNullOrWhiteSpace(id) || result.HighestClearedDifficulty(id) != 0)
                throw new InvalidOperationException("Saved level claims are invalid.");
            result.clearedLevels.Add(new LevelClear { levelId = id, highestDifficulty = 1 });
        }
        result.Validate();
        return result;
    }

    public int HighestClearedDifficulty(string levelId)
    {
        if (string.IsNullOrWhiteSpace(levelId)) return 0;
        return clearedLevels.Find(clear => clear.levelId == levelId)?.highestDifficulty ?? 0;
    }

    public bool IsDifficultyUnlocked(string levelId, int difficulty) =>
        difficulty >= 1 && difficulty <= 3 && HighestClearedDifficulty(levelId) >= difficulty - 1;

    // A previous campaign may have different wave counts, or no records at all.
    // Returning null distinguishes either case from a real zero-clean-wave win.
    internal int? BestDefense(string levelId, int difficulty, int waves)
    {
        if (difficulty < 1 || difficulty > 3 || waves < 1) return null;
        var records = clearedLevels.Find(entry => entry.levelId == levelId)?.defense;
        if (records == null || records.Length < difficulty) return null;
        var score = records[difficulty - 1];
        return score.waves == waves ? score.best : null;
    }

    public void RecordVictory(string levelId, int difficulty, int reward, int waves = 0, int clean = 0)
    {
        if (string.IsNullOrWhiteSpace(levelId)) throw new ArgumentException("A stable level ID is required.", nameof(levelId));
        if (difficulty < 1 || difficulty > 3) throw new ArgumentOutOfRangeException(nameof(difficulty));
        if (reward < 0) throw new ArgumentOutOfRangeException(nameof(reward));
        if (clean < 0 || clean > waves) throw new ArgumentOutOfRangeException(nameof(clean));
        if (!IsDifficultyUnlocked(levelId, difficulty)) throw new InvalidOperationException("This difficulty is locked.");
        int newBalance = checked(money + reward);
        var clear = clearedLevels.Find(entry => entry.levelId == levelId);
        if (clear == null)
        {
            clear = new LevelClear { levelId = levelId };
            clearedLevels.Add(clear);
        }
        clear.highestDifficulty = Math.Max(clear.highestDifficulty, difficulty);
        if (waves > 0)
        {
            if (clear.defense == null || clear.defense.Length == 0) clear.defense = new DefenseScore[3];
            ref var score = ref clear.defense[difficulty - 1];
            if (score.waves != waves || clean > score.best)
                score = new DefenseScore { waves = waves, best = clean };
        }
        money = newBalance;
    }

    public void RecordDefeatReward(int reward)
    {
        if (reward < 0) throw new ArgumentOutOfRangeException(nameof(reward));
        money = checked(money + reward);
    }

    public int NextCost(PlayerSkill skill) => Has(skill) ? 0 : SkillWeb.Cost(skill);

    public bool IsUnlocked(PlayerSkill skill) => (SkillWeb.Parents(skill) & ~learned) == 0;

    public bool TryUpgrade(PlayerSkill skill)
    {
        int cost = NextCost(skill);
        if (cost == 0 || !IsUnlocked(skill) || !TrySpend(cost)) return false;
        learned |= SkillWeb.Bit(skill);
        return true;
    }

    public bool TrySpend(int amount)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        if (money < amount) return false;
        money -= amount;
        return true;
    }

    public void Validate()
    {
        if ((version != 2 && version != Version) || money < 0 || clearedLevels == null ||
            !Enum.IsDefined(typeof(PlayerChassis), chassis) ||
            !Enum.IsDefined(typeof(PlayerGun), leftGun) || !Enum.IsDefined(typeof(PlayerGun), rightGun) ||
            !Enum.IsDefined(typeof(PlayerWeaponModule), equippedWeaponModule) ||
            (equippedWeaponModule == PlayerWeaponModule.Overdrive && !overdriveUnlocked))
            throw new InvalidOperationException("Saved skill progression is invalid.");
        if (version == 2) MigrateRanks();
        if ((learned & ~SkillWeb.All) != 0) throw new InvalidOperationException("Unknown skill.");
        foreach (PlayerSkill skill in Enum.GetValues(typeof(PlayerSkill)))
            if (Has(skill) && !IsUnlocked(skill))
                throw new InvalidOperationException($"Missing prerequisite for {skill}.");
        var ids = new HashSet<string>();
        foreach (var clear in clearedLevels)
        {
            if (clear == null || string.IsNullOrWhiteSpace(clear.levelId) ||
                clear.highestDifficulty < 1 || clear.highestDifficulty > 3 || !ids.Add(clear.levelId))
                throw new InvalidOperationException("Saved level progression is invalid.");
            if (clear.defense == null || clear.defense.Length == 0) continue;
            if (clear.defense.Length != 3 || Array.Exists(clear.defense, s => s.best < 0 || s.best > s.waves))
                throw new InvalidOperationException("Invalid defense record.");
        }
    }
}
