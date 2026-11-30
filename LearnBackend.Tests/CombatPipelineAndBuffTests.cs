using LearnBackend.Common.Numeric;
using LearnBackend.Modules.Battle.DTOs;
using LearnBackend.Modules.Battle.Engine;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace LearnBackend.Tests;

public class CombatPipelineAndBuffTests
{
    [Fact]
    public void DamagePipeline_ShieldAbsorbsDamageBeforeHpAndThornsReflectsToAttacker()
    {
        var pipelines = CombatPipelines.CreateDefault();
        var logs = new List<BattleTurnLogDto>();

        var attacker = new CombatUnit
        {
            Id = "e1", Name = "Wolf", Side = "Enemy",
            MaxHp = 500, Hp = 500, Atk = 150, Def = 0, Speed = 100
        };

        var defender = new CombatUnit
        {
            Id = "h1", Name = "Arthur", Side = "Hero",
            MaxHp = 1000, Hp = 1000, Atk = 120, Def = 100, Speed = 100 // Def 100 -> 50% mitigation
        };

        // Gắn Khiên 60 HP và Phản đòn 20% (2000 bp)
        defender.ApplyBuff(new CombatBuff
        {
            BuffId = "holy_shield",
            Label = "Khiên Ánh Sáng",
            Kind = CombatBuffKind.Shield,
            ShieldAmount = 60,
            RemainingDuration = 2
        });
        defender.ApplyBuff(new CombatBuff
        {
            BuffId = "knight_thorns",
            Label = "Giáp Gai",
            Kind = CombatBuffKind.Thorns,
            EffectValue = 2_000,
            RemainingDuration = 2
        });

        // RawPower = 200, Def = 100 -> MitigatedDamage = 100
        // Khiên chắn 60 -> FinalHpDamage = 40 -> HP Arthur còn 960, Khiên vỡ!
        // Phản đòn 20% của 100 = 20 DMG ngược lại Wolf -> HP Wolf còn 480!
        var msg = new DamageMessage(1, attacker, defender, "enemy_bite", "Cắn Xé", 200, logs, pipelines.BeforeDeath);
        pipelines.Damage.Process(msg);

        Assert.Equal(100, msg.MitigatedDamage);
        Assert.Equal(60, msg.AbsorbedByShield);
        Assert.Equal(40, msg.FinalHpDamage);
        Assert.Equal(20, msg.ReflectedDamage);
        Assert.Equal(960, defender.Hp);
        Assert.Equal(0, defender.TotalShield);
        Assert.Equal(480, attacker.Hp);
        Assert.Contains(logs, l => l.ActionType == "Shield" && l.Amount == 60);
    }

    [Fact]
    public void BeforeDeathPipeline_PhoenixRebirthPreventsLethalHitOnceAndRestoresHp()
    {
        var pipelines = CombatPipelines.CreateDefault();
        var logs = new List<BattleTurnLogDto>();

        var boss = new CombatUnit { Id = "b1", Name = "Dragon", Side = "Enemy", MaxHp = 2000, Hp = 2000, Atk = 500, Def = 50, Speed = 100 };
        var ignis = new CombatUnit { Id = "h1", Name = "Ignis", Side = "Hero", MaxHp = 1000, Hp = 120, Atk = 200, Def = 0, Speed = 120 };

        ignis.ApplyBuff(new CombatBuff
        {
            BuffId = "phoenix_rebirth",
            Label = "Ấn Bất Tử Điểu",
            Kind = CombatBuffKind.Revive,
            EffectValue = 3_500, // 35% MaxHP = 350 HP
            RemainingDuration = 3,
            SourceSkillId = "skill_phoenix_rebirth"
        });

        // Đòn chí tử lần 1 -> Ignis kích hoạt Ấn Bất Tử Điểu, hồi sinh với 350 HP!
        pipelines.Damage.Process(new DamageMessage(1, boss, ignis, "skill_fireball", "Hơi Thở Rồng", 500, logs, pipelines.BeforeDeath));
        Assert.True(ignis.IsAlive);
        Assert.Equal(350, ignis.Hp);
        Assert.False(ignis.HasBuff("phoenix_rebirth"));
        Assert.Contains(logs, l => l.ActionType == "Revive" && l.Amount == 350);

        // Đòn chí tử lần 2 -> Ấn đã dùng hết, Ignis bị hạ gục thật sự
        pipelines.Damage.Process(new DamageMessage(2, boss, ignis, "skill_fireball", "Hơi Thở Rồng", 500, logs, pipelines.BeforeDeath));
        Assert.False(ignis.IsAlive);
        Assert.Equal(0, ignis.Hp);
    }

