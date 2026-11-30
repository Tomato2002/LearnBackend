namespace LearnBackend.Common.Conditions;

public readonly record struct ConditionValue
{
    public enum ValueKind { Null, Number, Boolean, Text }

    public ValueKind Kind { get; }
    public double NumberValue { get; }
    public bool BoolValue { get; }
    public string? TextValue { get; }

    private ConditionValue(ValueKind kind, double num, bool b, string? text)
    {
        Kind = kind;
        NumberValue = num;
        BoolValue = b;
        TextValue = text;
    }

    public static ConditionValue Null => new(ValueKind.Null, 0, false, null);
    public static ConditionValue FromNumber(double value) => new(ValueKind.Number, value, value != 0, null);
    public static ConditionValue FromBool(bool value) => new(ValueKind.Boolean, value ? 1 : 0, value, null);
    public static ConditionValue FromString(string? value) =>
        value is null ? Null : new(ValueKind.Text, 0, !string.IsNullOrEmpty(value), value);

    public bool AsBool() => Kind switch
    {
        ValueKind.Boolean => BoolValue,
        ValueKind.Number => NumberValue != 0,
        ValueKind.Text => !string.IsNullOrEmpty(TextValue),
        _ => false
    };
}

/// <summary>
/// Ngữ cảnh dữ liệu truyền vào bộ đánh giá biểu thức điều kiện (ConditionEvaluator).
/// Cho phép truy vấn biến (vd: player.level, guild.joined) và hàm có tham số (vd: stage.cleared('stage_1_1')).
/// </summary>
public interface IConditionContext
{
    ConditionValue ResolveVariable(string path);
    ConditionValue InvokeFunction(string name, IReadOnlyList<ConditionValue> args);
}

/// <summary>
/// Bản cài đặt chuẩn của IConditionContext cho trạng thái hiện tại của Player.
/// </summary>
public sealed class PlayerConditionContext : IConditionContext
{
    public int PlayerLevel { get; init; } = 1;
    public long Gold { get; init; }
    public long Gems { get; init; }
    public int ArenaRating { get; init; } = 1000;
    public int ArenaWins { get; init; }
    public bool GuildJoined { get; init; }
    public int GuildBossLevel { get; init; }
    public int HeroCount { get; init; }
    public int MaxHeroLevel { get; init; } = 1;
    public IReadOnlySet<string> ClearedStageIds { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlySet<string> OwnedHeroTemplateIds { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, int> ItemQuantities { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, ConditionValue> ExtraVariables { get; init; } = new Dictionary<string, ConditionValue>(StringComparer.OrdinalIgnoreCase);

    public ConditionValue ResolveVariable(string path)
    {
        if (ExtraVariables.TryGetValue(path, out var extra))
            return extra;

        return path.ToLowerInvariant() switch
        {
            "player.level" => ConditionValue.FromNumber(PlayerLevel),
            "player.gold" => ConditionValue.FromNumber(Gold),
            "player.gems" => ConditionValue.FromNumber(Gems),
            "player.arenarating" => ConditionValue.FromNumber(ArenaRating),
            "player.arenawins" => ConditionValue.FromNumber(ArenaWins),
            "guild.joined" => ConditionValue.FromBool(GuildJoined),
            "guild.bosslevel" => ConditionValue.FromNumber(GuildBossLevel),
            "hero.count" => ConditionValue.FromNumber(HeroCount),
            "hero.maxlevel" => ConditionValue.FromNumber(MaxHeroLevel),
            _ => ConditionValue.Null
        };
    }

    public ConditionValue InvokeFunction(string name, IReadOnlyList<ConditionValue> args)
    {
        var firstText = args.Count > 0 ? args[0].TextValue ?? string.Empty : string.Empty;

        return name.ToLowerInvariant() switch
        {
            "stage.cleared" => ConditionValue.FromBool(!string.IsNullOrEmpty(firstText) && ClearedStageIds.Contains(firstText)),
            "hero.has" => ConditionValue.FromBool(!string.IsNullOrEmpty(firstText) && OwnedHeroTemplateIds.Contains(firstText)),
            "item.count" => ConditionValue.FromNumber(!string.IsNullOrEmpty(firstText) && ItemQuantities.TryGetValue(firstText, out var qty) ? qty : 0),
            _ => throw new FormatException($"Hàm điều kiện không được hỗ trợ: '{name}'.")
        };
    }
}
