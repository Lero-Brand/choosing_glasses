using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace choosing_glasses;

public partial class ZodiacResultsPage : ContentPage
{
    private const int VisibleRecommendationCount = 4;
    private readonly ZodiacRecommendationSession _session;
    private readonly IReadOnlyList<FrameRecommendation> _recommendations;
    private double _lastWidth;
    private double _lastHeight;

    public ZodiacResultsPage(ZodiacRecommendationSession session)
    {
        InitializeComponent();
        _session = session;
        _recommendations = session.Recommendations.Take(VisibleRecommendationCount).ToArray();
        ApplyProfile();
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
            : 18d;

        RootGrid.Padding = new Thickness(
            horizontalPadding,
            26d * scale,
            horizontalPadding,
            28d * scale);
        RootGrid.RowSpacing = (isTabletPortrait ? 16d : 12d) * scale;
        HeaderTitleLabel.FontSize = (isTabletPortrait ? 27d : 21d) * scale;
        ProfileNameLabel.FontSize = (isTabletPortrait ? 22d : 18d) * scale;
        ProfileMetaLabel.FontSize = (isTabletPortrait ? 13d : 11d) * scale;
        ResultsGrid.ColumnSpacing = (isTabletPortrait ? 16d : 10d) * scale;
        ResultsGrid.RowSpacing = (isTabletPortrait ? 16d : 10d) * scale;

        RenderResults();
    }

    private void ApplyProfile()
    {
        var profile = _session.Profile;
        HeaderTitleLabel.Text = $"{profile.Name} · четыре оправы";
        CountLabel.Text = FormatCount(_recommendations.Count);
        ProfileGlyphLabel.Text = profile.Symbol;
        ProfileGlyphLabel.TextColor = Color.FromArgb(profile.AccentColor);
        ProfileMedallion.Stroke = Color.FromArgb(profile.AccentColor);
        ProfileCard.Stroke = Color.FromArgb(profile.AccentColor);
        ProfileNameLabel.Text = profile.Name;
        ProfileMetaLabel.Text = "Прогноз на стиль готов";
        ResultsCaptionLabel.Text = $"{profile.Name.ToUpperInvariant()} РЕКОМЕНДУЕТ";
    }

    private void OnResultsSizeChanged(object? sender, EventArgs e)
    {
        if (ResultsGrid.Width <= 0 || ResultsGrid.Height <= 0)
        {
            return;
        }

        if (Math.Abs(ResultsGrid.Width - _lastWidth) < 1d
            && Math.Abs(ResultsGrid.Height - _lastHeight) < 1d)
        {
            return;
        }

        _lastWidth = ResultsGrid.Width;
        _lastHeight = ResultsGrid.Height;
        RenderResults();
    }

    private void RenderResults()
    {
        if (ResultsGrid.Width <= 0 || ResultsGrid.Height <= 0)
        {
            return;
        }

        ResultsGrid.Children.Clear();
        ResultsGrid.ColumnDefinitions.Clear();
        ResultsGrid.RowDefinitions.Clear();

        for (var column = 0; column < 2; column++)
        {
            ResultsGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        for (var row = 0; row < 2; row++)
        {
            ResultsGrid.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        }

        if (_recommendations.Count == 0)
        {
            var emptyState = CreateEmptyState();
            ResultsGrid.Add(emptyState, 0, 0);
            Grid.SetColumnSpan(emptyState, 2);
            Grid.SetRowSpan(emptyState, 2);
            return;
        }

        var cardHeight = (ResultsGrid.Height - ResultsGrid.RowSpacing) / 2d;
        var cardWidth = (ResultsGrid.Width - ResultsGrid.ColumnSpacing) / 2d;
        var isTabletPortrait = Height > Width && Width >= 600;

        foreach (var item in _recommendations.Select((item, index) => new { item, index }))
        {
            ResultsGrid.Add(
                CreateProductCard(item.item, cardWidth, cardHeight, isTabletPortrait),
                item.index % 2,
                item.index / 2);
        }
    }

    private View CreateProductCard(
        FrameRecommendation item,
        double cardWidth,
        double cardHeight,
        bool isTabletPortrait)
    {
        var imageSize = Math.Clamp(
            Math.Min(cardHeight - 42d, cardWidth * 0.43d),
            isTabletPortrait ? 130d : 92d,
            isTabletPortrait ? 190d : 132d);
        var content = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(imageSize)),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = isTabletPortrait ? 14d : 9d,
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };

