using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace choosing_glasses;

public partial class MainPage : ContentPage
{
    private readonly Dictionary<ZodiacSign, Border> _zodiacCards = new();
    private readonly Dictionary<ZodiacSign, Label> _zodiacGlyphs = new();
    private ZodiacProfile? _selectedProfile;
    private GlassesCategory _selectedCategory = GlassesCategory.Sun;
    private AudiencePreference _selectedAudience = AudiencePreference.Women;
    private bool _isNavigating;
    private int _lastColumnCount;
    private CancellationTokenSource? _motionCts;

    public MainPage()
    {
        InitializeComponent();
        BuildZodiacCards();
        UpdateSelectionState();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        StartCosmicMotion();
    }

    protected override void OnDisappearing()
    {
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

        var isTabletPortrait = height > width && width >= 700;
        var scale = isTabletPortrait
            ? Math.Clamp(width / 980d, 0.96d, 1.18d)
            : Math.Clamp(width / 390d, 0.9d, 1.05d);

        ContentGrid.Padding = new Thickness(
            isTabletPortrait ? Math.Clamp(width * 0.065d, 46d, 82d) : 20d,
            28d * scale,
            isTabletPortrait ? Math.Clamp(width * 0.065d, 46d, 82d) : 20d,
            30d * scale);
        ContentGrid.RowSpacing = (isTabletPortrait ? 22d : 17d) * scale;
        BrandLabel.FontSize = 12d * scale;
        BrandSubLabel.FontSize = 12d * scale;
        EyebrowLabel.FontSize = 11d * scale;
        HeadlineLabel.FontSize = (isTabletPortrait ? 36d : 30d) * scale;
        IntroLabel.FontSize = (isTabletPortrait ? 16d : 14d) * scale;
        ZodiacFocusCard.Padding = (isTabletPortrait ? 24d : 18d) * scale;
        SelectedNameLabel.FontSize = (isTabletPortrait ? 25d : 21d) * scale;
        SelectedStoryLabel.FontSize = (isTabletPortrait ? 14d : 13d) * scale;
        MatchButton.Padding = new Thickness((isTabletPortrait ? 24d : 18d) * scale, (isTabletPortrait ? 18d : 14d) * scale);
        MatchButtonTitle.FontSize = (isTabletPortrait ? 21d : 17d) * scale;
        MatchButtonSubTitle.FontSize = (isTabletPortrait ? 12d : 10d) * scale;

        ConfigureZodiacGrid(width, scale);
    }

