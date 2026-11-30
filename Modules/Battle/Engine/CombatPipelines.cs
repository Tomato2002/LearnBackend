using LearnBackend.Common.Numeric;
using LearnBackend.Common.Pipelines;
using LearnBackend.Modules.Battle.DTOs;

namespace LearnBackend.Modules.Battle.Engine;

public sealed class DeathMessage(
    int round,
    CombatUnit unit,
    List<BattleTurnLogDto> logs)
{
    public int Round => round;
    public CombatUnit Unit => unit;
    public List<BattleTurnLogDto> Logs => logs;
    public bool WasRevived { get; set; }
}

public sealed class TurnStartMessage(
    int round,
    CombatUnit actor,
    List<BattleTurnLogDto> logs,
    Pipeline<DeathMessage> beforeDeathPipeline)
{
    public int Round => round;
    public CombatUnit Actor => actor;
    public List<BattleTurnLogDto> Logs => logs;
    public Pipeline<DeathMessage> BeforeDeathPipeline => beforeDeathPipeline;
}

public sealed class DamageMessage(
    int round,
    CombatUnit attacker,
    CombatUnit target,
    string skillId,
    string skillLabel,
    int rawPower,
    List<BattleTurnLogDto> logs,
    Pipeline<DeathMessage> beforeDeathPipeline,
    bool allowReflect = true)
{
    public int Round => round;
    public CombatUnit Attacker => attacker;
    public CombatUnit Target => target;
    public string SkillId => skillId;
    public string SkillLabel => skillLabel;
    public List<BattleTurnLogDto> Logs => logs;
    public Pipeline<DeathMessage> BeforeDeathPipeline => beforeDeathPipeline;
    public bool AllowReflect => allowReflect;

    public int RawPower { get; set; } = Math.Max(1, rawPower);
    public int MitigatedDamage { get; set; }
    public int AbsorbedByShield { get; set; }
    public int FinalHpDamage { get; set; }
    public int ReflectedDamage { get; set; }
}

/// <summary>
/// Tập hợp 3 Pipeline chiến đấu cốt lõi (BeforeTurn, Damage, BeforeDeath) theo mẫu thiết kế của Edelstein:
/// Mọi Plug đều stateless nên khởi tạo 1 lần dùng chung an toàn tuyệt đối cho hàng nghìn trận đấu song song.
/// </summary>
public sealed class CombatPipelines
{
    public Pipeline<TurnStartMessage> BeforeTurn { get; } = new();
    public Pipeline<DamageMessage> Damage { get; } = new();
    public Pipeline<DeathMessage> BeforeDeath { get; } = new();

    public static CombatPipelines CreateDefault()
    {
        var pipelines = new CombatPipelines();

        // 1. BeforeDeath Pipeline: kiểm tra hồi sinh (Phoenix Rebirth...)
        pipelines.BeforeDeath.Add(PipelinePriority.High, new ReviveBuffPlug());

        // 2. BeforeTurn Pipeline: nhảy sát thương theo lượt (Burn/Regen) -> kiểm tra Choáng (Stun/Freeze)
        pipelines.BeforeTurn.Add(PipelinePriority.High, new PeriodicEffectPlug());
        pipelines.BeforeTurn.Add(PipelinePriority.Normal, new CrowdControlPlug());

        // 3. Damage Pipeline: Bất tử -> Giáp giảm thương -> Khiên hấp thụ -> Trừ máu (Default) -> Phản đòn (Thorns)
        pipelines.Damage.Add(PipelinePriority.Highest, new InvulnerabilityPlug());
        pipelines.Damage.Add(PipelinePriority.High, new ArmorMitigationPlug());
        pipelines.Damage.Add(PipelinePriority.Normal, new ShieldAbsorptionPlug());
        pipelines.Damage.AddDefault(new ApplyHpDamagePlug());
        pipelines.Damage.Add(PipelinePriority.PostProcess, new ThornsReflectPlug());

        return pipelines;
    }

    // --- Plugs cho BeforeDeath ---

