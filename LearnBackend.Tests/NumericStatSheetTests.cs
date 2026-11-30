using LearnBackend.Common.Numeric;
using LearnBackend.Modules.Hero;
using LearnBackend.Modules.Hero.Entities;
using LearnBackend.Modules.Inventory.Entities;
using LearnBackend.Modules.MasterData.Models;

namespace LearnBackend.Tests;

public class NumericStatSheetTests
{
    [Fact]
    public void FiveLayerFormula_ComputesAndRecalculatesWithoutRoundingDrift()
    {
        // Base ATK = 200
        var sheet = new NumericStatSheet(baseMaxHp: 1000, baseAtk: 200, baseDef: 100, baseSpeed: 100);
        var changedEvents = 0;
        sheet.StatChanged += (_, _, _) => changedEvents++;

        // +50 Add -> BasePlusAdd = 250
        sheet.AddModifier("passive", StatType.Atk, StatLayer.Add, 50);
        // +20% Pct (2000 bp) -> AfterPct = 250 * 1.20 = 300
        sheet.AddModifier("level_scaling", StatType.Atk, StatLayer.Pct, 2_000);
        // +40 FinalAdd (trang bị) -> BeforeFinalPct = 340
        sheet.AddModifier("gear:sword", StatType.Atk, StatLayer.FinalAdd, 40);
        // +25% FinalPct (Buff Berserk) -> Final = 340 * 1.25 = 425
        sheet.AddModifier("buff:berserk", StatType.Atk, StatLayer.FinalPct, 2_500);

        Assert.Equal(425, sheet.Atk);
        Assert.Equal(4, changedEvents);

        // Khi hết Buff Berserk -> gỡ theo SourceKey, chỉ số quay về đúng 340 tuyệt đối không lệch 1 đơn vị
        var removed = sheet.RemoveModifiersBySource("buff:berserk");
        Assert.Equal(1, removed);
        Assert.Equal(340, sheet.Atk);

        // Tháo kiếm -> quay về đúng 300
        sheet.RemoveModifiersBySource("gear:sword");
        Assert.Equal(300, sheet.Atk);
    }

    [Fact]
    public void HeroStatCalculator_AppliesRareEquipmentFinalPctBonuses()
    {
        var template = new HeroConfig
        {
            Id = "hero_ignis",
            Name = "Ignis",
            BaseHp = 1000,
            BaseAtk = 200,
            BaseDef = 100,
            BaseSpeed = 110
        };

        var hero = new PlayerHero
        {
            Id = Guid.NewGuid(),
            HeroTemplateId = "hero_ignis",
            Level = 2 // +10% HP (1100), +10% ATK (220), +8% DEF (108), +1 SPD (111)
        };

        var ringId = Guid.NewGuid();
        var gear = new List<EquipmentInstance>
        {
            new()
            {
                Id = ringId,
                TemplateId = "ring_flame",
                BonusAtk = 80, // 220 + 80 = 300
                BonusHp = 100, // 1100 + 100 = 1200
                BonusDef = 12  // 108 + 12 = 120
            }
        };

        var itemConfigs = new Dictionary<string, ItemConfig>
        {
            ["ring_flame"] = new ItemConfig
            {
                Id = "ring_flame",
                Category = "Equipment",
                AtkPctBp = 1_000, // +10% FinalPct -> 300 * 1.10 = 330
                HpPctBp = 500     // +5% FinalPct  -> 1200 * 1.05 = 1260
            }
        };

        var stats = HeroStatCalculator.Calculate(template, hero, gear, itemConfigs);

        Assert.Equal(1260, stats.MaxHp);
        Assert.Equal(330, stats.Atk);
        Assert.Equal(120, stats.Def);
        Assert.Equal(111, stats.Speed);
    }
}
