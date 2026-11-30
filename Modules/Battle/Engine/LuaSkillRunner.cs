using System.Collections.Concurrent;
using System.Collections.Frozen;
using LearnBackend.Common.Numeric;
using LearnBackend.Modules.Battle.DTOs;
using MoonSharp.Interpreter;

namespace LearnBackend.Modules.Battle.Engine;

/// <summary>
/// Proxy chỉ đọc bọc quanh CombatUnit để truyền an toàn vào môi trường Lua.
/// Lua chỉ được đọc chỉ số động (từ NumericStatSheet) & trạng thái Buff; mọi tác động đều đi qua LuaBattleContext.
/// </summary>
public sealed class LuaUnitProxy(CombatUnit unit)
{
    [MoonSharpHidden]
    public CombatUnit Inner => unit;

    public string name => unit.Name;
    public int hp => unit.Hp;
    public int max_hp => unit.MaxHp;
    public int atk => unit.Atk;
    public int def => unit.Def;
    public int speed => unit.Speed;
    public int shield => unit.TotalShield;

    public bool has_buff(string buffId) => unit.HasBuff(buffId);
}

/// <summary>
/// Bộ API Sandbox mà C# cung cấp cho file script .lua gọi trong hàm on_cast(ctx) (Stage 5A):
/// - Mọi sát thương đi qua CombatPipelines.Damage (Invulnerable -> Armor -> Shield -> HP -> BeforeDeath/Revive -> Thorns).
/// - Hỗ trợ gắn Shield, Stat Buff/Debuff (NumericStatSheet) và Status (Burn, Regen, Stun, Silence, Revive, Thorns).
/// </summary>
public sealed class LuaBattleContext(
    int round,
    string skillId,
    CombatUnit caster,
    CombatUnit primaryTarget,
    List<CombatUnit> allies,
    List<CombatUnit> opponents,
    Random seededRng,
    List<BattleTurnLogDto> logs,
    CombatPipelines pipelines)
{
    public LuaUnitProxy get_caster() => new(caster);

    public LuaUnitProxy get_target() => new(primaryTarget);

    public LuaUnitProxy get_lowest_hp_ally()
    {
        var lowest = allies
            .Where(a => a.IsAlive)
            .OrderBy(a => (double)a.Hp / Math.Max(1, a.MaxHp))
            .FirstOrDefault() ?? caster;
        return new LuaUnitProxy(lowest);
    }

    public List<LuaUnitProxy> get_all_allies()
        => allies.Where(a => a.IsAlive).Select(static a => new LuaUnitProxy(a)).ToList();

    public List<LuaUnitProxy> get_all_enemies()
        => opponents.Where(e => e.IsAlive).Select(static e => new LuaUnitProxy(e)).ToList();

    public int random_int(int minInclusive, int maxInclusive)
    {
        if (maxInclusive < minInclusive) (minInclusive, maxInclusive) = (maxInclusive, minInclusive);
        return seededRng.Next(minInclusive, maxInclusive + 1);
    }

    public int deal_damage(LuaUnitProxy targetProxy, int rawPower, string label)
    {
        var target = targetProxy.Inner;
        if (!target.IsAlive) return 0;

        var msg = new DamageMessage(
            round: round,
            attacker: caster,
            target: target,
            skillId: skillId,
            skillLabel: label,
            rawPower: rawPower,
            logs: logs,
            beforeDeathPipeline: pipelines.BeforeDeath);

        pipelines.Damage.Process(msg);
        return msg.FinalHpDamage;
    }

    public int heal(LuaUnitProxy targetProxy, int amount, string label)
    {
        var target = targetProxy.Inner;
        if (!target.IsAlive) return 0;

        var safeAmount = Math.Max(1, amount);
        var before = target.Hp;
        target.Hp = Math.Min(target.MaxHp, target.Hp + safeAmount);
        var actualHeal = target.Hp - before;

        logs.Add(new BattleTurnLogDto(
            Round: round,
            ActorName: caster.Name,
            ActorSide: caster.Side,
            SkillId: skillId,
            SkillLabel: label,
            ActionType: "Heal",
            TargetName: target.Name,
            Amount: actualHeal,
            TargetHpAfter: target.Hp,
            TargetMaxHp: target.MaxHp,
            TargetDefeated: false));

        return actualHeal;
    }

    public void add_shield(LuaUnitProxy targetProxy, int shieldAmount, int durationRounds, string buffId, string label)
    {
        var target = targetProxy.Inner;
        if (!target.IsAlive) return;

        var safeShield = Math.Max(1, shieldAmount);
        var safeDuration = Math.Clamp(durationRounds, 1, 10);

        target.ApplyBuff(new CombatBuff
        {
            BuffId = buffId,
            Label = label,
            Kind = CombatBuffKind.Shield,
            ShieldAmount = safeShield,
            RemainingDuration = safeDuration,
            CasterName = caster.Name,
            CasterSide = caster.Side,
            SourceSkillId = skillId
        });

        logs.Add(new BattleTurnLogDto(
            Round: round,
            ActorName: caster.Name,
            ActorSide: caster.Side,
            SkillId: skillId,
            SkillLabel: label,
            ActionType: "Buff",
            TargetName: target.Name,
            Amount: safeShield,
            TargetHpAfter: target.Hp,
            TargetMaxHp: target.MaxHp,
            TargetDefeated: false));
    }

    /// <summary>
    /// Gắn Buff/Debuff thay đổi chỉ số theo % (Basis Points: +2000 = +20%, -2000 = -20%) vào NumericStatSheet.
    /// </summary>
    public void add_stat_buff(LuaUnitProxy targetProxy, string statName, int pctBp, int durationRounds, string buffId, string label)
    {
        var target = targetProxy.Inner;
        if (!target.IsAlive || pctBp == 0) return;

        var statType = statName.Trim().ToLowerInvariant() switch
        {
            "max_hp" or "maxhp" or "hp" => StatType.MaxHp,
            "atk" or "attack" => StatType.Atk,
            "def" or "defense" => StatType.Def,
            "speed" or "spd" => StatType.Speed,
            _ => throw new InvalidOperationException($"Stat '{statName}' không hợp lệ trong Lua script '{skillId}'.")
        };

        var clampedBp = Math.Clamp(pctBp, -8_000, 30_000);
        var safeDuration = Math.Clamp(durationRounds, 1, 10);

        target.ApplyBuff(new CombatBuff
        {
            BuffId = buffId,
            Label = label,
            Kind = CombatBuffKind.StatModifier,
            TargetStat = statType,
            StatPctBp = clampedBp,
            RemainingDuration = safeDuration,
            CasterName = caster.Name,
            CasterSide = caster.Side,
            SourceSkillId = skillId
        });

        logs.Add(new BattleTurnLogDto(
            Round: round,
            ActorName: caster.Name,
            ActorSide: caster.Side,
            SkillId: skillId,
            SkillLabel: label,
            ActionType: clampedBp >= 0 ? "Buff" : "Debuff",
            TargetName: target.Name,
            Amount: Math.Abs(clampedBp) / 100, // Hiển thị % trực quan (vd: 2000 bp -> 20%)
            TargetHpAfter: target.Hp,
            TargetMaxHp: target.MaxHp,
            TargetDefeated: false));
    }

    /// <summary>
    /// Gắn hiệu ứng trạng thái đặc biệt: "burn", "regen", "stun", "silence", "revive", "thorns", "invulnerable".
    /// </summary>
    public void add_status(LuaUnitProxy targetProxy, string kind, int value, int durationTurns, string buffId, string label)
    {
        var target = targetProxy.Inner;
        if (!target.IsAlive) return;

        var safeDuration = Math.Clamp(durationTurns, 1, 10);
        var normalized = kind.Trim().ToLowerInvariant();

        var (buffKind, subType, safeVal, actionType) = normalized switch
        {
            "burn" or "poison" or "dot" => (CombatBuffKind.DamageOverTime, string.Empty, Math.Max(1, value), "Debuff"),
            "regen" or "hot" => (CombatBuffKind.HealOverTime, string.Empty, Math.Max(1, value), "Buff"),
            "stun" or "freeze" => (CombatBuffKind.CrowdControl, "stun", 0, "Debuff"),
            "silence" => (CombatBuffKind.CrowdControl, "silence", 0, "Debuff"),
            "revive" => (CombatBuffKind.Revive, string.Empty, Math.Clamp(value, 500, 10_000), "Buff"),
            "thorns" => (CombatBuffKind.Thorns, string.Empty, Math.Clamp(value, 100, 10_000), "Buff"),
            "invulnerable" => (CombatBuffKind.Invulnerable, string.Empty, 0, "Buff"),
            _ => throw new InvalidOperationException($"Loại status '{kind}' không hợp lệ trong Lua script '{skillId}'.")
        };

        target.ApplyBuff(new CombatBuff
        {
            BuffId = buffId,
            Label = label,
            Kind = buffKind,
            ControlSubType = subType,
            EffectValue = safeVal,
            RemainingDuration = safeDuration,
            CasterName = caster.Name,
            CasterSide = caster.Side,
            SourceSkillId = skillId
        });

        logs.Add(new BattleTurnLogDto(
            Round: round,
            ActorName: caster.Name,
            ActorSide: caster.Side,
            SkillId: skillId,
            SkillLabel: label,
            ActionType: actionType,
            TargetName: target.Name,
            Amount: safeVal,
            TargetHpAfter: target.Hp,
            TargetMaxHp: target.MaxHp,
            TargetDefeated: false));
    }
}

