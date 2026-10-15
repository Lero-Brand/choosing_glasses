using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace choosing_glasses;

public partial class ZodiacResultsPage : LeroPage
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
        RootGrid.RowSpacing = (isTabletPortrait ? 18d : 12d) * scale;
        HeaderTitleLabel.FontSize = (isTabletPortrait ? 27d : 21d) * scale;
        BackButton.WidthRequest = (isTabletPortrait ? 58d : 48d) * scale;
        BackButton.HeightRequest = (isTabletPortrait ? 58d : 48d) * scale;
        ResultsGrid.RowSpacing = (isTabletPortrait ? 16d : 10d) * scale;

        RenderResults();
    }

    private void ApplyProfile()
    {
        var profile = _session.Profile;
        HeaderTitleLabel.Text = $"{profile.Symbol} {profile.Name}";
        CountLabel.Text = FormatCount(_recommendations.Count);
        CatalogMessageLabel.Text = _session.CatalogMessage ?? "Подборка загружена из каталога.";
        CatalogMessageLabel.IsVisible = true;
    }

    private void OnResultsSizeChanged(object? sender, EventArgs e)
    {
        if (ResultsScroll.Width <= 0 || ResultsScroll.Height <= 0)
        {
            return;
        }

        if (Math.Abs(ResultsScroll.Width - _lastWidth) < 1d
            && Math.Abs(ResultsScroll.Height - _lastHeight) < 1d)
        {
            return;
        }

        _lastWidth = ResultsScroll.Width;
        _lastHeight = ResultsScroll.Height;
        RenderResults();
    }

    private void OnResultsScrolled(object? sender, ScrolledEventArgs e) => RegisterInteraction();

    private void RenderResults()
    {
        if (ResultsScroll.Width <= 0)
        {
            return;
        }

        ResultsGrid.Children.Clear();
        ResultsGrid.ColumnDefinitions.Clear();
        ResultsGrid.RowDefinitions.Clear();
        ResultsGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

        if (_recommendations.Count == 0)
        {
            var emptyHeight = Math.Max(ResultsScroll.Height, 280d);
            ResultsGrid.RowDefinitions.Add(new RowDefinition(new GridLength(emptyHeight)));
            ResultsGrid.Add(CreateEmptyState(), 0, 0);
            return;
        }

        var isTabletPortrait = Height > Width && Width >= 600;
        var cardHeight = isTabletPortrait
            ? Math.Clamp(ResultsScroll.Width * 0.30d, 220d, 300d)
            : Math.Clamp(ResultsScroll.Width * 0.40d, 152d, 198d);

        for (var row = 0; row < _recommendations.Count; row++)
        {
            ResultsGrid.RowDefinitions.Add(new RowDefinition(new GridLength(cardHeight)));
        }

        for (var index = 0; index < _recommendations.Count; index++)
        {
            ResultsGrid.Add(CreateProductCard(_recommendations[index], cardHeight, isTabletPortrait), 0, index);
        }
    }

    private View CreateProductCard(FrameRecommendation item, double cardHeight, bool isTabletPortrait)
    {
        var imageSize = Math.Clamp(
            cardHeight - (isTabletPortrait ? 42d : 32d),
            isTabletPortrait ? 168d : 108d,
            isTabletPortrait ? 238d : 158d);
        var content = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(imageSize)),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = isTabletPortrait ? 18d : 12d,
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };

        var imageHolder = new Border
        {
            BackgroundColor = Color.FromArgb("#F7F2EA"),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = isTabletPortrait ? 20d : 15d },
            HeightRequest = imageSize,
            WidthRequest = imageSize,
            Padding = isTabletPortrait ? 8d : 5d,
            VerticalOptions = LayoutOptions.Center,
            Content = new Image
            {
                Aspect = Aspect.AspectFit,
                Source = CreateImageSource(item.ImageUrl)
            }
        };
        var title = new Label
        {
            Text = item.Name,
            TextColor = LeroUi.Ink,
            FontSize = isTabletPortrait ? 22d : 16d,
            FontAttributes = FontAttributes.Bold,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2
        };
        var details = new Label
        {
            Margin = new Thickness(0, isTabletPortrait ? 6d : 3d, 0, 0),
            Text = BuildDetails(item),
            TextColor = LeroUi.Muted,
            FontSize = isTabletPortrait ? 15d : 11d,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2
        };
        var stock = new Label
        {
            Margin = new Thickness(0, isTabletPortrait ? 8d : 5d, 0, 0),
            Text = item.StockText,
            TextColor = LeroUi.Success,
            FontSize = isTabletPortrait ? 14d : 10d,
            FontAttributes = FontAttributes.Bold,
            LineBreakMode = LineBreakMode.TailTruncation
        };
        var price = new Label
        {
            Text = item.PriceText,
            TextColor = LeroUi.Wine,
            FontSize = isTabletPortrait ? 21d : 16d,
            FontAttributes = FontAttributes.Bold,
            VerticalOptions = LayoutOptions.End,
            LineBreakMode = LineBreakMode.TailTruncation
        };

        content.Add(imageHolder, 0, 0);
        imageHolder.SetValue(Grid.RowSpanProperty, 4);
        content.Add(title, 1, 0);
        content.Add(details, 1, 1);
        content.Add(stock, 1, 2);
        content.Add(price, 1, 3);

        return new Border
        {
            BackgroundColor = Colors.White,
            Stroke = item.IsBest ? LeroUi.Wine : LeroUi.Line,
            StrokeThickness = item.IsBest ? 2d : 1d,
            StrokeShape = new RoundRectangle { CornerRadius = isTabletPortrait ? 24d : 18d },
            Padding = isTabletPortrait ? 20d : 12d,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill,
            Content = content
        };
    }

    private static string BuildDetails(FrameRecommendation item)
    {
        return string.Join(
            " · ",
            new[] { item.ShapeText, item.Material }
                .Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    private static ImageSource CreateImageSource(string? imageUrl)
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

    private View CreateEmptyState()
    {
        return new Border
        {
            BackgroundColor = Colors.White,
            Stroke = LeroUi.Line,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 22 },
            Padding = 28,
            Content = new Label
            {
                Text = _session.CatalogMessage ?? "Подходящих позиций в наличии пока нет.",
                TextColor = LeroUi.Ink,
                FontSize = Height > Width && Width >= 600 ? 20d : 16d,
                FontAttributes = FontAttributes.Bold,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center
            }
        };
    }

    private async void OnBackTapped(object? sender, TappedEventArgs e)
    {
        RegisterInteraction();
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
