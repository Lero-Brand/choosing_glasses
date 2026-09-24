using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace choosing_glasses;

public partial class ZodiacResultsPage : ContentPage
{
    private readonly ZodiacRecommendationSession _session;
    private readonly IReadOnlyList<FrameRecommendation> _recommendations;
    private double _lastWidth;
    private double _lastHeight;

    public ZodiacResultsPage(ZodiacRecommendationSession session)
    {
        InitializeComponent();
        _session = session;
        _recommendations = session.Recommendations
            .Where(item => !string.IsNullOrWhiteSpace(item.ImageUrl))
            .ToArray();
        ApplyProfile();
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

        RootGrid.Padding = new Thickness(
            isTabletPortrait ? Math.Clamp(width * 0.065d, 46d, 82d) : 18d,
            25d * scale,
            isTabletPortrait ? Math.Clamp(width * 0.065d, 46d, 82d) : 18d,
            25d * scale);
        RootGrid.RowSpacing = (isTabletPortrait ? 20d : 14d) * scale;
        HeaderTitleLabel.FontSize = (isTabletPortrait ? 25d : 21d) * scale;
        ProfileNameLabel.FontSize = (isTabletPortrait ? 23d : 19d) * scale;
        ProfileStoryLabel.FontSize = (isTabletPortrait ? 13d : 12d) * scale;

        RenderResults();
    }

    private void ApplyProfile()
    {
        var profile = _session.Profile;
        HeaderTitleLabel.Text = $"{profile.Name} — твой стиль";
        CountLabel.Text = FormatCount(_recommendations.Count);
        ProfileGlyphLabel.Text = profile.Symbol;
        ProfileGlyphLabel.TextColor = Color.FromArgb(profile.AccentColor);
        ProfileMedallion.Stroke = Color.FromArgb(profile.AccentColor);
        ProfileCard.Stroke = Color.FromArgb(profile.AccentColor);
        ProfileNameLabel.Text = profile.Name;
        ProfileMetaLabel.Text = $"{profile.Element} · {_session.CategoryTitle}";
        ProfileStoryLabel.Text = profile.Headline;
        ResultsCaptionLabel.Text = $"{profile.Name.ToUpperInvariant()} РЕКОМЕНДУЕТ";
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

    private void RenderResults()
    {
        if (ResultsScroll.Width <= 0)
        {
            return;
        }

        ResultsGrid.Children.Clear();
        ResultsGrid.ColumnDefinitions.Clear();
        ResultsGrid.RowDefinitions.Clear();

        if (_recommendations.Count == 0)
        {
            ResultsGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            ResultsGrid.RowDefinitions.Add(new RowDefinition(260));
            ResultsGrid.Add(CreateEmptyState(), 0, 0);
            return;
        }

        var isTabletPortrait = Height > Width && Width >= 700;
        var columns = ResultsScroll.Width >= 600 ? 2 : 1;
        var cardHeight = isTabletPortrait ? 246d : columns == 2 ? 210d : 174d;
        ResultsGrid.ColumnSpacing = isTabletPortrait ? 16d : 12d;
        ResultsGrid.RowSpacing = isTabletPortrait ? 16d : 12d;

        for (var column = 0; column < columns; column++)
        {
            ResultsGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        var rows = (int)Math.Ceiling(_recommendations.Count / (double)columns);
        for (var row = 0; row < rows; row++)
        {
            ResultsGrid.RowDefinitions.Add(new RowDefinition(cardHeight));
        }

        for (var index = 0; index < _recommendations.Count; index++)
        {
            ResultsGrid.Add(CreateProductCard(_recommendations[index], cardHeight, isTabletPortrait), index % columns, index / columns);
        }
    }

    private View CreateProductCard(FrameRecommendation item, double cardHeight, bool isTabletPortrait)
    {
        var imageSize = Math.Clamp(cardHeight - (isTabletPortrait ? 48d : 40d), 128d, 188d);
        var content = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(imageSize)),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = isTabletPortrait ? 15d : 11d,
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };

        var image = new Image
        {
            Aspect = Aspect.AspectFit,
            Source = Uri.TryCreate(item.ImageUrl, UriKind.Absolute, out var uri) ? ImageSource.FromUri(uri) : null
        };
        var imageHolder = new Border
        {
            BackgroundColor = Color.FromArgb("#F7F8FB"),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = isTabletPortrait ? 20d : 16d },
            HeightRequest = imageSize,
            WidthRequest = imageSize,
            Padding = 5,
            Content = image
        };
        content.Add(imageHolder, 0, 0);
        imageHolder.SetValue(Grid.RowSpanProperty, 5);

        var matchBadge = new Border
        {
            BackgroundColor = Color.FromArgb("#255C8D"),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Padding = new Thickness(8, 4),
            HorizontalOptions = LayoutOptions.Start,
            Content = new Label
            {
                Text = $"АСТРОМЭТЧ {item.Score}%",
                TextColor = Color.FromArgb("#FFE59B"),
                FontSize = isTabletPortrait ? 10d : 9d,
                FontAttributes = FontAttributes.Bold
            }
        };
        var title = new Label
        {
            Text = item.Name,
            TextColor = Colors.White,
            FontSize = isTabletPortrait ? 17d : 14d,
            FontAttributes = FontAttributes.Bold,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2,
            Margin = new Thickness(0, 7, 0, 0)
        };
        var details = new Label
        {
            Text = $"{item.ShapeText} · {item.Color}",
            TextColor = Color.FromArgb("#B7D0E7"),
            FontSize = isTabletPortrait ? 12d : 10d,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2,
            Margin = new Thickness(0, 4, 0, 0)
        };
        var note = new Label
        {
            Text = item.ReasonSummary,
            TextColor = Color.FromArgb("#D9E8F6"),
            FontSize = isTabletPortrait ? 11d : 9d,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2,
            VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(0, 6, 0, 0)
        };
        var price = new Label
        {
            Text = item.PriceText,
            TextColor = Color.FromArgb("#FFDA72"),
            FontSize = isTabletPortrait ? 16d : 14d,
            FontAttributes = FontAttributes.Bold,
            VerticalOptions = LayoutOptions.End
        };

        content.Add(matchBadge, 1, 0);
        content.Add(title, 1, 1);
        content.Add(details, 1, 2);
        content.Add(note, 1, 3);
        content.Add(price, 1, 4);

        return new Border
        {
            BackgroundColor = Color.FromArgb(item.IsBest ? "#174B83" : "#103864"),
            Stroke = Color.FromArgb(item.IsBest ? _session.Profile.AccentColor : "#3D6E9F"),
            StrokeThickness = item.IsBest ? 2d : 1d,
            StrokeShape = new RoundRectangle { CornerRadius = isTabletPortrait ? 24d : 20d },
            Padding = isTabletPortrait ? 17d : 13d,
            Content = content
        };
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
                    Text = "Подходящих позиций сейчас нет",
                    TextColor = Colors.White,
                    FontSize = 18,
                    FontAttributes = FontAttributes.Bold,
                    HorizontalTextAlignment = TextAlignment.Center
                },
                new Label
                {
                    Text = "Смените тип очков или загляните позже: каталог обновляется по наличию.",
                    TextColor = Color.FromArgb("#C1D5EC"),
                    FontSize = 13,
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
