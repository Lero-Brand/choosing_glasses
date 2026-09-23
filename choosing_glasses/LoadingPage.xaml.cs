namespace choosing_glasses;

public partial class LoadingPage : ContentPage
{
    private readonly byte[] _photoBytes;
    private readonly GlassesCategory _category;
    private readonly AudiencePreference _audience;
    private readonly GlassesRecommendationService _recommendationService = new();
    private bool _started;

    public LoadingPage(byte[] photoBytes, GlassesCategory category, AudiencePreference audience)
    {
        InitializeComponent();
        _photoBytes = photoBytes;
        _category = category;
        _audience = audience;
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

