using LearnBackend.Modules.Battle.DTOs;

namespace LearnBackend.Modules.Battle.Engine;

public sealed record BattleSimulationResult(
    bool IsVictory,
    int TotalRounds,
    int RandomSeed,
    List<BattleUnitSummaryDto> FinalUnits,
    List<BattleTurnLogDto> Logs);

/// <summary>
/// Bộ mô phỏng chiến đấu theo lượt tất định v2 (Stage 5A - Deterministic Turn-Based Combat Engine):
/// - Cùng Đội hình + Quái + Seed -> luôn cho ra kết quả giống nhau 100%.
/// - Lượt đánh sắp xếp theo Speed động từ NumericStatSheet (Buff/Debuff Speed có hiệu lực ngay vòng kế tiếp).
/// - Mọi giai đoạn (BeforeTurn, Damage, BeforeDeath) đều chạy qua Hookable CombatPipelines.
/// - Mọi Skill đều chạy qua LuaSkillRunner (MoonSharp Sandbox + VM Object Pool).
/// </summary>
public sealed class TurnBasedCombatEngine(
    LuaSkillRunner luaSkillRunner,
    CombatPipelines? pipelines = null)
{
    private const int MaxRounds = 30;
    private readonly CombatPipelines _pipelines = pipelines ?? CombatPipelines.CreateDefault();

    public CombatPipelines Pipelines => _pipelines;

    public BattleSimulationResult Simulate(
        List<CombatUnit> heroes,
        List<CombatUnit> enemies,
        int seed)
    {
        var rng = new Random(seed);
        var logs = new List<BattleTurnLogDto>();
        var allUnits = heroes.Concat(enemies).ToList();

        var round = 0;
        while (round < MaxRounds && heroes.Any(static h => h.IsAlive) && enemies.Any(static e => e.IsAlive))
        {
            round++;

            // Sắp xếp thứ tự ra đòn theo Speed động giảm dần (bằng nhau thì ưu tiên phe Hero)
            var turnOrder = allUnits
                .Where(static u => u.IsAlive)
                .OrderByDescending(static u => u.Speed)
                .ThenBy(static u => u.Side == "Hero" ? 0 : 1)
                .ToList();

            foreach (var actor in turnOrder)
            {
                if (!actor.IsAlive) continue;

                // 1. Chạy BeforeTurn Pipeline (nhảy DoT/HoT, kiểm tra Stun/Freeze, kiểm tra Hồi sinh nếu chết vì DoT)
                var turnCtx = _pipelines.BeforeTurn.Process(
                    new TurnStartMessage(round, actor, logs, _pipelines.BeforeDeath));

                if (!heroes.Any(static h => h.IsAlive) || !enemies.Any(static e => e.IsAlive))
                {
                    break;
                }

                if (turnCtx.IsCancelled || !actor.IsAlive)
                {
                    continue;
                }

                var allies = actor.Side == "Hero" ? heroes : enemies;
                var opponents = actor.Side == "Hero" ? enemies : heroes;

                var target = opponents.FirstOrDefault(static o => o.IsAlive);
                if (target is null) break;

                actor.TurnCounter++;

                // 2. Chọn kỹ năng (nếu dính Silence thì bị ép dùng đòn cơ bản, không thể tung tuyệt chiêu)
                var skillId = SelectSkill(actor);

                var ctx = new LuaBattleContext(
                    round: round,
                    skillId: skillId,
                    caster: actor,
                    primaryTarget: target,
                    allies: allies,
                    opponents: opponents,
                    seededRng: rng,
                    logs: logs,
                    pipelines: _pipelines);

                luaSkillRunner.ExecuteSkill(skillId, ctx);

                if (!heroes.Any(static h => h.IsAlive) || !enemies.Any(static e => e.IsAlive))
                {
                    break;
                }
            }

            // 3. Cuối vòng: giảm thời lượng các Buff theo vòng (Shield, StatModifier, Revive, Thorns, Silence...)
            if (heroes.Any(static h => h.IsAlive) && enemies.Any(static e => e.IsAlive))
            {
                foreach (var unit in allUnits)
                {
                    if (unit.IsAlive)
                    {
                        unit.TickRoundEndBuffs();
                    }
                }
            }
        }

        var isVictory = heroes.Any(static h => h.IsAlive) && !enemies.Any(static e => e.IsAlive);
        var summaries = allUnits
            .Select(static u => new BattleUnitSummaryDto(u.Name, u.Side, u.Hp, u.MaxHp, u.IsAlive))
            .ToList();

        return new BattleSimulationResult(isVictory, round, seed, summaries, logs);
    }

    private static string SelectSkill(CombatUnit actor)
    {
        if (actor.SkillIds.Count == 0) return "basic_attack";
        if (actor.SkillIds.Count == 1 || actor.IsSilenced) return actor.SkillIds[0];

        return (actor.TurnCounter % 2 == 0) ? actor.SkillIds[1] : actor.SkillIds[0];
    }
}
