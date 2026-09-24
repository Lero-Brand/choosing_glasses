using Microsoft.Maui.Graphics;

namespace choosing_glasses;

public partial class ZodiacLoadingPage : ContentPage
{
    private readonly ZodiacProfile _profile;
    private readonly GlassesCategory _category;
    private readonly AudiencePreference _audience;
    private readonly ZodiacRecommendationService _recommendationService = new();
    private bool _started;
    private CancellationTokenSource? _motionCts;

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
        LoadingTitleLabel.Text = $"{profile.Name}: астрокод найден";
        LoadingSubtitleLabel.Text = $"Собираем {category switch { GlassesCategory.Sun => "солнцезащитные очки", _ => "оправы для зрения" }}";
        LoadingStatusLabel.Text = $"{AudienceText(audience)} позиции из каталога в наличии";
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        StartMotion();

        if (_started)
        {
            return;
        }

        _started = true;
        _ = LoadRecommendationsAsync();
    }

    protected override void OnDisappearing()
    {
        _motionCts?.Cancel();
        _motionCts?.Dispose();
        _motionCts = null;
        base.OnDisappearing();
    }

    private async Task LoadRecommendationsAsync()
    {
        try
        {
            var session = await _recommendationService.GetRecommendationsAsync(_profile, _category, _audience);
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                await Navigation.PushAsync(new ZodiacResultsPage(session));
                Navigation.RemovePage(this);
            });
        }
        catch
        {
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                await DisplayAlert(
                    "Подборка пока недоступна",
                    "Не удалось получить позиции из каталога. Проверьте подключение и попробуйте ещё раз.",
                    "Вернуться");
                await Navigation.PopAsync();
            });
        }
    }

    private void StartMotion()
    {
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

    private static string AudienceText(AudiencePreference audience) => audience == AudiencePreference.Women
        ? "Женские"
        : "Мужские";
}
