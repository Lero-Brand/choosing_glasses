using Microsoft.Maui.Graphics;

namespace choosing_glasses;

public partial class ZodiacLoadingPage : LeroPage
{
    private readonly ZodiacProfile _profile;
    private readonly GlassesCategory _category;
    private readonly AudiencePreference _audience;
    private readonly ZodiacRecommendationService _recommendationService = new();
    private bool _started;
    private CancellationTokenSource? _motionCts;
    private CancellationTokenSource? _loadCts;

    public ZodiacLoadingPage(
        ZodiacProfile profile,
        GlassesCategory category,
        AudiencePreference audience)
    {
        InitializeComponent();
        _profile = profile;
        _category = category;
        _audience = audience;

        SignGlyphLabel.Text = profile.Symbol;
        SignGlyphLabel.TextColor = Color.FromArgb(profile.AccentColor);
        LoadingRing.Stroke = Color.FromArgb(profile.AccentColor);
        LoadingAura.BackgroundColor = Color.FromArgb(profile.DeepColor);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        RegisterInteraction();
        StartMotion();

        if (_started)
        {
            return;
        }

        _started = true;
        _loadCts = new CancellationTokenSource();
        _ = LoadRecommendationsAsync(_loadCts.Token);
    }

    protected override void OnDisappearing()
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
        _motionCts?.Cancel();
        _motionCts?.Dispose();
        _motionCts = null;
        base.OnDisappearing();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        if (width <= 0 || height <= 0)
        {
            return;
        }

        var isTabletPortrait = height > width && width >= 600;
        var horizontalPadding = isTabletPortrait ? Math.Clamp(width * 0.1d, 54d, 110d) : 24d;
        RootGrid.Padding = new Thickness(horizontalPadding, 28d, horizontalPadding, 28d);
        LoadingCard.WidthRequest = Math.Min(width - horizontalPadding * 2d, isTabletPortrait ? 530d : 440d);
        LoadingCard.Padding = new Thickness(isTabletPortrait ? 38d : 28d, isTabletPortrait ? 42d : 32d);
        LoadingTitleLabel.FontSize = isTabletPortrait ? 30d : 25d;
    }

    private async Task LoadRecommendationsAsync(CancellationToken cancellationToken)
    {
        var recommendationsTask = _recommendationService.GetRecommendationsAsync(
            _profile,
            _category,
            _audience,
            cancellationToken);

        try
        {
            await PlayForecastAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        if (!recommendationsTask.IsCompleted)
        {
            LoadingTitleLabel.Text = "Подбираем варианты…";
        }

        ZodiacRecommendationSession session;
        try
        {
            session = await recommendationsTask;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }
        catch
        {
            session = new ZodiacRecommendationSession(
                _profile,
                _category,
                _audience,
                [],
                "Позиции пока недоступны. Попробуйте ещё раз.");
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        await Navigation.PushAsync(new ZodiacResultsPage(session));
        Navigation.RemovePage(this);
    }

    private async Task PlayForecastAsync(CancellationToken cancellationToken)
    {
        var stages = new[]
        {
            "Смотрим прогноз…",
            "Сверяем характер знака…",
            "Подбираем оправы…",
            "Готовим подборку…"
        };

        for (var index = 0; index < stages.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LoadingTitleLabel.Text = stages[index];
            await LoadingProgress.ProgressTo((index + 1d) / stages.Length, 1250u, Easing.Linear);
        }
    }

    private void StartMotion()
    {
        _motionCts?.Cancel();
        _motionCts?.Dispose();
        _motionCts = new CancellationTokenSource();
        _ = AnimateAsync(_motionCts.Token);
    }

    private async Task AnimateAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.WhenAll(
                    LoadingRing.RotateTo(360, 5000, Easing.Linear),
                    LoadingAura.ScaleTo(1.08, 1400, Easing.SinInOut));
                LoadingRing.Rotation = 0;
                await LoadingAura.ScaleTo(1, 1400, Easing.SinInOut);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

}