    private sealed class ReviveBuffPlug : IPipelinePlug<DeathMessage>
    {
        public void Handle(IPipelineContext ctx, DeathMessage msg)
        {
            if (msg.Unit.IsAlive) return;

            var reviveBuff = msg.Unit.Buffs.FirstOrDefault(b =>
                b.Kind == CombatBuffKind.Revive && b.RemainingDuration > 0);

            if (reviveBuff is null) return;

            msg.Unit.RemoveBuff(reviveBuff);

            var pctBp = reviveBuff.EffectValue > 0 ? reviveBuff.EffectValue : 3_500; // Mặc định hồi 35% MaxHP
            var revivedHp = (int)Math.Clamp(
                (long)msg.Unit.MaxHp * pctBp / NumericStatSheet.BasisPoints,
                1L,
                msg.Unit.MaxHp);

            msg.Unit.Hp = revivedHp;
            msg.WasRevived = true;

            msg.Logs.Add(new BattleTurnLogDto(
                Round: msg.Round,
                ActorName: msg.Unit.Name,
                ActorSide: msg.Unit.Side,
                SkillId: string.IsNullOrEmpty(reviveBuff.SourceSkillId) ? "passive_revive" : reviveBuff.SourceSkillId,
                SkillLabel: reviveBuff.Label,
                ActionType: "Revive",
                TargetName: msg.Unit.Name,
                Amount: revivedHp,
                TargetHpAfter: msg.Unit.Hp,
                TargetMaxHp: msg.Unit.MaxHp,
                TargetDefeated: false));

            ctx.Cancel("Revived");
        }
    }

    // --- Plugs cho BeforeTurn ---

    private sealed class PeriodicEffectPlug : IPipelinePlug<TurnStartMessage>
    {
        public void Handle(IPipelineContext ctx, TurnStartMessage msg)
        {
            var actor = msg.Actor;
            if (!actor.IsAlive || actor.Buffs.Count == 0) return;

            var periodicBuffs = actor.Buffs
                .Where(b => b.RemainingDuration > 0 && b.Kind is CombatBuffKind.HealOverTime or CombatBuffKind.DamageOverTime)
                .ToList();

            foreach (var buff in periodicBuffs)
            {
                if (!actor.IsAlive) break;

                if (buff.Kind == CombatBuffKind.HealOverTime)
                {
                    var amount = Math.Max(1, buff.EffectValue);
                    var before = actor.Hp;
                    actor.Hp = Math.Min(actor.MaxHp, actor.Hp + amount);
                    var actual = actor.Hp - before;

                    msg.Logs.Add(new BattleTurnLogDto(
                        Round: msg.Round,
                        ActorName: string.IsNullOrEmpty(buff.CasterName) ? actor.Name : buff.CasterName,
                        ActorSide: string.IsNullOrEmpty(buff.CasterSide) ? actor.Side : buff.CasterSide,
                        SkillId: string.IsNullOrEmpty(buff.SourceSkillId) ? buff.BuffId : buff.SourceSkillId,
                        SkillLabel: buff.Label,
                        ActionType: "Heal",
                        TargetName: actor.Name,
                        Amount: actual,
                        TargetHpAfter: actor.Hp,
                        TargetMaxHp: actor.MaxHp,
                        TargetDefeated: false));
                }
                else if (buff.Kind == CombatBuffKind.DamageOverTime)
                {
                    var dmg = Math.Max(1, buff.EffectValue);
                    actor.Hp = Math.Max(0, actor.Hp - dmg);

                    msg.Logs.Add(new BattleTurnLogDto(
                        Round: msg.Round,
                        ActorName: string.IsNullOrEmpty(buff.CasterName) ? actor.Name : buff.CasterName,
                        ActorSide: string.IsNullOrEmpty(buff.CasterSide) ? actor.Side : buff.CasterSide,
                        SkillId: string.IsNullOrEmpty(buff.SourceSkillId) ? buff.BuffId : buff.SourceSkillId,
                        SkillLabel: buff.Label,
                        ActionType: "Damage",
                        TargetName: actor.Name,
                        Amount: dmg,
                        TargetHpAfter: actor.Hp,
                        TargetMaxHp: actor.MaxHp,
                        TargetDefeated: !actor.IsAlive));

                    if (!actor.IsAlive)
                    {
                        msg.BeforeDeathPipeline.Process(new DeathMessage(msg.Round, actor, msg.Logs));
                    }
                }

                buff.RemainingDuration--;
                if (buff.RemainingDuration <= 0)
                {
                    actor.RemoveBuff(buff);
                }
            }

            if (!actor.IsAlive)
            {
                ctx.Cancel("DefeatedByDot");
            }
        }
    }

