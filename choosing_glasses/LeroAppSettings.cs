namespace choosing_glasses;

public enum LeroDisplayMode
{
    Touch,
    Automatic
}

public enum LeroGameKind
{
    Guess,
    Memory,
    Roulette,
    Zodiac
}

public static class LeroAppSettings
{
    public static LeroDisplayMode DisplayMode { get; set; } = LeroDisplayMode.Touch;

    public static TimeSpan InactivityTimeout { get; set; } = TimeSpan.FromSeconds(60);

    public static TimeSpan AutoSceneDuration { get; set; } = TimeSpan.FromSeconds(8);

    public static IReadOnlyList<LeroGameKind> EnabledGames { get; } =
    [
        LeroGameKind.Guess,
        LeroGameKind.Memory,
        LeroGameKind.Roulette,
        LeroGameKind.Zodiac
    ];
}
