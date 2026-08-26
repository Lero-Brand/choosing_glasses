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
            var imageSource = ImageSource.FromStream(() => new MemoryStream(_photoBytes));

            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                var presentationStopwatch = System.Diagnostics.Stopwatch.StartNew();
                var resultsPage = new ResultsPage(session, imageSource);
                await Navigation.PushAsync(resultsPage);
                presentationStopwatch.Stop();
                resultsPage.SetPresentationDuration(presentationStopwatch.Elapsed);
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