    private void BuildZodiacCards()
    {
        foreach (var profile in ZodiacProfiles.All)
        {
            var glyph = new Label
            {
                Text = profile.Symbol,
                FontSize = 31,
                TextColor = Color.FromArgb("#D8E9FA"),
                HorizontalTextAlignment = TextAlignment.Center,
                HorizontalOptions = LayoutOptions.Center
            };

            var card = new Border
            {
                BackgroundColor = Color.FromArgb("#0C315E"),
                Stroke = Color.FromArgb("#315E90"),
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 18 },
                Padding = new Thickness(8, 9),
                Content = new VerticalStackLayout
                {
                    Spacing = 1,
                    HorizontalOptions = LayoutOptions.Fill,
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        glyph,
                        new Label
                        {
                            Text = profile.Name,
                            FontSize = 11,
                            FontAttributes = FontAttributes.Bold,
                            TextColor = Color.FromArgb("#F4F8FF"),
                            HorizontalTextAlignment = TextAlignment.Center,
                            LineBreakMode = LineBreakMode.TailTruncation
                        },
                        new Label
                        {
                            Text = profile.Element,
                            FontSize = 9,
                            TextColor = Color.FromArgb("#90B8DF"),
                            HorizontalTextAlignment = TextAlignment.Center
                        }
                    }
                }
            };

            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => SelectProfile(profile);
            card.GestureRecognizers.Add(tap);
            _zodiacCards.Add(profile.Sign, card);
            _zodiacGlyphs.Add(profile.Sign, glyph);
        }

        ConfigureZodiacGrid(Width > 0 ? Width : 390, 1d);
    }

    private void ConfigureZodiacGrid(double width, double scale)
    {
        var columns = width >= 700 ? 4 : 3;
        if (_lastColumnCount == columns && ZodiacGrid.Children.Count > 0)
        {
            return;
        }

        _lastColumnCount = columns;
        ZodiacGrid.Children.Clear();
        ZodiacGrid.ColumnDefinitions.Clear();
        ZodiacGrid.RowDefinitions.Clear();

        for (var column = 0; column < columns; column++)
        {
            ZodiacGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        var cardHeight = (width >= 700 ? 142d : 112d) * scale;
        var rowCount = (int)Math.Ceiling(ZodiacProfiles.All.Count / (double)columns);
        for (var row = 0; row < rowCount; row++)
        {
            ZodiacGrid.RowDefinitions.Add(new RowDefinition(cardHeight));
        }

        for (var index = 0; index < ZodiacProfiles.All.Count; index++)
        {
            var profile = ZodiacProfiles.All[index];
            ZodiacGrid.Add(_zodiacCards[profile.Sign], index % columns, index / columns);
        }
    }

    private void SelectProfile(ZodiacProfile profile)
    {
        _selectedProfile = profile;
        _ = AnimateCardSelectionAsync(_zodiacCards[profile.Sign]);
        UpdateSelectionState();
    }

    private static async Task AnimateCardSelectionAsync(Border card)
    {
        await card.ScaleTo(1.035, 110, Easing.CubicOut);
        await card.ScaleTo(1, 170, Easing.CubicIn);
    }

    private void OnSunCategoryTapped(object? sender, TappedEventArgs e)
    {
        _selectedCategory = GlassesCategory.Sun;
        UpdateSelectionState();
    }

    private void OnOpticalCategoryTapped(object? sender, TappedEventArgs e)
    {
        _selectedCategory = GlassesCategory.Optical;
        UpdateSelectionState();
    }

    private void OnWomenAudienceTapped(object? sender, TappedEventArgs e)
    {
        _selectedAudience = AudiencePreference.Women;
        UpdateSelectionState();
    }

    private void OnMenAudienceTapped(object? sender, TappedEventArgs e)
    {
        _selectedAudience = AudiencePreference.Men;
        UpdateSelectionState();
    }

    private async void OnMatchTapped(object? sender, TappedEventArgs e)
    {
        if (_selectedProfile is null || _isNavigating)
        {
            return;
        }

        _isNavigating = true;
        BusyOverlay.IsVisible = true;
        MatchButton.IsEnabled = false;

        try
        {
            await Navigation.PushAsync(new ZodiacLoadingPage(_selectedProfile, _selectedCategory, _selectedAudience));
        }
        finally
        {
            BusyOverlay.IsVisible = false;
            _isNavigating = false;
            UpdateSelectionState();
        }
    }

    private void UpdateSelectionState()
    {
        foreach (var profile in ZodiacProfiles.All)
        {
            var selected = _selectedProfile?.Sign == profile.Sign;
            var card = _zodiacCards[profile.Sign];
            card.BackgroundColor = Color.FromArgb(selected ? "#1C5B96" : "#0C315E");
            card.Stroke = Color.FromArgb(selected ? "#FFDA72" : "#315E90");
            card.StrokeThickness = selected ? 2d : 1d;
            _zodiacGlyphs[profile.Sign].TextColor = Color.FromArgb(selected ? "#FFDA72" : "#D8E9FA");
        }

        ApplySegment(SunCategoryBorder, SunCategoryLabel, SunCategorySubLabel, _selectedCategory == GlassesCategory.Sun);
        ApplySegment(OpticalCategoryBorder, OpticalCategoryLabel, OpticalCategorySubLabel, _selectedCategory == GlassesCategory.Optical);
        ApplySegment(WomenAudienceBorder, WomenAudienceLabel, null, _selectedAudience == AudiencePreference.Women);
        ApplySegment(MenAudienceBorder, MenAudienceLabel, null, _selectedAudience == AudiencePreference.Men);

        var hasProfile = _selectedProfile is not null;
        MatchButton.IsEnabled = hasProfile && !_isNavigating;
        MatchButton.Opacity = hasProfile ? 1 : 0.52;
        MatchButtonTitle.Text = hasProfile ? "Открыть мою подборку" : "Выбери знак, чтобы начать";
        MatchButtonSubTitle.Text = hasProfile
            ? "В подборке только позиции, которые есть в наличии"
            : "Подборка появится из позиций в наличии";

        if (_selectedProfile is null)
        {
            return;
        }

        var selectedProfile = _selectedProfile;
        HeroGlyphLabel.Text = selectedProfile.Symbol;
        HeroGlyphLabel.TextColor = Color.FromArgb(selectedProfile.AccentColor);
        OrbitRing.Stroke = Color.FromArgb(selectedProfile.AccentColor);
        AuraBorder.BackgroundColor = Color.FromArgb(selectedProfile.DeepColor);
        ZodiacFocusCard.Stroke = Color.FromArgb(selectedProfile.AccentColor);
        SelectedNameLabel.Text = selectedProfile.Name;
        SelectedDatesLabel.Text = selectedProfile.Dates;
        SelectedStoryLabel.Text = selectedProfile.StyleNote;
        ElementLabel.Text = selectedProfile.Element;
    }

    private static void ApplySegment(Border border, Label title, Label? subtitle, bool isSelected)
    {
        border.BackgroundColor = Color.FromArgb(isSelected ? "#1B548D" : "#0C315E");
        border.Stroke = Color.FromArgb(isSelected ? "#FFDA72" : "#315E90");
        border.StrokeThickness = isSelected ? 2d : 1d;
        title.TextColor = Color.FromArgb(isSelected ? "#FFFFFF" : "#DCEEFF");

        if (subtitle is not null)
        {
            subtitle.TextColor = Color.FromArgb(isSelected ? "#CDE7FF" : "#94B8DB");
        }
    }

    private void StartCosmicMotion()
    {
        _motionCts?.Cancel();
        _motionCts?.Dispose();
        _motionCts = new CancellationTokenSource();
        _ = AnimateCosmosAsync(_motionCts.Token);
    }

    private async Task AnimateCosmosAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.WhenAll(
                    OrbitRing.RotateTo(360, 15000, Easing.Linear),
                    AuraBorder.ScaleTo(1.06, 2100, Easing.SinInOut));

                OrbitRing.Rotation = 0;
                await AuraBorder.ScaleTo(1, 2100, Easing.SinInOut);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