    private sealed class CrowdControlPlug : IPipelinePlug<TurnStartMessage>
    {
        public void Handle(IPipelineContext ctx, TurnStartMessage msg)
        {
            var actor = msg.Actor;
            if (!actor.IsAlive)
            {
                ctx.Cancel("Dead");
                return;
            }

            var stunBuff = actor.Buffs.FirstOrDefault(b =>
                b.Kind == CombatBuffKind.CrowdControl &&
                b.RemainingDuration > 0 &&
                string.Equals(b.ControlSubType, "stun", StringComparison.OrdinalIgnoreCase));

            if (stunBuff is null) return;

            stunBuff.RemainingDuration--;
            if (stunBuff.RemainingDuration <= 0)
            {
                actor.RemoveBuff(stunBuff);
            }

            msg.Logs.Add(new BattleTurnLogDto(
                Round: msg.Round,
                ActorName: actor.Name,
                ActorSide: actor.Side,
                SkillId: string.IsNullOrEmpty(stunBuff.SourceSkillId) ? stunBuff.BuffId : stunBuff.SourceSkillId,
                SkillLabel: $"{stunBuff.Label} (Mất Lượt)",
                ActionType: "Control",
                TargetName: actor.Name,
                Amount: 0,
                TargetHpAfter: actor.Hp,
                TargetMaxHp: actor.MaxHp,
                TargetDefeated: false));

            ctx.Cancel("Stunned");
        }
    }

    // --- Plugs cho Damage ---

    private sealed class InvulnerabilityPlug : IPipelinePlug<DamageMessage>
    {
        public void Handle(IPipelineContext ctx, DamageMessage msg)
        {
            var invuln = msg.Target.Buffs.FirstOrDefault(b =>
                b.Kind == CombatBuffKind.Invulnerable && b.RemainingDuration > 0);

            if (invuln is null) return;

            msg.MitigatedDamage = 0;
            msg.FinalHpDamage = 0;

            msg.Logs.Add(new BattleTurnLogDto(
                Round: msg.Round,
                ActorName: msg.Attacker.Name,
                ActorSide: msg.Attacker.Side,
                SkillId: msg.SkillId,
                SkillLabel: $"{msg.SkillLabel} [Bị {invuln.Label} Vô Hiệu]",
                ActionType: "Shield",
                TargetName: msg.Target.Name,
                Amount: 0,
                TargetHpAfter: msg.Target.Hp,
                TargetMaxHp: msg.Target.MaxHp,
                TargetDefeated: false));

            ctx.Cancel("Invulnerable");
        }
    }

    private sealed class ArmorMitigationPlug : IPipelinePlug<DamageMessage>
    {
        public void Handle(IPipelineContext ctx, DamageMessage msg)
        {
            var mitigation = 100.0 / (100.0 + Math.Max(0, msg.Target.Def));
            var mitigated = Math.Max(1, (int)Math.Round(msg.RawPower * mitigation));
            msg.MitigatedDamage = mitigated;
            msg.FinalHpDamage = mitigated;
        }
    }

