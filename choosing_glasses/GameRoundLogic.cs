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
        [new(0, 2), new(0, 1), new(1, 2), new(0, 2)]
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
}
