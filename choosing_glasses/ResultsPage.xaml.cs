using Microsoft.Maui.Controls.Shapes;

namespace choosing_glasses;

public partial class ResultsPage : ContentPage
{
    private static readonly TimeSpan AutoReturnDelay = TimeSpan.FromMinutes(5);
    private readonly IReadOnlyList<FrameRecommendation> _recommendations;
    private double _lastResultsWidth;
    private double _lastResultsHeight;
    private CancellationTokenSource? _autoReturnCts;

    public ResultsPage(RecommendationSessionResult session)
    {
        InitializeComponent();
        _recommendations = session.Recommendations
            .Where(item => !string.IsNullOrWhiteSpace(item.ImageUrl))
            .ToArray();
        RenderEmptyStateIfNeeded();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        StartAutoReturnTimer();
    }

    protected override void OnDisappearing()
    {
        _autoReturnCts?.Cancel();
        _autoReturnCts?.Dispose();
        _autoReturnCts = null;
        base.OnDisappearing();
    }

    private void StartAutoReturnTimer()
    {
        _autoReturnCts?.Cancel();
        _autoReturnCts?.Dispose();
        _autoReturnCts = new CancellationTokenSource();
        _ = ReturnToCameraAsync(_autoReturnCts.Token);
    }

    private async Task ReturnToCameraAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(AutoReturnDelay, cancellationToken);
            await MainThread.InvokeOnMainThreadAsync(async () => await Navigation.PopToRootAsync());
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async void OnBackClicked(object? sender, EventArgs e)
    {
        await Navigation.PopAsync();
    }

    private void OnResultsSizeChanged(object? sender, EventArgs e)
    {
        if (ResultsScroll.Width <= 0 || ResultsScroll.Height <= 0)
        {
            return;
        }

        if (Math.Abs(ResultsScroll.Width - _lastResultsWidth) < 1d
            && Math.Abs(ResultsScroll.Height - _lastResultsHeight) < 1d)
        {
            return;
        }

        _lastResultsWidth = ResultsScroll.Width;
        _lastResultsHeight = ResultsScroll.Height;
        RenderResults();
    }

    private void RenderEmptyStateIfNeeded()
    {
        if (_recommendations.Count > 0)
        {
            return;
        }

        ResultsGrid.Children.Clear();
        ResultsGrid.ColumnDefinitions.Clear();
        ResultsGrid.RowDefinitions.Clear();
        ResultsGrid.Add(new Label
        {
            Text = "Подходящих очков с фото в наличии не найдено.",
            TextColor = Color.FromArgb("#11172B"),
            FontSize = 22,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        });
    }

