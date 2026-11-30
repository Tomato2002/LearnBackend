namespace LearnBackend.Common.Pipelines;

public static class PipelinePriority
{
    public const int Highest = 100;
    public const int High = 300;
    public const int Normal = 500;
    public const int Low = 700;
    public const int Lowest = 900;
    public const int DefaultAction = 1_000;
    public const int PostProcess = 1_200;
}

public interface IPipelineContext
{
    bool IsCancelled { get; }
    string? CancellationReason { get; }
    bool IsDefaultActionRequested { get; }

    void Cancel(string? reason = null);
    void RequestDefaultAction();
}

public sealed class PipelineContext : IPipelineContext
{
    public bool IsCancelled { get; private set; }
    public string? CancellationReason { get; private set; }
    public bool IsDefaultActionRequested { get; private set; }

    public void Cancel(string? reason = null)
    {
        IsCancelled = true;
        CancellationReason = reason;
    }

    public void RequestDefaultAction()
    {
        IsDefaultActionRequested = true;
    }
}

public interface IPipelinePlug<in TMessage>
{
    void Handle(IPipelineContext ctx, TMessage message);
}

public interface IAsyncPipelinePlug<in TMessage>
{
    ValueTask HandleAsync(IPipelineContext ctx, TMessage message, CancellationToken ct = default);
}

/// <summary>
/// Hookable Event/Action Pipeline lấy cảm hứng từ Kaioru/Edelstein:
/// - Sắp xếp các Plug theo Priority tăng dần (kèm Sequence tăng dần để giữ thứ tự FIFO tất định 100% khi trùng Priority).
/// - Cho phép Plug ưu tiên cao chặn luồng (Cancel) hoặc nhảy thẳng tới hành động mặc định (RequestDefaultAction).
/// - Phiên bản đồng bộ zero-Task-allocation tối ưu cho Deterministic Combat Engine.
/// </summary>
public sealed class Pipeline<TMessage>
{
    private sealed record Part(int Priority, long Sequence, bool IsDefaultAction, IPipelinePlug<TMessage> Plug);

    private static readonly IComparer<Part> PartComparer = Comparer<Part>.Create(static (a, b) =>
    {
        var cmp = a.Priority.CompareTo(b.Priority);
        return cmp != 0 ? cmp : a.Sequence.CompareTo(b.Sequence);
    });

    private readonly SortedSet<Part> _parts = new(PartComparer);
    private long _nextSequence;

    public void Add(int priority, IPipelinePlug<TMessage> plug, bool isDefaultAction = false)
    {
        ArgumentNullException.ThrowIfNull(plug);
        var seq = Interlocked.Increment(ref _nextSequence);
        _parts.Add(new Part(priority, seq, isDefaultAction, plug));
    }

    public void Add(IPipelinePlug<TMessage> plug)
        => Add(PipelinePriority.Normal, plug, isDefaultAction: false);

    public void AddDefault(IPipelinePlug<TMessage> plug)
        => Add(PipelinePriority.DefaultAction, plug, isDefaultAction: true);

    public IPipelineContext Process(TMessage message)
    {
        var ctx = new PipelineContext();

        foreach (var part in _parts)
        {
            if (ctx.IsDefaultActionRequested && !part.IsDefaultAction)
                continue;

            part.Plug.Handle(ctx, message);

            if (ctx.IsCancelled)
                break;

            if (ctx.IsDefaultActionRequested && part.IsDefaultAction)
                break;
        }

        return ctx;
    }
}

/// <summary>
/// Phiên bản bất đồng bộ của Hookable Pipeline dành cho các luồng nghiệp vụ có I/O (DB/Redis/Network).
/// </summary>
public sealed class AsyncPipeline<TMessage>
{
    private sealed record Part(int Priority, long Sequence, bool IsDefaultAction, IAsyncPipelinePlug<TMessage> Plug);

    private static readonly IComparer<Part> PartComparer = Comparer<Part>.Create(static (a, b) =>
    {
        var cmp = a.Priority.CompareTo(b.Priority);
        return cmp != 0 ? cmp : a.Sequence.CompareTo(b.Sequence);
    });

    private readonly SortedSet<Part> _parts = new(PartComparer);
    private long _nextSequence;

    public void Add(int priority, IAsyncPipelinePlug<TMessage> plug, bool isDefaultAction = false)
    {
        ArgumentNullException.ThrowIfNull(plug);
        var seq = Interlocked.Increment(ref _nextSequence);
        _parts.Add(new Part(priority, seq, isDefaultAction, plug));
    }

    public void Add(IAsyncPipelinePlug<TMessage> plug)
        => Add(PipelinePriority.Normal, plug, isDefaultAction: false);

    public void AddDefault(IAsyncPipelinePlug<TMessage> plug)
        => Add(PipelinePriority.DefaultAction, plug, isDefaultAction: true);

    public async ValueTask<IPipelineContext> ProcessAsync(TMessage message, CancellationToken ct = default)
    {
        var ctx = new PipelineContext();

        foreach (var part in _parts)
        {
            if (ctx.IsDefaultActionRequested && !part.IsDefaultAction)
                continue;

            await part.Plug.HandleAsync(ctx, message, ct);

            if (ctx.IsCancelled)
                break;

            if (ctx.IsDefaultActionRequested && part.IsDefaultAction)
                break;
        }

        return ctx;
    }
}
