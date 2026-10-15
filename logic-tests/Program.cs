using choosing_glasses;

var assertions = 0;

void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }

    assertions++;
}

for (var seed = 0; seed < 10_000; seed++)
{
    var round = BoxRoundEngine.Create(new Random(seed));
    var positions = new[] { 0, 1, 2 };
    foreach (var swap in round.Swaps)
    {
        Assert(Math.Abs(swap.LeftPosition - swap.RightPosition) == 1, "Only adjacent boxes may swap.");
        Assert(swap.LeftPosition is >= 0 and < 3 && swap.RightPosition is >= 0 and < 3, "Swap position out of range.");
        (positions[swap.LeftPosition], positions[swap.RightPosition]) = (positions[swap.RightPosition], positions[swap.LeftPosition]);
    }

    Assert(Array.IndexOf(positions, round.WinningBoxId) == round.FinalWinningPosition, "Winning box was lost during swaps.");
}

foreach (var height in new[] { 0d, 80d, 160d, 260d })
{
    var arc = BoxMotionGeometry.RequiredArcHeight(height);
    Assert(arc * 2d > height, "Opposite swap paths must have enough vertical separation.");
}

for (var seed = 0; seed < 2_000; seed++)
{
    foreach (var pairCount in new[] { 3, 4 })
    {
        var deck = MemoryRoundEngine.Create(new Random(seed), pairCount);
        Assert(deck.Count == pairCount * 2, "Memory deck size mismatch.");
        Assert(deck.Select(card => card.CardId).Distinct().Count() == deck.Count, "Memory card ids must be unique.");
        Assert(deck.GroupBy(card => card.PairId).All(group => group.Count() == 2), "Every memory pair must occur exactly twice.");
    }
}

var turns = new MemoryTurnCoordinator();
var firstGeneration = turns.BeginNewRound();
Assert(turns.FinishPreview(firstGeneration), "Current preview must finish.");
Assert(turns.TryBeginTap(0, out var firstTicket), "First card should open.");
Assert(!turns.TryBeginTap(1, out _), "A rapid second tap must be rejected during reveal animation.");
Assert(turns.CompleteReveal(firstTicket), "First reveal should complete.");
Assert(turns.TryBeginTap(1, out var secondTicket), "Second card should open after the first animation.");
Assert(!turns.TryBeginTap(2, out _), "A rapid third tap must be rejected while pair is resolving.");
var nextGeneration = turns.BeginNewRound();
Assert(!turns.CompleteReveal(secondTicket), "A stale reveal must not mutate a new layout.");
Assert(turns.FinishPreview(nextGeneration), "New layout preview should finish.");

var currentRotation = 0d;
for (var seed = 0; seed < 10_000; seed++)
{
    var round = RouletteRoundEngine.Create(new Random(seed));
    var destination = RouletteRoundEngine.ComputeSpinDestination(currentRotation, round.TargetRotation);
    var sectorAngle = 360d / LeroCatalog.OfflineFrames.Count;
    var pointerAlignment = RouletteRoundEngine.Normalize(destination + round.SelectedIndex * sectorAngle + sectorAngle / 2d);
    Assert(round.SelectedIndex >= 0 && round.SelectedIndex < LeroCatalog.OfflineFrames.Count, "Roulette index out of range.");
    Assert(Math.Abs(pointerAlignment) < 0.0001 || Math.Abs(pointerAlignment - 360d) < 0.0001, "Sequential roulette spin misses its selected sector.");
    Assert(destination >= RouletteRoundEngine.Normalize(currentRotation) + 5 * 360d, "Each repeated spin must include the requested full turns.");
    Assert(round.Frame == LeroCatalog.OfflineFrames[round.SelectedIndex], "Roulette frame does not match selected sector.");
    currentRotation = RouletteRoundEngine.Normalize(destination);
}

var defaults = new Dictionary<string, string?>();
LeroAppSettings.Configure(name => defaults.GetValueOrDefault(name));
Assert(LeroAppSettings.EnabledGames.Count == 4, "Missing configuration must enable all games.");
Assert(LeroAppSettings.InactivityTimeout == TimeSpan.FromSeconds(60), "Default inactivity timeout mismatch.");
Assert(LeroAppSettings.GetSceneDuration(LeroGameKind.Guess) == TimeSpan.FromSeconds(12), "Guess scene minimum must be 12 seconds.");

var configured = new Dictionary<string, string?>
{
    ["LERO_ENABLED_GAMES"] = "Guess;Zodiac;unknown",
    ["LERO_INACTIVITY_SECONDS"] = "3",
    ["LERO_AUTO_SCENE_SECONDS"] = "99",
    ["LERO_AUTO_START"] = "yes"
};
LeroAppSettings.Configure(name => configured.GetValueOrDefault(name));
Assert(LeroAppSettings.EnabledGames.SequenceEqual([LeroGameKind.Guess, LeroGameKind.Zodiac]), "Enabled games were not parsed.");
Assert(LeroAppSettings.InactivityTimeout == TimeSpan.FromSeconds(15), "Inactivity timeout must be clamped.");
Assert(LeroAppSettings.AutoSceneDuration == TimeSpan.FromSeconds(30), "Scene duration must be clamped.");
Assert(LeroAppSettings.GetSceneDuration(LeroGameKind.Guess) == TimeSpan.FromSeconds(15), "Guess duration must stay within its scenario range.");
Assert(LeroAppSettings.AutoStart, "Auto-start flag was not parsed.");

var invalid = new Dictionary<string, string?> { ["LERO_ENABLED_GAMES"] = "nothing", ["LERO_AUTO_SCENE_SECONDS"] = "bad" };
LeroAppSettings.Configure(name => invalid.GetValueOrDefault(name));
Assert(LeroAppSettings.EnabledGames.Count == 4, "Invalid game list must fall back to all games.");
Assert(LeroAppSettings.AutoSceneDuration == TimeSpan.FromSeconds(12), "Invalid duration must use default.");

var completed = await TimedOperation.RunAsync(_ => Task.FromResult(Array.Empty<int>()), TimeSpan.FromSeconds(1));
Assert(completed.Status == TimedOperationStatus.Completed && completed.Value is { Length: 0 }, "Empty catalog result must complete without hanging.");
var timedOut = await TimedOperation.RunAsync(async token =>
{
    await Task.Delay(TimeSpan.FromSeconds(2), token);
    return 1;
}, TimeSpan.FromMilliseconds(20));
Assert(timedOut.Status == TimedOperationStatus.TimedOut, "Slow catalog operation must time out.");
using (var externalCts = new CancellationTokenSource(20))
{
    var externallyCancelled = false;
    try
    {
        await TimedOperation.RunAsync(async token =>
        {
            await Task.Delay(TimeSpan.FromSeconds(2), token);
            return 1;
        }, TimeSpan.FromSeconds(2), externalCts.Token);
    }
    catch (OperationCanceledException)
    {
        externallyCancelled = true;
    }

    Assert(externallyCancelled, "External navigation cancellation must propagate.");
}

LeroAppSettings.Configure(_ => null);
Console.WriteLine($"LERO logic checks passed: {assertions:N0} assertions.");
