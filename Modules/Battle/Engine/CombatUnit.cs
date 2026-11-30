using LearnBackend.Common.Numeric;

namespace LearnBackend.Modules.Battle.Engine;

/// <summary>
/// Rich Domain Entity đại diện cho 1 đơn vị chiến đấu (Hero hoặc Quái/Boss) — hợp nhất Rich Domain Invariants & Stage 5A:
/// - Khóa Hp & TurnCounter bằng private set để bảo toàn bất biến [0, MaxHp] (ArchitectureTests).
/// - Mọi chỉ số (MaxHp, Atk, Def, Speed) tính động qua NumericStatSheet 5 tầng.
/// - Quản lý danh sách Buff/Debuff/Shield/CC/Revive và tự gỡ modifier khi hết hạn.
/// </summary>
public sealed class CombatUnit
{
    private readonly NumericStatSheet _stats;
    private readonly List<CombatBuff> _buffs = [];

    public CombatUnit() : this(new NumericStatSheet(1, 1, 0, 1))
    {
    }

    public CombatUnit(NumericStatSheet stats)
    {
        _stats = stats;
        _stats.StatChanged += OnStatChanged;
        Hp = _stats.MaxHp;
    }

    public CombatUnit(
        string id,
        string name,
        string side,
        NumericStatSheet stats,
        IReadOnlyList<string> skillIds,
        int? initialHp = null) : this(stats)
    {
        Id = id;
        Name = name;
        Side = side;
        Hp = Math.Clamp(initialHp ?? stats.MaxHp, 0, stats.MaxHp);
        SkillIds = skillIds;
    }

    public CombatUnit(
        string id,
        string name,
        string side,
        int maxHp,
        int initialHp,
        int atk,
        int def,
        int speed,
        IReadOnlyList<string> skillIds)
        : this(
            id,
            name,
            side,
            new NumericStatSheet(Math.Max(1, maxHp), Math.Max(1, atk), Math.Max(0, def), Math.Max(1, speed)),
            skillIds,
            initialHp)
    {
    }

    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Side { get; init; } = string.Empty; // "Hero" | "Enemy"

    public NumericStatSheet Stats => _stats;

    public int MaxHp
    {
        get => _stats.MaxHp;
        init => _stats.SetBase(StatType.MaxHp, value);
    }

    public int Hp { get; private set; }

    public int Atk
    {
        get => _stats.Atk;
        init => _stats.SetBase(StatType.Atk, value);
    }

    public int Def
    {
        get => _stats.Def;
        init => _stats.SetBase(StatType.Def, value);
    }

    public int Speed
    {
        get => _stats.Speed;
        init => _stats.SetBase(StatType.Speed, value);
    }

    public IReadOnlyList<string> SkillIds { get; init; } = [];
    public int TurnCounter { get; private set; }

    public IReadOnlyList<CombatBuff> Buffs => _buffs;

    public bool IsAlive => Hp > 0;

    public int TotalShield => _buffs
        .Where(b => b.Kind == CombatBuffKind.Shield && b.RemainingDuration > 0 && b.ShieldAmount > 0)
        .Sum(b => b.ShieldAmount);

    public bool IsSilenced => _buffs.Any(b =>
        b.Kind == CombatBuffKind.CrowdControl &&
        b.RemainingDuration > 0 &&
        string.Equals(b.ControlSubType, "silence", StringComparison.OrdinalIgnoreCase));

    public bool HasBuff(string buffId) => _buffs.Any(b =>
        b.RemainingDuration > 0 &&
        string.Equals(b.BuffId, buffId, StringComparison.OrdinalIgnoreCase));

    public int TakeDamage(int rawPower)
    {
        var mitigation = 100.0 / (100.0 + Math.Max(0, Def));
        var finalDamage = Math.Max(1, (int)Math.Round(Math.Max(1, rawPower) * mitigation));
        return ApplyDirectDamage(finalDamage);
    }

