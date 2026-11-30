using LearnBackend.Common.Numeric;

namespace LearnBackend.Modules.Battle.Engine;

public enum CombatBuffKind
{
    StatModifier = 0,
    Shield = 1,
    CrowdControl = 2,
    DamageOverTime = 3,
    HealOverTime = 4,
    Revive = 5,
    Thorns = 6,
    Invulnerable = 7
}

/// <summary>
/// Hiệu ứng trạng thái (Buff / Debuff / Shield / CC / DoT / Revive) gắn trên CombatUnit trong trận đấu.
/// Kết hợp trực tiếp với NumericStatSheet và CombatPipelines (Stage 5A).
/// </summary>
public sealed class CombatBuff
{
    public required string BuffId { get; init; }
    public required string Label { get; init; }
    public required CombatBuffKind Kind { get; init; }
    public int RemainingDuration { get; set; } = 1;

    // Dành cho Shield
    public int ShieldAmount { get; set; }

    // Dành cho StatModifier (đơn vị Basis Points: +2000 = +20%, -2000 = -20%)
    public StatType? TargetStat { get; init; }
    public int StatPctBp { get; set; }

    // Dành cho DoT/HoT (sát thương/hồi máu mỗi lượt), Revive (% MaxHP theo Basis Points), Thorns (% phản đòn theo Basis Points)
    public int EffectValue { get; set; }

    // Dành cho CrowdControl: "stun" (mất lượt) | "silence" (khóa tuyệt chiêu, chỉ đánh thường)
    public string ControlSubType { get; init; } = string.Empty;

    public string CasterName { get; init; } = string.Empty;
    public string CasterSide { get; init; } = string.Empty;
    public string SourceSkillId { get; init; } = string.Empty;
}
