namespace choosing_glasses;

public partial class LoadingPage : ContentPage
{
    private readonly byte[] _photoBytes;
    private readonly GlassesCategory _category;
    private readonly AudiencePreference _audience;
    private readonly GlassesRecommendationService _recommendationService = new();
    private bool _started;
    private double _lastLayoutWidth;
    private double _lastLayoutHeight;

    public LoadingPage(byte[] photoBytes, GlassesCategory category, AudiencePreference audience)
    {
        InitializeComponent();
        _photoBytes = photoBytes;
        _category = category;
        _audience = audience;
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        if (width <= 0 || height <= 0)
        {
            return;
        }

        if (Math.Abs(width - _lastLayoutWidth) < 1d && Math.Abs(height - _lastLayoutHeight) < 1d)
        {
            return;
        }

        _lastLayoutWidth = width;
        _lastLayoutHeight = height;

        var isTabletPortrait = height > width && width >= 700;
        var scale = isTabletPortrait
            ? Math.Clamp(width / 780d, 1d, 1.35d)
            : Math.Clamp(Math.Min(width / 390d, height / 844d), 1d, 1.8d);

        RootGrid.Padding = new Thickness((isTabletPortrait ? 48d : 24d) * scale);
        LoadingStack.Spacing = (isTabletPortrait ? 28d : 20d) * scale;
        LoadingIndicator.WidthRequest = (isTabletPortrait ? 78d : 56d) * scale;
        LoadingIndicator.HeightRequest = (isTabletPortrait ? 78d : 56d) * scale;
        LoadingLabel.FontSize = (isTabletPortrait ? 36d : 28d) * scale;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        if (_started)
        {
            return;
        }

        _started = true;
        _ = RunAnalysisAsync();
    }

    private async Task RunAnalysisAsync()
    {
        try
        {
            var session = await _recommendationService.AnalyzeAsync(_photoBytes, _category, _audience);

            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                var resultsPage = new ResultsPage(session);
                await Navigation.PushAsync(resultsPage);
                Navigation.RemovePage(this);
            });
        }
        catch (Exception ex)
        {
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
                await Navigation.PopAsync();
            });
        }
    }
}

