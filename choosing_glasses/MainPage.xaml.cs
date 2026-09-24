using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace choosing_glasses;

public partial class MainPage : ContentPage
{
    private readonly Dictionary<ZodiacSign, Border> _zodiacCards = new();
    private readonly Dictionary<ZodiacSign, Label> _zodiacGlyphs = new();
    private readonly Dictionary<ZodiacSign, Label> _zodiacNames = new();
    private CancellationTokenSource? _animationCts;
    private bool _isNavigating;
    private int _lastColumnCount;

    public MainPage()
    {
        InitializeComponent();
        BuildZodiacCards();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        StartZodiacAnimations();
    }

    protected override void OnDisappearing()
    {
        StopZodiacAnimations();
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
        var scale = isTabletPortrait
            ? Math.Clamp(width / 960d, 0.98d, 1.16d)
            : Math.Clamp(width / 390d, 0.9d, 1.06d);
        var horizontalPadding = isTabletPortrait
            ? Math.Clamp(width * 0.06d, 42d, 70d)
            : 20d;

        RootGrid.Padding = new Thickness(
            horizontalPadding,
            (isTabletPortrait ? 38d : 26d) * scale,
            horizontalPadding,
            (isTabletPortrait ? 38d : 26d) * scale);
        RootGrid.RowSpacing = (isTabletPortrait ? 28d : 18d) * scale;
        HeadlineLabel.FontSize = (isTabletPortrait ? 38d : 28d) * scale;
        ZodiacGrid.ColumnSpacing = (isTabletPortrait ? 18d : 12d) * scale;
        ZodiacGrid.RowSpacing = (isTabletPortrait ? 18d : 12d) * scale;

        foreach (var glyph in _zodiacGlyphs.Values)
        {
            glyph.FontSize = (isTabletPortrait ? 68d : 47d) * scale;
        }

        foreach (var name in _zodiacNames.Values)
        {
            name.FontSize = (isTabletPortrait ? 18d : 14d) * scale;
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
                FontSize = 68,
                TextColor = Color.FromArgb(profile.AccentColor),
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center,
                HorizontalOptions = LayoutOptions.Center
            };
            var name = new Label
            {
                Text = profile.Name,
                FontSize = 18,
                FontAttributes = FontAttributes.Bold,
                TextColor = Colors.White,
                HorizontalTextAlignment = TextAlignment.Center,
                LineBreakMode = LineBreakMode.TailTruncation
            };
            var card = new Border
            {
                BackgroundColor = Color.FromArgb("#0B2E59"),
                Stroke = Color.FromArgb(profile.AccentColor),
                StrokeThickness = 2,
                StrokeShape = new RoundRectangle { CornerRadius = 28 },
                Shadow = new Shadow
                {
                    Brush = new SolidColorBrush(Color.FromArgb(profile.AccentColor)),
                    Opacity = 0.5f,
                    Radius = 16,
                    Offset = new Point(0, 4)
                },
                Padding = new Thickness(10),
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Fill,
                Content = new VerticalStackLayout
                {
                    Spacing = 0,
                    HorizontalOptions = LayoutOptions.Fill,
                    VerticalOptions = LayoutOptions.Center,
                    Children =
                    {
                        glyph,
                        name
                    }
                }
            };

            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => await OpenLoadingAsync(profile);
            card.GestureRecognizers.Add(tap);
            _zodiacCards.Add(profile.Sign, card);
            _zodiacGlyphs.Add(profile.Sign, glyph);
            _zodiacNames.Add(profile.Sign, name);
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

    private void StartZodiacAnimations()
    {
        StopZodiacAnimations();
        _animationCts = new CancellationTokenSource();

        foreach (var item in ZodiacProfiles.All.Select((profile, index) => new { profile, index }))
        {
            _ = PulseCardAsync(
                _zodiacCards[item.profile.Sign],
                _zodiacGlyphs[item.profile.Sign],
                item.index,
                _animationCts.Token);
        }
    }

    private void StopZodiacAnimations()
    {
        _animationCts?.Cancel();
        _animationCts?.Dispose();
        _animationCts = null;

        foreach (var card in _zodiacCards.Values)
        {
            card.Scale = 1;
            card.Opacity = 1;
        }

        foreach (var glyph in _zodiacGlyphs.Values)
        {
            glyph.Scale = 1;
        }
    }

    private static async Task PulseCardAsync(
        Border card,
        Label glyph,
        int index,
        CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(index * 110), cancellationToken);

            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.WhenAll(
                    card.ScaleTo(1.035, 950u, Easing.SinInOut),
                    card.FadeTo(0.86, 950u, Easing.SinInOut),
                    glyph.ScaleTo(1.12, 950u, Easing.SinInOut));
                await Task.WhenAll(
                    card.ScaleTo(1, 950u, Easing.SinInOut),
                    card.FadeTo(1, 950u, Easing.SinInOut),
                    glyph.ScaleTo(1, 950u, Easing.SinInOut));
                await Task.Delay(360, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task OpenLoadingAsync(ZodiacProfile profile)
    {
        if (_isNavigating)
        {
            return;
        }

        _isNavigating = true;
        StopZodiacAnimations();
        var card = _zodiacCards[profile.Sign];
        card.StrokeThickness = 3;

        try
        {
            await card.ScaleTo(1.055, 120, Easing.CubicOut);
            await card.ScaleTo(1, 160, Easing.CubicIn);
            await Navigation.PushAsync(new ZodiacLoadingPage(
                profile,
                GlassesCategory.Sun,
                AudiencePreference.All));
        }
        finally
        {
            card.Scale = 1;
            card.Opacity = 1;
            card.StrokeThickness = 2;
            _isNavigating = false;
        }
    }
}
