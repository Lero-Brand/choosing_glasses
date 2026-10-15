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
    private static readonly LeroGameKind[] AllGames =
    [
        LeroGameKind.Guess,
        LeroGameKind.Memory,
        LeroGameKind.Roulette,
        LeroGameKind.Zodiac
    ];

    public static LeroDisplayMode DisplayMode { get; set; } = LeroDisplayMode.Touch;

    public static TimeSpan InactivityTimeout { get; private set; } = TimeSpan.FromSeconds(60);

    public static TimeSpan AutoSceneDuration { get; private set; } = TimeSpan.FromSeconds(12);

    public static bool AutoStart { get; private set; }

    public static IReadOnlyList<LeroGameKind> EnabledGames { get; private set; } = AllGames;

    public static void ReloadFromEnvironment() => Configure(name => Environment.GetEnvironmentVariable(name));

    public static void Configure(Func<string, string?> valueProvider)
    {
        InactivityTimeout = TimeSpan.FromSeconds(ParseInt(valueProvider("LERO_INACTIVITY_SECONDS"), 60, 15, 600));
        AutoSceneDuration = TimeSpan.FromSeconds(ParseInt(valueProvider("LERO_AUTO_SCENE_SECONDS"), 12, 10, 30));
        AutoStart = ParseBool(valueProvider("LERO_AUTO_START"));

        var enabledValue = valueProvider("LERO_ENABLED_GAMES");
        if (string.IsNullOrWhiteSpace(enabledValue))
        {
            EnabledGames = AllGames;
            return;
        }

        var parsed = enabledValue
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(value => Enum.TryParse<LeroGameKind>(value, true, out var game)
                && Enum.IsDefined(typeof(LeroGameKind), game)
                    ? game
                    : (LeroGameKind?)null)
            .Where(game => game.HasValue)
            .Select(game => game!.Value)
            .Distinct()
            .ToArray();
        EnabledGames = parsed.Length == 0 ? AllGames : parsed;
    }

    public static TimeSpan GetSceneDuration(LeroGameKind game) => game switch
    {
        LeroGameKind.Guess => TimeSpan.FromSeconds(Math.Clamp(AutoSceneDuration.TotalSeconds, 12, 15)),
        LeroGameKind.Memory => TimeSpan.FromSeconds(Math.Clamp(AutoSceneDuration.TotalSeconds, 10, 15)),
        _ => AutoSceneDuration
    };

    private static int ParseInt(string? value, int fallback, int minimum, int maximum) =>
        int.TryParse(value, out var parsed) ? Math.Clamp(parsed, minimum, maximum) : fallback;

    private static bool ParseBool(string? value) =>
        value is not null && (value.Equals("1", StringComparison.OrdinalIgnoreCase)
            || value.Equals("true", StringComparison.OrdinalIgnoreCase)
            || value.Equals("yes", StringComparison.OrdinalIgnoreCase));
}