        var image = new Image
        {
            Aspect = Aspect.AspectFit,
            Source = CreateImageSource(item.ImageUrl)
        };
        var imageHolder = new Border
        {
            BackgroundColor = Color.FromArgb("#F7F8FB"),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = isTabletPortrait ? 20d : 15d },
            HeightRequest = imageSize,
            WidthRequest = imageSize,
            Padding = 5,
            VerticalOptions = LayoutOptions.Center,
            Content = image
        };

        var badge = new Border
        {
            BackgroundColor = Color.FromArgb("#255C8D"),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Padding = new Thickness(8, 4),
            HorizontalOptions = LayoutOptions.Start,
            Content = new Label
            {
                Text = "ТВОЙ СТИЛЬ",
                TextColor = Color.FromArgb("#FFE59B"),
                FontSize = isTabletPortrait ? 10d : 8d,
                FontAttributes = FontAttributes.Bold
            }
        };
        var title = new Label
        {
            Text = item.Name,
            TextColor = Colors.White,
            FontSize = isTabletPortrait ? 18d : 13d,
            FontAttributes = FontAttributes.Bold,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2,
            Margin = new Thickness(0, 7, 0, 0)
        };
        var shape = new Label
        {
            Text = item.ShapeText,
            TextColor = Color.FromArgb("#B7D0E7"),
            FontSize = isTabletPortrait ? 13d : 10d,
            LineBreakMode = LineBreakMode.TailTruncation,
            Margin = new Thickness(0, 4, 0, 0)
        };
        var price = new Label
        {
            Text = item.PriceText,
            TextColor = Color.FromArgb("#FFDA72"),
            FontSize = isTabletPortrait ? 17d : 13d,
            FontAttributes = FontAttributes.Bold,
            VerticalOptions = LayoutOptions.End
        };

        content.Add(imageHolder, 0, 0);
        imageHolder.SetValue(Grid.RowSpanProperty, 4);
        content.Add(badge, 1, 0);
        content.Add(title, 1, 1);
        content.Add(shape, 1, 2);
        content.Add(price, 1, 3);

        return new Border
        {
            BackgroundColor = Color.FromArgb(item.IsBest ? "#174B83" : "#103864"),
            Stroke = Color.FromArgb(item.IsBest ? _session.Profile.AccentColor : "#3D6E9F"),
            StrokeThickness = item.IsBest ? 2d : 1d,
            StrokeShape = new RoundRectangle { CornerRadius = isTabletPortrait ? 24d : 18d },
            Padding = isTabletPortrait ? 17d : 11d,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill,
            Content = content
        };
    }

    private static ImageSource? CreateImageSource(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return ImageSource.FromFile("glasses_sun.svg");
        }

        const string resourcePrefix = "resource:";
        if (imageUrl.StartsWith(resourcePrefix, StringComparison.OrdinalIgnoreCase))
        {
            return ImageSource.FromFile(imageUrl[resourcePrefix.Length..]);
        }

        return Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri)
            ? ImageSource.FromUri(uri)
            : ImageSource.FromFile("glasses_sun.svg");
    }

    private static View CreateEmptyState() => new Border
    {
        BackgroundColor = Color.FromArgb("#103864"),
        Stroke = Color.FromArgb("#3D6E9F"),
        StrokeThickness = 1,
        StrokeShape = new RoundRectangle { CornerRadius = 22 },
        Padding = 28,
        Content = new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center,
            Spacing = 8,
            Children =
            {
                new Label
                {
                    Text = "✦",
                    TextColor = Color.FromArgb("#FFDA72"),
                    FontSize = 42,
                    HorizontalTextAlignment = TextAlignment.Center
                },
                new Label
                {
                    Text = "Подборка готовится",
                    TextColor = Colors.White,
                    FontSize = 18,
                    FontAttributes = FontAttributes.Bold,
                    HorizontalTextAlignment = TextAlignment.Center
                }
            }
        }
    };

    private async void OnBackTapped(object? sender, TappedEventArgs e)
    {
        await Navigation.PopToRootAsync();
    }

    private async void OnChangeSignTapped(object? sender, TappedEventArgs e)
    {
        await Navigation.PopToRootAsync();
    }

    private static string FormatCount(int count)
    {
        var mod10 = count % 10;
        var mod100 = count % 100;
        var label = mod10 == 1 && mod100 != 11
            ? "позиция"
            : mod10 is >= 2 and <= 4 && (mod100 < 12 || mod100 > 14)
                ? "позиции"
                : "позиций";
        return $"{count} {label}";
    }
}
