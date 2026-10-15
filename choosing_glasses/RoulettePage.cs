namespace choosing_glasses;

public sealed class RoulettePage : LeroPage
{
    private readonly Grid _root = new();
    private readonly Grid _scene = new();
    private readonly Image _wheel = new() { Source = ImageSource.FromFile("lero_roulette_local.png"), Aspect = Aspect.AspectFit };
    private readonly Label _status = LeroUi.Body("Колесо выберет демонстрационную линию оправ.");
    private readonly Border _resultCard;
    private readonly Image _resultImage = new() { Aspect = Aspect.AspectFit, HeightRequest = 100 };
    private readonly Label _resultTitle = LeroUi.Title(string.Empty);
    private readonly Button _spinButton;
    private bool _spinning;
    private int _spinGeneration;

    public RoulettePage()
    {
        _spinButton = LeroUi.PrimaryButton("Запустить рулетку", async (_, _) => await SpinAsync());
        _resultCard = BuildResultCard();
        BuildLayout();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var landscape = width > height;
        _root.Padding = new Thickness(Math.Clamp(width * 0.045, 18, 68), Math.Clamp(height * 0.03, 16, 40));
        _scene.ColumnDefinitions.Clear();
        _scene.RowDefinitions.Clear();
        if (landscape)
        {
            _scene.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            _scene.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            Grid.SetColumn(_wheel.Parent as View ?? _wheel, 0);
            Grid.SetColumn(_resultCard, 1);
            Grid.SetRow(_resultCard, 0);
        }
        else
        {
            _scene.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            _scene.RowDefinitions.Add(new RowDefinition(GridLength.Star));
            _scene.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetColumn(_resultCard, 0);
            Grid.SetRow(_resultCard, 1);
        }

        var compactPortrait = !landscape && width < 500;
        var wheelSize = compactPortrait
            ? Math.Clamp(Math.Min(width * 0.58, height * 0.25), 140, 205)
            : Math.Clamp(Math.Min(width * (landscape ? 0.44 : 0.72), height * (landscape ? 0.58 : 0.42)), 210, 520);
        _wheel.WidthRequest = wheelSize;
        _wheel.HeightRequest = wheelSize;
        _resultCard.Margin = compactPortrait ? 4 : 16;
        _resultImage.HeightRequest = compactPortrait ? 70 : 100;
        _resultTitle.FontSize = compactPortrait ? 20 : 24;
    }

    protected override void OnDisappearing()
    {
        _spinGeneration++;
        _wheel.AbortAnimation("RotationTo");
        _resultCard.AbortAnimation("FadeTo");
        _spinning = false;
        _spinButton.IsEnabled = true;
        base.OnDisappearing();
    }

    private void BuildLayout()
    {
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowSpacing = 14;
        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 16 };
        header.Add(LeroUi.SecondaryButton("← Меню", async (_, _) => await ReturnHomeAsync()));
        var titles = new VerticalStackLayout { Spacing = 2 };
        titles.Add(LeroUi.Eyebrow("Игра 03"));
        titles.Add(LeroUi.Title("Рулетка оправ"));
        header.Add(titles, 1, 0);
        _root.Add(header);
        _status.HorizontalTextAlignment = TextAlignment.Center;
        _root.Add(_status, 0, 1);

        var wheelStage = new Grid { HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        wheelStage.Add(_wheel);
        wheelStage.Add(new Label
        {
            Text = "▼",
            TextColor = LeroUi.WineDark,
            FontSize = 38,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Start,
            TranslationY = -8
        });
        _scene.Add(wheelStage);
        _scene.Add(_resultCard, 0, 1);
        _root.Add(_scene, 0, 2);
        _spinButton.HorizontalOptions = LayoutOptions.Center;
        _root.Add(_spinButton, 0, 3);
        Content = _root;
    }

    private Border BuildResultCard()
    {
        _resultTitle.FontSize = 24;
        var content = new VerticalStackLayout { Spacing = 10, HorizontalOptions = LayoutOptions.Center };
        content.Add(LeroUi.Eyebrow("Результат"));
        content.Add(_resultImage);
        content.Add(_resultTitle);
        content.Add(new Label
        {
            Text = "Демонстрационная локальная графика. Наличие и цена требуют подключения каталога.",
            TextColor = LeroUi.Muted,
            FontSize = 12,
            HorizontalTextAlignment = TextAlignment.Center
        });
        var card = LeroUi.Card(content);
        card.IsVisible = false;
        card.Margin = 16;
        card.VerticalOptions = LayoutOptions.Center;
        return card;
    }

    private async Task SpinAsync()
    {
        if (_spinning)
        {
            return;
        }

        RegisterInteraction();
        _spinning = true;
        var generation = ++_spinGeneration;
        _spinButton.IsEnabled = false;
        _resultCard.IsVisible = false;
        _status.Text = "Колесо вращается…";
        var round = RouletteRoundEngine.Create(Random.Shared);
        var startRotation = RouletteRoundEngine.Normalize(_wheel.Rotation);
        _wheel.Rotation = startRotation;
        var destination = RouletteRoundEngine.ComputeSpinDestination(startRotation, round.TargetRotation);
        await _wheel.RotateTo(destination, 3300, Easing.CubicOut);
        if (generation != _spinGeneration)
        {
            return;
        }

        _wheel.Rotation = RouletteRoundEngine.Normalize(round.TargetRotation);
        _resultImage.Source = ImageSource.FromFile(round.Frame.Image);
        _resultTitle.Text = $"Сектор {round.SelectedIndex + 1}: {round.Frame.Name}";
        _resultCard.IsVisible = true;
        _resultCard.Opacity = 0;
        await _resultCard.FadeTo(1, 250);
        if (generation != _spinGeneration)
        {
            return;
        }

        _status.Text = $"Ваш выбор — {round.Frame.Name}";
        _spinButton.Text = "Крутить ещё раз";
        _spinButton.IsEnabled = true;
        _spinning = false;
    }

#if DEBUG
    internal void BeginCaptureSpin() => _ = SpinAsync();
#endif
}
