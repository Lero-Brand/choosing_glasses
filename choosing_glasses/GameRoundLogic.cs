namespace choosing_glasses;

public sealed record BoxSwap(int LeftPosition, int RightPosition);

public sealed record BoxRound(
    int WinningBoxId,
    IReadOnlyList<BoxSwap> Swaps,
    int FinalWinningPosition);

public static class BoxRoundEngine
{
    private static readonly BoxSwap[][] Patterns =
    [
        [new(0, 1), new(1, 2), new(0, 1), new(1, 2)],
        [new(1, 2), new(0, 1), new(1, 2), new(0, 1), new(1, 2)],
        [new(0, 1), new(1, 2), new(1, 2), new(0, 1), new(1, 2), new(0, 1)]
    ];

    public static BoxRound Create(Random random)
    {
        var winningBoxId = random.Next(0, 3);
        var swaps = Patterns[random.Next(Patterns.Length)];
        var positions = new[] { 0, 1, 2 };
        foreach (var swap in swaps)
        {
            (positions[swap.LeftPosition], positions[swap.RightPosition]) =
                (positions[swap.RightPosition], positions[swap.LeftPosition]);
        }

        return new BoxRound(winningBoxId, swaps, Array.IndexOf(positions, winningBoxId));
    }
}

public static class BoxMotionGeometry
{
    public static double RequiredArcHeight(double boxHeight, double margin = 14d) =>
        Math.Max(70d, Math.Max(0d, boxHeight) / 2d + Math.Max(0d, margin));
}

public sealed record MemoryCardState(int CardId, string PairId, LeroFrame Frame);

public static class MemoryRoundEngine
{
    public static IReadOnlyList<MemoryCardState> Create(Random random, int pairCount = 4)
    {
        if (pairCount is < 3 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(pairCount));
        }

        var frames = LeroCatalog.OfflineFrames
            .OrderBy(_ => random.Next())
            .Take(pairCount)
            .ToArray();
        return frames
            .SelectMany(frame => new[] { frame, frame })
            .OrderBy(_ => random.Next())
            .Select((frame, index) => new MemoryCardState(index, frame.Id, frame))
            .ToArray();
    }
}

public readonly record struct MemoryTurnTicket(int Generation, int CardId, int? FirstOpenCardId);

public sealed class MemoryTurnCoordinator
{
    private readonly HashSet<int> _matched = [];

    public int Generation { get; private set; }
    public bool Busy { get; private set; }
    public int? FirstOpenCardId { get; private set; }
    public IReadOnlySet<int> Matched => _matched;

    public int BeginNewRound()
    {
        Generation++;
        Busy = true;
        FirstOpenCardId = null;
        _matched.Clear();
        return Generation;
    }

    public bool FinishPreview(int generation)
    {
        if (generation != Generation)
        {
            return false;
        }

        Busy = false;
        return true;
    }

    public bool TryBeginTap(int cardId, out MemoryTurnTicket ticket)
    {
        ticket = new MemoryTurnTicket(Generation, cardId, FirstOpenCardId);
        if (Busy || _matched.Contains(cardId) || FirstOpenCardId == cardId)
        {
            return false;
        }

        Busy = true;
        return true;
    }

    public bool CompleteReveal(MemoryTurnTicket ticket)
    {
        if (!IsCurrent(ticket))
        {
            return false;
        }

        if (ticket.FirstOpenCardId is null)
        {
            FirstOpenCardId = ticket.CardId;
            Busy = false;
        }

        return true;
    }

    public bool CompletePair(MemoryTurnTicket ticket, bool matched)
    {
        if (!IsCurrent(ticket) || ticket.FirstOpenCardId is null)
        {
            return false;
        }

        if (matched)
        {
            _matched.Add(ticket.FirstOpenCardId.Value);
            _matched.Add(ticket.CardId);
        }

        FirstOpenCardId = null;
        Busy = false;
        return true;
    }

    public void CancelRound()
    {
        Generation++;
        Busy = false;
        FirstOpenCardId = null;
        _matched.Clear();
    }

    public bool IsCurrent(MemoryTurnTicket ticket) => ticket.Generation == Generation;
}

public sealed record RouletteRound(int SelectedIndex, double TargetRotation, LeroFrame Frame);

public static class RouletteRoundEngine
{
    public static RouletteRound Create(Random random, int completedTurns = 5)
    {
        var index = random.Next(LeroCatalog.OfflineFrames.Count);
        var sectorAngle = 360d / LeroCatalog.OfflineFrames.Count;
        var target = completedTurns * 360d + (360d - (index * sectorAngle + sectorAngle / 2d));
        return new RouletteRound(index, target, LeroCatalog.OfflineFrames[index]);
    }

    public static double Normalize(double rotation)
    {
        var normalized = rotation % 360d;
        return normalized < 0 ? normalized + 360d : normalized;
    }

    public static double ComputeSpinDestination(double currentRotation, double targetRotation, int completedTurns = 5)
    {
        if (completedTurns < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(completedTurns));
        }

        var current = Normalize(currentRotation);
        var target = Normalize(targetRotation);
        var finalDelta = Normalize(target - current);
        return current + completedTurns * 360d + finalDelta;
    }
}

public enum TimedOperationStatus
{
    Completed,
    TimedOut
}

public sealed record TimedOperationResult<T>(TimedOperationStatus Status, T? Value);

public static class TimedOperation
{
    public static async Task<TimedOperationResult<T>> RunAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);
        try
        {
            return new TimedOperationResult<T>(TimedOperationStatus.Completed, await operation(timeoutCts.Token));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new TimedOperationResult<T>(TimedOperationStatus.TimedOut, default);
        }
    }
}
