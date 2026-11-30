using LearnBackend.Common.Conditions;
using LearnBackend.Infrastructure.Persistence;
using LearnBackend.Modules.Player.Entities;
using Microsoft.EntityFrameworkCore;

namespace LearnBackend.Modules.Player;

/// <summary>
/// Tạo ngữ cảnh dữ liệu PlayerConditionContext từ GameDbContext để đánh giá biểu thức điều kiện
/// (Stage Unlock, Shop Unlock, Quest Condition...) một cách thống nhất trên toàn hệ thống.
/// </summary>
public static class PlayerConditionContextFactory
{
    public static async Task<PlayerConditionContext> BuildAsync(
        GameDbContext db,
        Guid playerId,
        PlayerProfile? loadedPlayer = null,
        IReadOnlyDictionary<string, ConditionValue>? extraVariables = null,
        CancellationToken ct = default)
    {
        var player = loadedPlayer ?? await db.Players
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == playerId, ct);

        if (player is null)
        {
            return new PlayerConditionContext
            {
                ExtraVariables = extraVariables ?? new Dictionary<string, ConditionValue>(StringComparer.OrdinalIgnoreCase)
            };
        }

        var heroes = await db.PlayerHeroes
            .AsNoTracking()
            .Where(h => h.PlayerId == playerId)
            .Select(h => new { h.HeroTemplateId, h.Level })
            .ToListAsync(ct);

        var clearedStages = await db.CurrencyLedgers
            .AsNoTracking()
            .Where(l => l.PlayerId == playerId && l.Reason == "StageClear" && l.ReferenceId != null)
            .Select(l => l.ReferenceId!)
            .Distinct()
            .ToListAsync(ct);

        var items = await db.InventoryItems
            .AsNoTracking()
            .Where(i => i.PlayerId == playerId)
            .Select(i => new { i.ItemId, i.Quantity })
            .ToListAsync(ct);

        var guildInfo = await (
            from m in db.GuildMembers.AsNoTracking()
            join g in db.Guilds.AsNoTracking() on m.GuildId equals g.Id
            where m.PlayerId == playerId
            select new { g.BossLevel }
        ).FirstOrDefaultAsync(ct);

        return new PlayerConditionContext
        {
            PlayerLevel = player.Level,
            Gold = player.Gold,
            Gems = player.Gems,
            ArenaRating = player.ArenaRating,
            ArenaWins = player.ArenaWins,
            GuildJoined = guildInfo is not null,
            GuildBossLevel = guildInfo?.BossLevel ?? 0,
            HeroCount = heroes.Count,
            MaxHeroLevel = heroes.Count > 0 ? heroes.Max(h => h.Level) : 1,
            ClearedStageIds = new HashSet<string>(clearedStages, StringComparer.OrdinalIgnoreCase),
            OwnedHeroTemplateIds = new HashSet<string>(heroes.Select(h => h.HeroTemplateId), StringComparer.OrdinalIgnoreCase),
            ItemQuantities = items.ToDictionary(i => i.ItemId, i => i.Quantity, StringComparer.OrdinalIgnoreCase),
            ExtraVariables = extraVariables ?? new Dictionary<string, ConditionValue>(StringComparer.OrdinalIgnoreCase)
        };
    }
}