    [Fact]
    public void TurnBasedCombatEngine_HandlesStunSilenceBurnAndBuffExpirationCorrectly()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var runner = new LuaSkillRunner(new StubEnv(repoRoot));
        var engine = new TurnBasedCombatEngine(runner);

        var hero = new CombatUnit
        {
            Id = "h1", Name = "Arthur", Side = "Hero",
            MaxHp = 1500, Hp = 1500, Atk = 180, Def = 100, Speed = 110,
            SkillIds = ["skill_slash", "skill_holy_shield"]
        };
        // Khoá tuyệt chiêu (Silence) trong 2 vòng đầu -> Lượt 2 của Arthur phải dùng skill_slash thay vì skill_holy_shield!
        hero.ApplyBuff(new CombatBuff
        {
            BuffId = "dark_silence",
            Label = "Câm Lặng",
            Kind = CombatBuffKind.CrowdControl,
            ControlSubType = "silence",
            RemainingDuration = 2
        });

        var enemy = new CombatUnit
        {
            Id = "e1", Name = "Ogre", Side = "Enemy",
            MaxHp = 1200, Hp = 1200, Atk = 100, Def = 40, Speed = 90,
            SkillIds = ["enemy_bite"]
        };
        // Làm choáng Ogre 1 lượt + Đốt 50 DMG mỗi lượt trong 2 lượt
        enemy.ApplyBuff(new CombatBuff
        {
            BuffId = "frost_freeze",
            Label = "Đóng Băng",
            Kind = CombatBuffKind.CrowdControl,
            ControlSubType = "stun",
            RemainingDuration = 1
        });
        enemy.ApplyBuff(new CombatBuff
        {
            BuffId = "burn",
            Label = "Thiêu Đốt",
            Kind = CombatBuffKind.DamageOverTime,
            EffectValue = 50,
            RemainingDuration = 2,
            CasterName = "Arthur",
            CasterSide = "Hero",
            SourceSkillId = "skill_fireball"
        });

        var result = engine.Simulate([hero], [enemy], seed: 2026);

        Assert.True(result.IsVictory);
        // Round 1: Ogre bị mất lượt do Đóng Băng
        Assert.Contains(result.Logs, l => l.Round == 1 && l.ActionType == "Control" && l.TargetName == "Ogre");
        // Round 1: Ogre chịu đúng 50 sát thương Thiêu Đốt đầu lượt
        Assert.Contains(result.Logs, l => l.Round == 1 && l.SkillLabel == "Thiêu Đốt" && l.Amount == 50);
        // Round 2: Arthur đang dính Câm Lặng nên dùng skill_slash thay vì skill_holy_shield
        var arthurRound2Cast = result.Logs.First(l => l.Round == 2 && l.ActorName == "Arthur" && l.ActionType == "Damage");
        Assert.Equal("skill_slash", arthurRound2Cast.SkillId);
        // Round 4+: Câm Lặng đã hết hạn, Arthur tung được skill_holy_shield dựng Khiên Ánh Sáng!
        Assert.Contains(result.Logs, l => l.ActorName == "Arthur" && l.SkillId == "skill_holy_shield" && l.ActionType == "Buff");
    }

    private sealed class StubEnv(string root) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "LearnBackend.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = root;
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