    private sealed class ShieldAbsorptionPlug : IPipelinePlug<DamageMessage>
    {
        public void Handle(IPipelineContext ctx, DamageMessage msg)
        {
            if (msg.FinalHpDamage <= 0 || msg.Target.Buffs.Count == 0) return;

            var shields = msg.Target.Buffs
                .Where(b => b.Kind == CombatBuffKind.Shield && b.RemainingDuration > 0 && b.ShieldAmount > 0)
                .ToList();

            if (shields.Count == 0) return;

            var remaining = msg.FinalHpDamage;
            var totalAbsorbed = 0;

            foreach (var shield in shields)
            {
                if (remaining <= 0) break;

                var absorbed = Math.Min(remaining, shield.ShieldAmount);
                shield.ShieldAmount -= absorbed;
                remaining -= absorbed;
                totalAbsorbed += absorbed;

                if (shield.ShieldAmount <= 0)
                {
                    msg.Target.RemoveBuff(shield);
                }
            }

            if (totalAbsorbed > 0)
            {
                msg.AbsorbedByShield = totalAbsorbed;
                msg.FinalHpDamage = remaining;

                msg.Logs.Add(new BattleTurnLogDto(
                    Round: msg.Round,
                    ActorName: msg.Attacker.Name,
                    ActorSide: msg.Attacker.Side,
                    SkillId: msg.SkillId,
                    SkillLabel: $"{msg.SkillLabel} (Khiên chắn {totalAbsorbed})",
                    ActionType: "Shield",
                    TargetName: msg.Target.Name,
                    Amount: totalAbsorbed,
                    TargetHpAfter: msg.Target.Hp,
                    TargetMaxHp: msg.Target.MaxHp,
                    TargetDefeated: false));
            }
        }
    }

    private sealed class ApplyHpDamagePlug : IPipelinePlug<DamageMessage>
    {
        public void Handle(IPipelineContext ctx, DamageMessage msg)
        {
            if (msg.FinalHpDamage <= 0) return;

            msg.Target.Hp = Math.Max(0, msg.Target.Hp - msg.FinalHpDamage);

            msg.Logs.Add(new BattleTurnLogDto(
                Round: msg.Round,
                ActorName: msg.Attacker.Name,
                ActorSide: msg.Attacker.Side,
                SkillId: msg.SkillId,
                SkillLabel: msg.SkillLabel,
                ActionType: "Damage",
                TargetName: msg.Target.Name,
                Amount: msg.FinalHpDamage,
                TargetHpAfter: msg.Target.Hp,
                TargetMaxHp: msg.Target.MaxHp,
                TargetDefeated: !msg.Target.IsAlive));

            if (!msg.Target.IsAlive)
            {
                msg.BeforeDeathPipeline.Process(new DeathMessage(msg.Round, msg.Target, msg.Logs));
            }
        }
    }

    private sealed class ThornsReflectPlug : IPipelinePlug<DamageMessage>
    {
        public void Handle(IPipelineContext ctx, DamageMessage msg)
        {
            if (!msg.AllowReflect || msg.MitigatedDamage <= 0) return;
            if (ReferenceEquals(msg.Attacker, msg.Target) || !msg.Attacker.IsAlive) return;

            var thornsBp = msg.Target.Buffs
                .Where(b => b.Kind == CombatBuffKind.Thorns && b.RemainingDuration > 0)
                .Sum(b => b.EffectValue);

            if (thornsBp <= 0) return;

            var reflected = Math.Max(1, (int)((long)msg.MitigatedDamage * thornsBp / NumericStatSheet.BasisPoints));
            msg.ReflectedDamage = reflected;
            msg.Attacker.Hp = Math.Max(0, msg.Attacker.Hp - reflected);

            msg.Logs.Add(new BattleTurnLogDto(
                Round: msg.Round,
                ActorName: msg.Target.Name,
                ActorSide: msg.Target.Side,
                SkillId: "passive_thorns",
                SkillLabel: "Phản Đòn Gai",
                ActionType: "Damage",
                TargetName: msg.Attacker.Name,
                Amount: reflected,
                TargetHpAfter: msg.Attacker.Hp,
                TargetMaxHp: msg.Attacker.MaxHp,
                TargetDefeated: !msg.Attacker.IsAlive));

            if (!msg.Attacker.IsAlive)
            {
                msg.BeforeDeathPipeline.Process(new DeathMessage(msg.Round, msg.Attacker, msg.Logs));
            }
        }
    }
}
