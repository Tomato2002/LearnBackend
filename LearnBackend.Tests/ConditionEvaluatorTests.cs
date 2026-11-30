using LearnBackend.Common.Conditions;
using LearnBackend.Modules.MasterData;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace LearnBackend.Tests;

public class ConditionEvaluatorTests
{
    [Fact]
    public void Evaluate_SupportsVariablesFunctionsBooleanLogicAndParentheses()
    {
        var ctx = new PlayerConditionContext
        {
            PlayerLevel = 3,
            Gold = 2500,
            Gems = 400,
            ArenaRating = 1080,
            GuildJoined = true,
            HeroCount = 4,
            MaxHeroLevel = 5,
            ClearedStageIds = new HashSet<string>(["stage_1_1", "stage_1_2"], StringComparer.OrdinalIgnoreCase),
            OwnedHeroTemplateIds = new HashSet<string>(["hero_arthur", "hero_ignis"], StringComparer.OrdinalIgnoreCase),
            ItemQuantities = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["stone_enhance"] = 7 }
        };

        Assert.True(ConditionEvaluator.Evaluate(null, ctx));
        Assert.True(ConditionEvaluator.Evaluate("player.level >= 2 && stage.cleared('stage_1_2')", ctx));
        Assert.False(ConditionEvaluator.Evaluate("stage.cleared('stage_1_boss')", ctx));
        Assert.True(ConditionEvaluator.Evaluate("guild.joined && (player.arenaRating >= 1100 || hero.has('hero_ignis'))", ctx));
        Assert.True(ConditionEvaluator.Evaluate("item.count('stone_enhance') >= 5 && !(player.level < 3)", ctx));
        Assert.False(ConditionEvaluator.Evaluate("!guild.joined", ctx));
    }

    [Fact]
    public void ValidateOrThrow_RejectsMalformedSyntaxAtStartup()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            ConditionEvaluator.ValidateOrThrow("player.level >= && guild.joined", "stages.json:bad_stage"));

        Assert.Contains("stages.json:bad_stage", ex.Message);
    }

    [Fact]
    public void MasterDataStore_LoadsAndValidatesAllJsonConditionExpressions()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var env = new StubEnv(repoRoot);

        var store = new MasterDataStore(env);

        Assert.NotEmpty(store.Stages);
        Assert.NotEmpty(store.ShopItems);
        Assert.Equal("stage.cleared('stage_1_1')", store.Stages["stage_1_2"].UnlockCondition);
        Assert.Equal("player.level >= 2 && guild.joined", store.ShopItems["shop_guild_ring_flame"].UnlockCondition);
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
