using choosing_glasses;

var assertions = 0;

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

for (var seed = 0; seed < 10_000; seed++)
{
    var round = BoxRoundEngine.Create(new Random(seed));
    var positions = new[] { 0, 1, 2 };
    foreach (var swap in round.Swaps)
    {
        Assert(swap.LeftPosition != swap.RightPosition, "A box cannot swap with itself.");
        Assert(swap.LeftPosition is >= 0 and < 3 && swap.RightPosition is >= 0 and < 3, "Swap position out of range.");
        (positions[swap.LeftPosition], positions[swap.RightPosition]) = (positions[swap.RightPosition], positions[swap.LeftPosition]);
    }
    Assert(Array.IndexOf(positions, round.WinningBoxId) == round.FinalWinningPosition, "Winning box was lost during swaps.");
    assertions += round.Swaps.Count + 2;
}

for (var seed = 0; seed < 2_000; seed++)
{
    foreach (var pairCount in new[] { 3, 4 })
    {
        var deck = MemoryRoundEngine.Create(new Random(seed), pairCount);
        Assert(deck.Count == pairCount * 2, "Memory deck size mismatch.");
        Assert(deck.Select(card => card.CardId).Distinct().Count() == deck.Count, "Memory card ids must be unique.");
        Assert(deck.GroupBy(card => card.PairId).All(group => group.Count() == 2), "Every memory pair must occur exactly twice.");
        assertions += 3;
    }
}

for (var seed = 0; seed < 10_000; seed++)
{
    var round = RouletteRoundEngine.Create(new Random(seed));
    var sectorAngle = 360d / LeroCatalog.OfflineFrames.Count;
    var pointerAlignment = (round.TargetRotation + round.SelectedIndex * sectorAngle + sectorAngle / 2d) % 360d;
    Assert(round.SelectedIndex is >= 0 and < 8, "Roulette index out of range.");
    Assert(Math.Abs(pointerAlignment) < 0.0001 || Math.Abs(pointerAlignment - 360d) < 0.0001, "Roulette rotation does not match selected sector.");
    Assert(round.Frame == LeroCatalog.OfflineFrames[round.SelectedIndex], "Roulette frame does not match selected sector.");
    assertions += 3;
}

Console.WriteLine($"LERO logic checks passed: {assertions:N0} assertions.");