/// <summary>
/// Singleton quản lý và thực thi Skill Lua trong Sandbox (MoonSharp) có OBJECT POOL:
/// - Không còn new Script() + DoString() lại ở mỗi lượt đánh (giảm mạnh CPU & GC ở 10k CCU).
/// - Mỗi skillId có 1 pool các VM đã biên dịch sẵn hàm on_cast(ctx); mượn chạy xong trả lại pool an toàn đa luồng.
/// </summary>
public sealed class LuaSkillRunner
{
    private const int MaxPoolSizePerSkill = 64;

    private readonly FrozenDictionary<string, string> _skillScripts;
    private readonly FrozenDictionary<string, ConcurrentBag<CompiledSkillVm>> _vmPools;

    static LuaSkillRunner()
    {
        UserData.RegisterType<LuaUnitProxy>();
        UserData.RegisterType<LuaBattleContext>();
    }

    public LuaSkillRunner(IWebHostEnvironment env)
    {
        var scriptsDir = Path.Combine(env.ContentRootPath, "Data", "Scripts", "Skills");
        var sourceDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var poolDict = new Dictionary<string, ConcurrentBag<CompiledSkillVm>>(StringComparer.OrdinalIgnoreCase);

        if (Directory.Exists(scriptsDir))
        {
            foreach (var file in Directory.GetFiles(scriptsDir, "*.lua"))
            {
                var skillId = Path.GetFileNameWithoutExtension(file);
                var code = File.ReadAllText(file);
                sourceDict[skillId] = code;

                // Khởi tạo sẵn 2 VM đã biên dịch trong pool để ấm máy (warm-up) ngay lúc startup
                var bag = new ConcurrentBag<CompiledSkillVm>();
                bag.Add(CompileVm(skillId, code));
                bag.Add(CompileVm(skillId, code));
                poolDict[skillId] = bag;
            }
        }

        _skillScripts = sourceDict.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
        _vmPools = poolDict.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyDictionary<string, string> GetLoadedScripts() => _skillScripts;

    public void ExecuteSkill(string skillId, LuaBattleContext context)
    {
        if (!_skillScripts.TryGetValue(skillId, out var luaCode) ||
            !_vmPools.TryGetValue(skillId, out var pool))
        {
            var caster = context.get_caster();
            context.deal_damage(context.get_target(), caster.atk, "Đòn Đánh Thường");
            return;
        }

        // Mượn VM đã biên dịch sẵn từ Pool (không cần parse/compile lại Lua!)
        var vm = pool.TryTake(out var pooled) ? pooled : CompileVm(skillId, luaCode);
        var healthy = true;

        try
        {
            vm.Script.Call(vm.OnCastFunc, context);
        }
        catch
        {
            healthy = false;
            throw;
        }
        finally
        {
            // Chỉ trả VM sạch về pool và giữ giới hạn MaxPoolSizePerSkill để không phình RAM
            if (healthy && pool.Count < MaxPoolSizePerSkill)
            {
                pool.Add(vm);
            }
        }
    }

    private static CompiledSkillVm CompileVm(string skillId, string luaCode)
    {
        // Preset_SoftSandbox: chỉ cho phép toán học, chuỗi, bảng cơ bản — CẤM os/io/debug!
        var script = new Script(CoreModules.Preset_SoftSandbox);
        script.DoString(luaCode, codeFriendlyName: $"{skillId}.lua");

        var onCast = script.Globals.Get("on_cast");
        if (onCast.Type != DataType.Function)
        {
            throw new InvalidOperationException($"File {skillId}.lua thiếu hàm on_cast(ctx).");
        }

        return new CompiledSkillVm(script, onCast);
    }

    private sealed record CompiledSkillVm(Script Script, DynValue OnCastFunc);
}
