namespace LearnBackend.Common.Numeric;

/// <summary>
/// Các chỉ số chiến đấu cốt lõi của Hero và Quái vật (lấy cảm hứng từ ET Numeric System).
/// </summary>
public enum StatType
{
    MaxHp = 0,
    Atk = 1,
    Def = 2,
    Speed = 3
}

/// <summary>
/// 5 tầng tính toán chỉ số chuẩn RPG (ET Numeric Formula):
/// Final = ((Base + Add) * (1 + Pct) + FinalAdd) * (1 + FinalPct)
/// Trong đó Pct và FinalPct dùng đơn vị Basis Points (10_000 = 100%, 1_000 = +10%, -2_000 = -20%)
/// để đảm bảo toán học số nguyên tất định 100%, không bao giờ lệch dấu phẩy động.
/// </summary>
public enum StatLayer
{
    Base = 0,
    Add = 1,
    Pct = 2,
    FinalAdd = 3,
    FinalPct = 4
}

/// <summary>
/// Một nguồn cộng/trừ chỉ số gắn kèm SourceKey (vd: "level_scaling", "gear:guid", "buff:atk_up").
/// Khi tháo đồ hoặc hết hạn Buff, chỉ cần gỡ theo SourceKey để tính lại từ đầu, không bao giờ bị sai số tích lũy.
/// </summary>
public sealed record StatModifier(
    string SourceKey,
    StatType Stat,
    StatLayer Layer,
    int Value);