    private void RenderResults()
    {
        if (_recommendations.Count == 0)
        {
            RenderEmptyStateIfNeeded();
            return;
        }

        var isTabletPortrait = Height > Width && Width >= 700;
        var columns = ResultsScroll.Width >= 600 ? 2 : 1;
        var visibleRows = columns == 2 ? 4 : 5;
        var spacing = isTabletPortrait ? 16d : 8d;
        var cardHeight = columns == 2
            ? Math.Max(isTabletPortrait ? 176d : 112d, (ResultsScroll.Height - (visibleRows - 1) * spacing) / visibleRows)
            : 132d;
        var metrics = CardMetrics.ForHeight(cardHeight, isTabletPortrait);

        RootGrid.Padding = isTabletPortrait
            ? new Thickness(Math.Clamp(Width * 0.05d, 34d, 76d), 26d, Math.Clamp(Width * 0.05d, 34d, 76d), 34d)
            : new Thickness(14, 12);
        RootGrid.RowDefinitions[0].Height = new GridLength(isTabletPortrait ? 64d : 44d);
        RootGrid.RowSpacing = isTabletPortrait ? 16d : 10d;
        BackButton.WidthRequest = isTabletPortrait ? 64d : 44d;
        BackButton.HeightRequest = isTabletPortrait ? 64d : 44d;
        BackButton.Padding = isTabletPortrait ? 14d : 8d;
        BackButton.CornerRadius = isTabletPortrait ? 20 : 14;
        ResultsGrid.ColumnSpacing = spacing;
        ResultsGrid.RowSpacing = spacing;
        ResultsGrid.Children.Clear();
        ResultsGrid.ColumnDefinitions.Clear();
        ResultsGrid.RowDefinitions.Clear();

        for (var column = 0; column < columns; column++)
        {
            ResultsGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        for (var row = 0; row < (int)Math.Ceiling(_recommendations.Count / (double)columns); row++)
        {
            ResultsGrid.RowDefinitions.Add(new RowDefinition(new GridLength(cardHeight)));
        }

        for (var index = 0; index < _recommendations.Count; index++)
        {
            ResultsGrid.Add(CreateRecommendationCard(_recommendations[index], metrics), index % columns, index / columns);
        }
    }

    private static View CreateRecommendationCard(FrameRecommendation item, CardMetrics metrics)
    {
        var cardGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(metrics.ImageSize)),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = metrics.Gap,
            VerticalOptions = LayoutOptions.Center,
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto)
            }
        };

        var productImage = CreateProductImage(item, metrics);
        cardGrid.Add(productImage, 0, 0);
        productImage.SetValue(Grid.RowSpanProperty, 3);

        var nameLabel = new Label
        {
            Text = item.Name,
            TextColor = Color.FromArgb("#11172B"),
            FontSize = metrics.NameFontSize,
            FontAttributes = FontAttributes.Bold,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2
        };

        var metaLabel = new Label
        {
            Margin = new Thickness(0, metrics.SmallGap, 0, 0),
            Text = $"{item.ShapeText} · {item.Material} · {item.Color}",
            TextColor = Color.FromArgb("#6F7688"),
            FontSize = metrics.MetaFontSize,
            MaxLines = 2,
            LineBreakMode = LineBreakMode.TailTruncation
        };

        var priceLabel = new Label
        {
            Margin = new Thickness(0, metrics.SmallGap + 2d, 0, 0),
            Text = item.PriceText,
            TextColor = Color.FromArgb("#11172B"),
            FontAttributes = FontAttributes.Bold,
            FontSize = metrics.PriceFontSize
        };

        cardGrid.Add(nameLabel, 1, 0);
        cardGrid.Add(metaLabel, 1, 1);
        cardGrid.Add(priceLabel, 1, 2);

        return new Border
        {
            BackgroundColor = Colors.White,
            Stroke = Color.FromArgb(item.IsBest ? "#5B64FF" : "#E1E6F2"),
            StrokeThickness = item.IsBest ? 2 : 1,
            StrokeShape = new RoundRectangle { CornerRadius = metrics.CardRadius },
            Padding = metrics.CardPadding,
            Content = cardGrid
        };
    }

    private static View CreateProductImage(FrameRecommendation item, CardMetrics metrics)
    {
        return new Border
        {
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = metrics.ImageRadius },
            HeightRequest = metrics.ImageSize,
            WidthRequest = metrics.ImageSize,
            Content = new Image
            {
                Aspect = Aspect.AspectFit,
                Source = ImageSource.FromUri(new Uri(item.ImageUrl!))
            }
        };
    }

    private readonly record struct CardMetrics(
        double ImageSize,
        double CardPadding,
        double Gap,
        double SmallGap,
        double NameFontSize,
        double MetaFontSize,
        double PriceFontSize,
        double CardRadius,
        double ImageRadius)
    {
        public static CardMetrics ForHeight(double cardHeight, bool isTabletPortrait)
        {
            if (!isTabletPortrait)
            {
                return new CardMetrics(88, 10, 8, 3, 14, 11, 15, 20, 12);
            }

            var imageSize = Math.Clamp(cardHeight - 56d, 132d, 220d);
            return new CardMetrics(
                imageSize,
                Math.Clamp(cardHeight * 0.08d, 16d, 24d),
                16,
                6,
                Math.Clamp(cardHeight * 0.085d, 18d, 24d),
                Math.Clamp(cardHeight * 0.06d, 13d, 17d),
                Math.Clamp(cardHeight * 0.075d, 17d, 22d),
                24,
                18);
        }
    }
}
