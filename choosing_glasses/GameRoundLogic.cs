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
        var swaps = Patterns[random.Next(Patterns.Length)].ToArray();
        var positions = new[] { 0, 1, 2 };
        foreach (var swap in swaps)
        {
            (positions[swap.LeftPosition], positions[swap.RightPosition]) =
                (positions[swap.RightPosition], positions[swap.LeftPosition]);
        }

        return new BoxRound(winningBoxId, swaps, Array.IndexOf(positions, winningBoxId));
    }

    public static int[] ApplyRemainingSwaps(
        IReadOnlyList<int> currentPositions,
        IReadOnlyList<BoxSwap> swaps,
        int startIndex)
    {
        if (currentPositions.Count != 3)
        {
            throw new ArgumentException("Exactly three logical boxes are required.", nameof(currentPositions));
        }

        if (startIndex < 0 || startIndex > swaps.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(startIndex));
        }

        var result = currentPositions.ToArray();
        for (var index = startIndex; index < swaps.Count; index++)
        {
            var swap = swaps[index];
            (result[swap.LeftPosition], result[swap.RightPosition]) =
                (result[swap.RightPosition], result[swap.LeftPosition]);
        }

        return result;
    }
}

public readonly record struct BoxMotionOffset(
    double FirstX,
    double FirstY,
    double SecondX,
    double SecondY);

public sealed record BoxSwapMotionPlan(
    double Distance,
    double VerticalOffset,
    double RequiredStageHeight)
{
    public BoxMotionOffset Sample(int phase, double progress)
    {
        var value = Math.Clamp(progress, 0d, 1d);
        return phase switch
        {
            0 => new BoxMotionOffset(0d, -VerticalOffset * value, 0d, VerticalOffset * value),
            1 => new BoxMotionOffset(Distance * value, -VerticalOffset, -Distance * value, VerticalOffset),
            2 => new BoxMotionOffset(Distance, -VerticalOffset * (1d - value), -Distance, VerticalOffset * (1d - value)),
            _ => throw new ArgumentOutOfRangeException(nameof(phase))
        };
    }
}

public static class BoxMotionGeometry
{
    public static BoxSwapMotionPlan CreateSafePlan(
        double distance,
        double firstWidth,
        double firstHeight,
        double secondWidth,
        double secondHeight,
        double thirdHeight,
        double clearance = 8d,
        double lidOverhang = 10d,
        double availableStageHeight = double.PositiveInfinity)
    {
        var absoluteDistance = Math.Abs(distance);
        var horizontalExtent = Math.Max(0d, firstWidth) / 2d + Math.Max(0d, secondWidth) / 2d;
        if (absoluteDistance + 0.001d < horizontalExtent)
        {
            throw new ArgumentException("Adjacent boxes already overlap before the swap.", nameof(distance));
        }

        var safeClearance = Math.Max(0d, clearance);
        var safeLidOverhang = Math.Max(0d, lidOverhang);
        var maxHeight = Math.Max(Math.Max(0d, firstHeight), Math.Max(Math.Max(0d, secondHeight), Math.Max(0d, thirdHeight)));
        var verticalOffset = Math.Max(12d, (Math.Max(0d, firstHeight) + Math.Max(0d, secondHeight)) / 4d + safeClearance);
        var requiredStageHeight = 2d * (verticalOffset + maxHeight / 2d + safeLidOverhang);
        if (requiredStageHeight > availableStageHeight + 0.001d)
        {
            throw new ArgumentException("The safe swap does not fit inside the visible stage.", nameof(availableStageHeight));
        }

        return new BoxSwapMotionPlan(distance, verticalOffset, requiredStageHeight);
    }

    public static double FitBoxHeight(double availableStageHeight, double preferredHeight, double clearance = 8d, double lidOverhang = 10d)
    {
        var maximum = Math.Floor(
            (Math.Max(0d, availableStageHeight) - 2d * (Math.Max(0d, clearance) + Math.Max(0d, lidOverhang))) / 2d - 2d);
        return Math.Max(1d, Math.Min(Math.Max(1d, preferredHeight), maximum));
    }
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

        var frames = LeroCatalog.OfflineFrames.ToArray();
        Shuffle(frames, random);

        var deck = new LeroFrame[pairCount * 2];
        for (var index = 0; index < pairCount; index++)
        {
            deck[index * 2] = frames[index];
            deck[index * 2 + 1] = frames[index];
        }

        Shuffle(deck, random);
        return deck.Select((frame, index) => new MemoryCardState(index, frame.Id, frame)).ToArray();
    }

    private static void Shuffle<T>(T[] items, Random random)
    {
        for (var index = items.Length - 1; index > 0; index--)
        {
            var other = random.Next(index + 1);
            (items[index], items[other]) = (items[other], items[index]);
        }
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
