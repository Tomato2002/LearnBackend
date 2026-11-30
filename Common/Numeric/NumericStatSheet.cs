namespace LearnBackend.Common.Numeric;

/// <summary>
/// Bảng chỉ số động 5 tầng theo kiến trúc ET Framework (cn.etetet.numeric):
///   Final = ((Base + Add) * (1 + Pct / 10_000) + FinalAdd) * (1 + FinalPct / 10_000)
///
/// Ưu điểm:
/// - O(1) đọc chỉ số nhờ cache nội bộ, chỉ tính lại đúng StatType vừa thay đổi.
/// - Gắn/gỡ Trang bị, Passive, Buff/Debuff theo SourceKey sạch sẽ, không bao giờ lệch stat gốc khi hết Buff.
/// - Phát sự kiện StatChanged(stat, oldVal, newVal) để đồng bộ giới hạn máu (MaxHp) hoặc UI.
/// </summary>
public sealed class NumericStatSheet
{
    public const int BasisPoints = 10_000;
    private const int StatCount = 4;

    private readonly int[] _baseValues = new int[StatCount];
    private readonly int[] _cachedFinals = new int[StatCount];
    private readonly List<StatModifier> _modifiers = [];

    public event Action<StatType, int, int>? StatChanged;

    public IReadOnlyList<StatModifier> Modifiers => _modifiers;

    public int MaxHp => Get(StatType.MaxHp);
    public int Atk => Get(StatType.Atk);
    public int Def => Get(StatType.Def);
    public int Speed => Get(StatType.Speed);

    public NumericStatSheet()
    {
    }

    public NumericStatSheet(int baseMaxHp, int baseAtk, int baseDef, int baseSpeed)
    {
        _baseValues[(int)StatType.MaxHp] = Math.Max(1, baseMaxHp);
        _baseValues[(int)StatType.Atk] = Math.Max(1, baseAtk);
        _baseValues[(int)StatType.Def] = Math.Max(0, baseDef);
        _baseValues[(int)StatType.Speed] = Math.Max(1, baseSpeed);
        RecalculateAllSilently();
    }

    public int GetBase(StatType stat) => _baseValues[(int)stat];

    public int Get(StatType stat) => _cachedFinals[(int)stat];

    public void SetBase(StatType stat, int value)
    {
        var min = stat == StatType.Def ? 0 : 1;
        _baseValues[(int)stat] = Math.Max(min, value);
        Recalculate(stat);
    }

    public void AddModifier(string sourceKey, StatType stat, StatLayer layer, int value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceKey);

        if (layer == StatLayer.Base)
        {
            SetBase(stat, _baseValues[(int)stat] + value);
            return;
        }

        if (value == 0) return;

        _modifiers.Add(new StatModifier(sourceKey, stat, layer, value));
        Recalculate(stat);
    }

    /// <summary>
    /// Ghi đè modifier có cùng (sourceKey, stat, layer) — rất tiện khi làm mới (refresh) hoặc cộng tầng Buff.
    /// </summary>
    public void SetModifier(string sourceKey, StatType stat, StatLayer layer, int value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceKey);

        _modifiers.RemoveAll(m =>
            m.Stat == stat &&
            m.Layer == layer &&
            string.Equals(m.SourceKey, sourceKey, StringComparison.Ordinal));

        if (value != 0)
        {
            _modifiers.Add(new StatModifier(sourceKey, stat, layer, value));
        }

        Recalculate(stat);
    }

    /// <summary>
    /// Gỡ toàn bộ modifier thuộc cùng một nguồn (vd: "buff:atk_up" hoặc "gear:uuid") và tính lại chỉ số bị ảnh hưởng.
    /// </summary>
    public int RemoveModifiersBySource(string sourceKey)
    {
        if (string.IsNullOrWhiteSpace(sourceKey) || _modifiers.Count == 0)
            return 0;

        Span<bool> affected = stackalloc bool[StatCount];
        var removed = 0;

        for (var i = _modifiers.Count - 1; i >= 0; i--)
        {
            if (string.Equals(_modifiers[i].SourceKey, sourceKey, StringComparison.Ordinal))
            {
                affected[(int)_modifiers[i].Stat] = true;
                _modifiers.RemoveAt(i);
                removed++;
            }
        }

        if (removed > 0)
        {
            for (var s = 0; s < StatCount; s++)
            {
                if (affected[s])
                {
                    Recalculate((StatType)s);
                }
            }
        }

        return removed;
    }

    private void RecalculateAllSilently()
    {
        for (var s = 0; s < StatCount; s++)
        {
            _cachedFinals[s] = ComputeStat((StatType)s);
        }
    }

    private void Recalculate(StatType stat)
    {
        var idx = (int)stat;
        var oldVal = _cachedFinals[idx];
        var newVal = ComputeStat(stat);
        _cachedFinals[idx] = newVal;

        if (oldVal != newVal)
        {
            StatChanged?.Invoke(stat, oldVal, newVal);
        }
    }

    private int ComputeStat(StatType stat)
    {
        long baseVal = _baseValues[(int)stat];
        long add = 0;
        long pctBp = 0;
        long finalAdd = 0;
        long finalPctBp = 0;

        foreach (var mod in _modifiers)
        {
            if (mod.Stat != stat) continue;

            switch (mod.Layer)
            {
                case StatLayer.Add:
                    add += mod.Value;
                    break;
                case StatLayer.Pct:
                    pctBp += mod.Value;
                    break;
                case StatLayer.FinalAdd:
                    finalAdd += mod.Value;
                    break;
                case StatLayer.FinalPct:
                    finalPctBp += mod.Value;
                    break;
            }
        }

        // Chặn giảm quá -90% ở mỗi tầng % để không bị âm vô lý khi dính nhiều Debuff
        pctBp = Math.Max(-9_000L, pctBp);
        finalPctBp = Math.Max(-9_000L, finalPctBp);

        var basePlusAdd = Math.Max(0L, baseVal + add);
        var afterPct = basePlusAdd + (basePlusAdd * pctBp) / BasisPoints;
        var beforeFinalPct = Math.Max(0L, afterPct + finalAdd);
        var finalValue = beforeFinalPct + (beforeFinalPct * finalPctBp) / BasisPoints;

        var minAllowed = stat == StatType.Def ? 0L : 1L;
        var clamped = Math.Clamp(finalValue, minAllowed, int.MaxValue);
        return (int)clamped;
    }
}
