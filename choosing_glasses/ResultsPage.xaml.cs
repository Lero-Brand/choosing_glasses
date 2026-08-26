using Microsoft.Maui.Controls.Shapes;

namespace choosing_glasses;

public partial class ResultsPage : ContentPage
{
    private static readonly TimeSpan AutoReturnDelay = TimeSpan.FromMinutes(5);
    private readonly RecommendationSessionResult _session;
    private CancellationTokenSource? _autoReturnCts;

    public ResultsPage(RecommendationSessionResult session, ImageSource previewImage)
    {
        InitializeComponent();
        _session = session;
        PreviewImage.Source = previewImage;

        AnalysisFaceShapeLabel.Text = $"Форма лица: {session.Analysis.FaceShapeText}";
        AnalysisEyeSetLabel.Text = $"Посадка глаз: {session.Analysis.EyeSetText}";
        AnalysisShapesLabel.Text = $"Подходящие формы: {string.Join(", ", session.Analysis.RecommendedShapes.Select(GlassesRecommendationService.ShapeLabel))}";
        UpdateTimingsLabel();

        foreach (var item in session.Recommendations)
        {
            ResultsStack.Children.Add(CreateRecommendationCard(item));
        }
    }

    public void SetPresentationDuration(TimeSpan duration)
    {
        _session.Timings.SetResultsPresentationDuration(duration);
        UpdateTimingsLabel();
    }

    private void UpdateTimingsLabel()
    {
        var timings = _session.Timings;
        var cacheSuffix = timings.MoySkladCacheHit ? " (кеш)" : string.Empty;
        var total = timings.SelectionTotalDuration + timings.ResultsPresentationDuration;
        TimingsLabel.Text =
            $"AI: {FormatDuration(timings.AiDuration)} · " +
            $"Справочники МС: {FormatDuration(timings.MoySkladDictionariesDuration)} · " +
            $"Товары МС: {FormatDuration(timings.MoySkladProductsDuration)}{cacheSuffix}\n" +
            $"Локальный анализ: {FormatDuration(timings.LocalAnalysisDuration)} · " +
            $"Ранжирование: {FormatDuration(timings.RankingDuration)} · " +
            $"Показ: {FormatDuration(timings.ResultsPresentationDuration)} · " +
            $"Всего: {FormatDuration(total)}";
    }

    private static string FormatDuration(TimeSpan duration) => $"{duration.TotalSeconds:0.00} с";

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

    private void OnInfoClicked(object? sender, EventArgs e)
    {
        AnalysisOverlay.IsVisible = true;
    }

    private void OnAnalysisCloseClicked(object? sender, EventArgs e)
    {
        AnalysisOverlay.IsVisible = false;
    }

    private void OnAnalysisBackdropTapped(object? sender, TappedEventArgs e)
    {
        AnalysisOverlay.IsVisible = false;
    }

    private static View CreateRecommendationCard(FrameRecommendation item)
    {
        var cardGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(110)),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 12,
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
            FontSize = 16,
            FontAttributes = FontAttributes.Bold,
            LineBreakMode = LineBreakMode.WordWrap
        };

        var metaLabel = new Label
        {
            Margin = new Thickness(0, 6, 0, 0),
            Text = $"{item.ShapeText} · {item.Material} · {item.Color}",
            TextColor = Color.FromArgb("#6F7688"),
            FontSize = 12
        };

        var priceLabel = new Label
        {
            Margin = new Thickness(0, 10, 0, 0),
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
            Padding = 14,
            Content = cardGrid
        };
    }

    private static View CreateProductImage(FrameRecommendation item)
    {
        if (!string.IsNullOrWhiteSpace(item.ImageUrl))
        {
            return new Border
            {
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 16 },
                HeightRequest = 110,
                WidthRequest = 110,
                Content = new Image
                {
                    Aspect = Aspect.AspectFill,
                    Source = ImageSource.FromUri(new Uri(item.ImageUrl))
                }
            };
        }

        return new Border
        {
            BackgroundColor = Color.FromArgb("#F4F6FB"),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 16 },
            HeightRequest = 110,
            WidthRequest = 110,
            Content = new Label
            {
                Text = "Очки",
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center,
                TextColor = Color.FromArgb("#6F7688"),
                FontAttributes = FontAttributes.Bold
            }
        };
    }
}