    public int ApplyDirectDamage(int damage)
    {
        var safeDamage = Math.Max(0, damage);
        Hp = Math.Max(0, Hp - safeDamage);
        return safeDamage;
    }

    public int Heal(int amount)
    {
        if (!IsAlive) return 0;
        var safeAmount = Math.Max(1, amount);
        var before = Hp;
        Hp = Math.Min(MaxHp, Hp + safeAmount);
        return Hp - before;
    }

    public int ReviveToHp(int targetHp)
    {
        var clamped = Math.Clamp(targetHp, 1, MaxHp);
        Hp = clamped;
        return clamped;
    }

    public string AdvanceTurnAndSelectSkill()
    {
        TurnCounter++;
        if (SkillIds.Count == 0) return "basic_attack";
        if (SkillIds.Count == 1 || IsSilenced) return SkillIds[0];
        return (TurnCounter % 2 == 0) ? SkillIds[1] : SkillIds[0];
    }

    public void ApplyBuff(CombatBuff incoming)
    {
        ArgumentNullException.ThrowIfNull(incoming);
        if (incoming.RemainingDuration <= 0) return;

        var existing = _buffs.FirstOrDefault(b =>
            string.Equals(b.BuffId, incoming.BuffId, StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
        {
            existing.RemainingDuration = Math.Max(existing.RemainingDuration, incoming.RemainingDuration);
            existing.ShieldAmount = incoming.Kind == CombatBuffKind.Shield
                ? Math.Max(existing.ShieldAmount, incoming.ShieldAmount)
                : incoming.ShieldAmount;
            existing.StatPctBp = incoming.StatPctBp;
            existing.EffectValue = incoming.EffectValue;

            if (existing.Kind == CombatBuffKind.StatModifier && existing.TargetStat.HasValue)
            {
                _stats.SetModifier(GetBuffModifierKey(existing.BuffId), existing.TargetStat.Value, StatLayer.FinalPct, existing.StatPctBp);
            }
            return;
        }

        _buffs.Add(incoming);

        if (incoming.Kind == CombatBuffKind.StatModifier && incoming.TargetStat.HasValue)
        {
            _stats.SetModifier(GetBuffModifierKey(incoming.BuffId), incoming.TargetStat.Value, StatLayer.FinalPct, incoming.StatPctBp);
        }
    }

    public void RemoveBuff(CombatBuff buff)
    {
        if (_buffs.Remove(buff) && buff.Kind == CombatBuffKind.StatModifier)
        {
            _stats.RemoveModifiersBySource(GetBuffModifierKey(buff.BuffId));
        }
    }

    /// <summary>
    /// Giảm thời lượng các Buff theo vòng đấu (StatModifier, Shield, Revive, Thorns, Invulnerable, Silence)
    /// khi kết thúc mỗi Round. Riêng Stun/DoT/HoT đã tự giảm ngay đầu lượt của mục tiêu khi phát tác.
    /// </summary>
    public void TickRoundEndBuffs()
    {
        for (var i = _buffs.Count - 1; i >= 0; i--)
        {
            var b = _buffs[i];

            if (b.Kind == CombatBuffKind.Shield && b.ShieldAmount <= 0)
            {
                RemoveBuff(b);
                continue;
            }

            var ticksAtTurnStart =
                b.Kind is CombatBuffKind.DamageOverTime or CombatBuffKind.HealOverTime ||
                (b.Kind == CombatBuffKind.CrowdControl && string.Equals(b.ControlSubType, "stun", StringComparison.OrdinalIgnoreCase));

            if (ticksAtTurnStart)
                continue;

            b.RemainingDuration--;
            if (b.RemainingDuration <= 0)
            {
                RemoveBuff(b);
            }
        }
    }

    private void OnStatChanged(StatType stat, int oldValue, int newValue)
    {
        if (stat == StatType.MaxHp && Hp > newValue)
        {
            Hp = newValue;
        }
    }

    private static string GetBuffModifierKey(string buffId) => $"buff:{buffId.ToLowerInvariant()}";
}
