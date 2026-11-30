using LearnBackend.Common.Pipelines;

namespace LearnBackend.Tests;

public class PipelineTests
{
    private sealed class TracePlug(string tag, List<string> log, bool cancel = false, bool requestDefault = false)
        : IPipelinePlug<List<string>>, IAsyncPipelinePlug<List<string>>
    {
        public void Handle(IPipelineContext ctx, List<string> message)
        {
            log.Add(tag);
            if (cancel) ctx.Cancel(tag);
            if (requestDefault) ctx.RequestDefaultAction();
        }

        public ValueTask HandleAsync(IPipelineContext ctx, List<string> message, CancellationToken ct = default)
        {
            Handle(ctx, message);
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public void Pipeline_ExecutesInPriorityOrderAndPreservesFifoWithinSamePriority()
    {
        var trace = new List<string>();
        var pipeline = new Pipeline<List<string>>();

        pipeline.Add(PipelinePriority.PostProcess, new TracePlug("post", trace));
        pipeline.Add(PipelinePriority.Normal, new TracePlug("normal_1", trace));
        pipeline.Add(PipelinePriority.Normal, new TracePlug("normal_2", trace));
        pipeline.AddDefault(new TracePlug("default", trace));
        pipeline.Add(PipelinePriority.Highest, new TracePlug("highest", trace));

        var ctx = pipeline.Process(trace);

        Assert.False(ctx.IsCancelled);
        Assert.Equal(["highest", "normal_1", "normal_2", "default", "post"], trace);
    }

    [Fact]
    public void Pipeline_CancelStopsDownstreamPlugsImmediately()
    {
        var trace = new List<string>();
        var pipeline = new Pipeline<List<string>>();

        pipeline.Add(PipelinePriority.High, new TracePlug("stun_cancel", trace, cancel: true));
        pipeline.AddDefault(new TracePlug("cast_skill", trace));

        var ctx = pipeline.Process(trace);

        Assert.True(ctx.IsCancelled);
        Assert.Equal("stun_cancel", ctx.CancellationReason);
        Assert.Equal(["stun_cancel"], trace);
    }

    [Fact]
    public async Task AsyncPipeline_RequestDefaultActionSkipsIntermediatePlugs()
    {
        var trace = new List<string>();
        var pipeline = new AsyncPipeline<List<string>>();

        pipeline.Add(PipelinePriority.Highest, new TracePlug("jump_to_default", trace, requestDefault: true));
        pipeline.Add(PipelinePriority.Normal, new TracePlug("skipped_shield", trace));
        pipeline.AddDefault(new TracePlug("default_damage", trace));
        pipeline.Add(PipelinePriority.PostProcess, new TracePlug("skipped_post", trace));

        var ctx = await pipeline.ProcessAsync(trace);

        Assert.True(ctx.IsDefaultActionRequested);
        Assert.Equal(["jump_to_default", "default_damage"], trace);
    }
}
