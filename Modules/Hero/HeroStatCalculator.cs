using LearnBackend.Common.Numeric;
using LearnBackend.Modules.Hero.Entities;
using LearnBackend.Modules.Inventory.Entities;
using LearnBackend.Modules.MasterData.Models;

namespace LearnBackend.Modules.Hero;

public sealed record ComputedHeroStats(int MaxHp, int Atk, int Def, int Speed);

/// <summary>
/// Tính toán chỉ số của Hero thông qua NumericStatSheet 5 tầng (Stage 5A - lấy cảm hứng từ ET Framework):
/// - Base: Chỉ số gốc từ HeroConfig (MasterData)
/// - Pct: Tăng trưởng theo Level (+10% HP/ATK, +8% DEF mỗi cấp vượt Lv.1)
/// - FinalAdd: Cộng chỉ số phẳng từ Trang bị đang mặc (+1 Speed mỗi cấp + BonusHp/Atk/Def của Gear)
/// - FinalPct: Cộng % từ Trang bị hiếm (ItemConfig.*PctBp) và sẵn sàng gắn/gỡ Buff/Debuff trong trận!
/// </summary>
public static class HeroStatCalculator
{
    public const string LevelScalingSource = "level_scaling";

    public static NumericStatSheet BuildStatSheet(
        HeroConfig template,
        PlayerHero hero,
        IEnumerable<EquipmentInstance> equippedGear,
        IReadOnlyDictionary<string, ItemConfig>? itemConfigs = null)
    {
        var sheet = new NumericStatSheet(
            baseMaxHp: template.BaseHp,
            baseAtk: template.BaseAtk,
            baseDef: template.BaseDef,
            baseSpeed: template.BaseSpeed);

        var extraLevels = Math.Max(0, hero.Level - 1);
        if (extraLevels > 0)
        {
            sheet.AddModifier(LevelScalingSource, StatType.MaxHp, StatLayer.Pct, extraLevels * 1_000); // +10% / cấp
            sheet.AddModifier(LevelScalingSource, StatType.Atk, StatLayer.Pct, extraLevels * 1_000);   // +10% / cấp
            sheet.AddModifier(LevelScalingSource, StatType.Def, StatLayer.Pct, extraLevels * 800);     // +8% / cấp
            sheet.AddModifier(LevelScalingSource, StatType.Speed, StatLayer.FinalAdd, extraLevels);    // +1 SPD / cấp
        }

        var gearIndex = 0;
        foreach (var gear in equippedGear)
        {
            var sourceKey = gear.Id != Guid.Empty ? $"gear:{gear.Id}" : $"gear_slot:{gearIndex++}";

            if (gear.BonusHp != 0)
                sheet.AddModifier(sourceKey, StatType.MaxHp, StatLayer.FinalAdd, gear.BonusHp);
            if (gear.BonusAtk != 0)
                sheet.AddModifier(sourceKey, StatType.Atk, StatLayer.FinalAdd, gear.BonusAtk);
            if (gear.BonusDef != 0)
                sheet.AddModifier(sourceKey, StatType.Def, StatLayer.FinalAdd, gear.BonusDef);

            if (itemConfigs is not null &&
                !string.IsNullOrEmpty(gear.TemplateId) &&
                itemConfigs.TryGetValue(gear.TemplateId, out var itemCfg))
            {
                if (itemCfg.HpPctBp != 0)
                    sheet.AddModifier(sourceKey, StatType.MaxHp, StatLayer.FinalPct, itemCfg.HpPctBp);
                if (itemCfg.AtkPctBp != 0)
                    sheet.AddModifier(sourceKey, StatType.Atk, StatLayer.FinalPct, itemCfg.AtkPctBp);
                if (itemCfg.DefPctBp != 0)
                    sheet.AddModifier(sourceKey, StatType.Def, StatLayer.FinalPct, itemCfg.DefPctBp);
            }
        }

        return sheet;
    }

    public static ComputedHeroStats Calculate(
        HeroConfig template,
        PlayerHero hero,
        IEnumerable<EquipmentInstance> equippedGear,
        IReadOnlyDictionary<string, ItemConfig>? itemConfigs = null)
    {
        var sheet = BuildStatSheet(template, hero, equippedGear, itemConfigs);
        return new ComputedHeroStats(sheet.MaxHp, sheet.Atk, sheet.Def, sheet.Speed);
    }

    public static (int PotionCost, long GoldCost) GetLevelUpCost(int currentLevel)
    {
        var potionCost = Math.Max(1, currentLevel);
        var goldCost = currentLevel * 100L;
        return (potionCost, goldCost);
    }
}
