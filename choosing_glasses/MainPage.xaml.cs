using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace choosing_glasses;

public partial class MainPage : ContentPage
{
    private readonly Dictionary<ZodiacSign, Border> _zodiacCards = new();
    private readonly Dictionary<ZodiacSign, Label> _zodiacGlyphs = new();
    private bool _isNavigating;
    private int _lastColumnCount;

    public MainPage()
    {
        InitializeComponent();
        BuildZodiacCards();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        if (width <= 0 || height <= 0)
        {
            return;
        }

        var isTabletPortrait = height > width && width >= 600;
        var scale = isTabletPortrait
            ? Math.Clamp(width / 960d, 0.98d, 1.16d)
            : Math.Clamp(width / 390d, 0.9d, 1.05d);
        var horizontalPadding = isTabletPortrait
            ? Math.Clamp(width * 0.06d, 42d, 70d)
            : 20d;

        RootGrid.Padding = new Thickness(
            horizontalPadding,
            (isTabletPortrait ? 28d : 22d) * scale,
            horizontalPadding,
            (isTabletPortrait ? 30d : 22d) * scale);
        RootGrid.RowSpacing = (isTabletPortrait ? 18d : 14d) * scale;
        BrandLabel.FontSize = (isTabletPortrait ? 15d : 13d) * scale;
        HeadlineLabel.FontSize = (isTabletPortrait ? 40d : 31d) * scale;
        SubtitleLabel.FontSize = (isTabletPortrait ? 17d : 14d) * scale;
        ForecastCard.Padding = new Thickness(
            (isTabletPortrait ? 18d : 14d) * scale,
            (isTabletPortrait ? 14d : 11d) * scale);
        ChooseSignLabel.FontSize = (isTabletPortrait ? 13d : 11d) * scale;

        foreach (var glyph in _zodiacGlyphs.Values)
        {
            glyph.FontSize = (isTabletPortrait ? 48d : 35d) * scale;
        }

        ConfigureZodiacGrid(width, height);
    }

    private void BuildZodiacCards()
    {
        foreach (var profile in ZodiacProfiles.All)
        {
            var glyph = new Label
            {
                Text = profile.Symbol,
                FontSize = 48,
                TextColor = Color.FromArgb(profile.AccentColor),
                HorizontalTextAlignment = TextAlignment.Center,
                HorizontalOptions = LayoutOptions.Center
            };

            var card = new Border
            {
                BackgroundColor = Color.FromArgb("#0D3563"),
                Stroke = Color.FromArgb("#497CAC"),
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 22 },
                Padding = new Thickness(10),
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Fill,
                Content = new VerticalStackLayout
                {
                    Spacing = 2,
                    HorizontalOptions = LayoutOptions.Fill,
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        glyph,
                        new Label
                        {
                            Text = profile.Name,
                            FontSize = 16,
                            FontAttributes = FontAttributes.Bold,
                            TextColor = Colors.White,
                            HorizontalTextAlignment = TextAlignment.Center,
                            LineBreakMode = LineBreakMode.TailTruncation
                        }
                    }
                }
            };

            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => await OpenLoadingAsync(profile);
            card.GestureRecognizers.Add(tap);
            _zodiacCards.Add(profile.Sign, card);
            _zodiacGlyphs.Add(profile.Sign, glyph);
        }

        ConfigureZodiacGrid(Width > 0 ? Width : 960, Height > 0 ? Height : 1560);
    }

    private void ConfigureZodiacGrid(double width, double height)
    {
        var columns = width >= height ? 4 : 3;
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

        var rowCount = (int)Math.Ceiling(ZodiacProfiles.All.Count / (double)columns);
        for (var row = 0; row < rowCount; row++)
        {
            ZodiacGrid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        }

        for (var index = 0; index < ZodiacProfiles.All.Count; index++)
        {
            var profile = ZodiacProfiles.All[index];
            ZodiacGrid.Add(_zodiacCards[profile.Sign], index % columns, index / columns);
        }
    }

    private async Task OpenLoadingAsync(ZodiacProfile profile)
    {
        if (_isNavigating)
        {
            return;
        }

        _isNavigating = true;
        var card = _zodiacCards[profile.Sign];
        card.Stroke = Color.FromArgb(profile.AccentColor);
        card.StrokeThickness = 2;

        try
        {
            await card.ScaleTo(1.04, 100, Easing.CubicOut);
            await card.ScaleTo(1, 140, Easing.CubicIn);
            await Navigation.PushAsync(new ZodiacLoadingPage(
                profile,
                GlassesCategory.Sun,
                AudiencePreference.Women));
        }
        finally
        {
            card.Scale = 1;
            card.Stroke = Color.FromArgb("#497CAC");
            card.StrokeThickness = 1;
            _isNavigating = false;
        }
    }
}
