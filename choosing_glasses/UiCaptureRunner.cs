#if DEBUG
using Microsoft.Maui.Media;

namespace choosing_glasses;

internal static class UiCaptureRunner
{
    public static Page CreateScene(string scene)
    {
        LeroAppSettings.DisplayMode = scene.StartsWith("auto", StringComparison.OrdinalIgnoreCase)
            ? LeroDisplayMode.Automatic
            : LeroDisplayMode.Touch;
        return scene switch
        {
            "menu" or "menu-phone" => new MainPage(),
            "guess" or "guess-phone" or "guess-motion-phone" or "guess-motion-landscape" or "guess-motion-390" => CreateGuessRound(),
            "memory" or "memory-phone-landscape" => new MemoryGamePage(),
            "roulette" or "roulette-9x16" => CreateRouletteRound(false),
            "roulette-second-9x16" => CreateRouletteRound(true),
            "zodiac" or "zodiac-phone" => new ZodiacSelectionPage(),
            "zodiac-result-phone" => CreateZodiacResult(),
            "auto" or "auto-9x16" => new AutoShowPage(LeroGameKind.Roulette),
            "auto-guess-phone" => new AutoShowPage(LeroGameKind.Guess),
            _ => new MainPage()
        };
    }

    public static async Task RunSingleAsync(Window window, string outputDirectory, string scene)
    {
        try
        {
            Directory.CreateDirectory(outputDirectory);
            var (width, height, delay, fileName) = scene switch
            {
                "menu" => (768d, 1024d, 1200, "01-menu-portrait.png"),
                "menu-phone" => (390d, 844d, 1400, "07-menu-phone-390x844.png"),
                "guess" => (768d, 1024d, 8500, "02-guess-portrait.png"),
                "guess-phone" => (360d, 640d, 8500, "08-guess-phone-360x640.png"),
                "guess-motion-phone" => (360d, 640d, 1200, "15-guess-safe-swap-360x640.png"),
                "guess-motion-landscape" => (844d, 390d, 1200, "16-guess-safe-swap-landscape-844x390.png"),
                "guess-motion-390" => (390d, 844d, 1200, "17-guess-safe-swap-390x844.png"),
                "memory" => (1280d, 720d, 2200, "03-memory-landscape.png"),
                "memory-phone-landscape" => (844d, 390d, 2200, "09-memory-phone-landscape-844x390.png"),
                "roulette" => (1280d, 720d, 3900, "04-roulette-landscape.png"),
                "roulette-9x16" => (360d, 640d, 3900, "10-roulette-9x16-360x640.png"),
                "roulette-second-9x16" => (360d, 640d, 8200, "14-roulette-second-spin-9x16-360x640.png"),
                "zodiac" => (1024d, 768d, 1200, "05-zodiac-4x3.png"),
                "zodiac-phone" => (390d, 844d, 1400, "11-zodiac-phone-390x844.png"),
                "zodiac-result-phone" => (360d, 640d, 1700, "12-zodiac-result-phone-360x640.png"),
                "auto" => (1024d, 768d, 4000, "06-auto-roulette-4x3.png"),
                "auto-9x16" => (360d, 640d, 4000, "13-auto-9x16-360x640.png"),
                "auto-guess-phone" => (360d, 640d, 3300, "18-auto-guess-safe-swap-360x640.png"),
                _ => (768d, 1024d, 1200, "capture.png")
            };
            await ResizeAsync(window, width, height);
            StartInteractiveScene(window, scene);
            await Task.Delay(delay);
            await CaptureAsync(outputDirectory, fileName);
            File.WriteAllText(Path.Combine(outputDirectory, $"capture-{scene}-complete.txt"), DateTimeOffset.Now.ToString("O"));
        }
        catch (Exception exception)
        {
            File.WriteAllText(Path.Combine(outputDirectory, $"capture-{scene}-error.txt"), exception.ToString());
        }
    }

