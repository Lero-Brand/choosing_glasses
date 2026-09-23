using Microsoft.Maui.Controls.Shapes;

namespace choosing_glasses;

public partial class ResultsPage : ContentPage
{
    private static readonly TimeSpan AutoReturnDelay = TimeSpan.FromMinutes(5);
    private readonly List<View> _cards = new();
    private CancellationTokenSource? _autoReturnCts;

    public ResultsPage(RecommendationSessionResult session)
    {
        InitializeComponent();
        foreach (var item in session.Recommendations.Where(item => !string.IsNullOrWhiteSpace(item.ImageUrl)))
        {
            _cards.Add(CreateRecommendationCard(item));
        }

        if (_cards.Count == 0)
        {
            ResultsGrid.Add(new Label
            {
                Text = "Подходящих очков с фото в наличии не найдено.",
                TextColor = Color.FromArgb("#11172B"),
                FontSize = 18
            });
        }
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
        if (_cards.Count == 0 || ResultsScroll.Width <= 0 || ResultsScroll.Height <= 0)
            return;

        var columns = ResultsScroll.Width >= 600 ? 2 : 1;
        var cardHeight = columns == 2
            ? Math.Max(112, (ResultsScroll.Height - 3 * ResultsGrid.RowSpacing) / 4)
            : 120;

        ResultsGrid.Children.Clear();
        ResultsGrid.ColumnDefinitions.Clear();
        ResultsGrid.RowDefinitions.Clear();
        for (var column = 0; column < columns; column++)
            ResultsGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (var row = 0; row < (int)Math.Ceiling(_cards.Count / (double)columns); row++)
            ResultsGrid.RowDefinitions.Add(new RowDefinition(new GridLength(cardHeight)));
        for (var index = 0; index < _cards.Count; index++)
            ResultsGrid.Add(_cards[index], index % columns, index / columns);
    }

    private static View CreateRecommendationCard(FrameRecommendation item)
    {
        var cardGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(88)),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 8,
            VerticalOptions = LayoutOptions.Center,
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto)
            }
        };

        var productImage = CreateProductImage(item);
        cardGrid.Add(productImage, 0, 0);
        productImage.SetValue(Grid.RowSpanProperty, 3);

        var nameLabel = new Label
        {
            Text = item.Name,
            TextColor = Color.FromArgb("#11172B"),
            FontSize = 14,
            FontAttributes = FontAttributes.Bold,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2
        };

        var metaLabel = new Label
        {
            Margin = new Thickness(0, 3, 0, 0),
            Text = $"{item.ShapeText} · {item.Material} · {item.Color}",
            TextColor = Color.FromArgb("#6F7688"),
            FontSize = 11,
            MaxLines = 2,
            LineBreakMode = LineBreakMode.TailTruncation
        };

        var priceLabel = new Label
        {
            Margin = new Thickness(0, 4, 0, 0),
            Text = item.PriceText,
            TextColor = Color.FromArgb("#11172B"),
            FontAttributes = FontAttributes.Bold,
            FontSize = 15
        };

        cardGrid.Add(nameLabel, 1, 0);
        cardGrid.Add(metaLabel, 1, 1);
        cardGrid.Add(priceLabel, 1, 2);

        return new Border
        {
            BackgroundColor = Colors.White,
            Stroke = Color.FromArgb(item.IsBest ? "#5B64FF" : "#E1E6F2"),
            StrokeThickness = item.IsBest ? 2 : 1,
            StrokeShape = new RoundRectangle { CornerRadius = 20 },
            Padding = 10,
            Content = cardGrid
        };
    }

    private static View CreateProductImage(FrameRecommendation item)
    {
        return new Border
        {
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            HeightRequest = 88,
            WidthRequest = 88,
            Content = new Image
            {
                Aspect = Aspect.AspectFit,
                Source = ImageSource.FromUri(new Uri(item.ImageUrl!))
            }
        };
    }
}