    public static async Task RunAsync(Window window, string outputDirectory)
    {
        try
        {
            Directory.CreateDirectory(outputDirectory);
            await Task.Delay(1500);

            await ResizeAsync(window, 768, 1024);
            await CaptureAsync(outputDirectory, "01-menu-portrait.png");

            await ShowAsync(window, new GuessGlassesPage());
            await CaptureAsync(outputDirectory, "02-guess-portrait.png");

            await ResizeAsync(window, 1280, 720);
            await ShowAsync(window, new MemoryGamePage());
            await Task.Delay(1900);
            await CaptureAsync(outputDirectory, "03-memory-landscape.png");

            await ShowAsync(window, new RoulettePage());
            await CaptureAsync(outputDirectory, "04-roulette-landscape.png");

            await ResizeAsync(window, 1024, 768);
            await ShowAsync(window, new ZodiacSelectionPage());
            await CaptureAsync(outputDirectory, "05-zodiac-4x3.png");

            LeroAppSettings.DisplayMode = LeroDisplayMode.Automatic;
            await ShowAsync(window, new AutoShowPage(LeroGameKind.Roulette));
            await Task.Delay(3600);
            await CaptureAsync(outputDirectory, "06-auto-roulette-4x3.png");

            await window.Page!.Navigation.PopToRootAsync(false);
            LeroAppSettings.DisplayMode = LeroDisplayMode.Touch;
            File.WriteAllText(
                Path.Combine(outputDirectory, "capture-complete.txt"),
                $"Captured {DateTimeOffset.Now:O}{Environment.NewLine}");
        }
        catch (Exception exception)
        {
            File.WriteAllText(
                Path.Combine(outputDirectory, "capture-error.txt"),
                exception.ToString());
        }
    }

    private static GuessGlassesPage CreateGuessRound()
    {
        return new GuessGlassesPage();
    }

    private static RoulettePage CreateRouletteRound(bool secondSpin)
    {
        return new RoulettePage();
    }

    private static void StartInteractiveScene(Window window, string scene)
    {
        var page = window.Page is NavigationPage navigationPage
            ? navigationPage.CurrentPage
            : window.Page;
        if (page is GuessGlassesPage guessPage
            && scene is "guess" or "guess-phone" or "guess-motion-phone" or "guess-motion-landscape" or "guess-motion-390")
        {
            if (scene.StartsWith("guess-motion", StringComparison.OrdinalIgnoreCase)) guessPage.BeginCaptureExtreme();
            else guessPage.BeginCaptureRound();
        }
        else if (page is RoulettePage roulettePage)
        {
            if (scene == "roulette-second-9x16") roulettePage.BeginCaptureSecondSpin();
            else if (scene is "roulette" or "roulette-9x16") roulettePage.BeginCaptureSpin();
        }
    }

    private static ZodiacResultsPage CreateZodiacResult()
    {
        var profile = ZodiacProfiles.All[4];
        return new ZodiacResultsPage(ZodiacRecommendationService.CreateOfflineSession(
            profile,
            GlassesCategory.Sun,
            AudiencePreference.All));
    }

    private static async Task ShowAsync(Window window, Page page)
    {
        await window.Page!.Navigation.PopToRootAsync(false);
        await window.Page.Navigation.PushAsync(page, false);
        await Task.Delay(850);
    }

    private static async Task ResizeAsync(Window window, double width, double height)
    {
        window.Width = width;
        window.Height = height;
        window.X = 40;
        window.Y = 40;
        await Task.Delay(700);
    }

    private static async Task CaptureAsync(string outputDirectory, string fileName)
    {
        var screenshot = await Screenshot.Default.CaptureAsync();
        await using var input = await screenshot.OpenReadAsync();
        await using var output = File.Create(Path.Combine(outputDirectory, fileName));
        await input.CopyToAsync(output);
    }
}
#endif
