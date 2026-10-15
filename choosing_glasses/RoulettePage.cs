namespace choosing_glasses;

public sealed class RoulettePage : LeroPage
{
    private readonly Grid _root = new();
    private readonly Grid _scene = new();
    private readonly Grid _wheelStage = new();
    private readonly Image _wheel = new() { Source = ImageSource.FromFile("lero_roulette_local.png"), Aspect = Aspect.AspectFit };
    private readonly Label _pointer = new()
    {
        Text = "▼",
        TextColor = LeroUi.WineDark,
        FontSize = 38,
        HorizontalOptions = LayoutOptions.Center,
        VerticalOptions = LayoutOptions.Start
    };
    private readonly Label _status = LeroUi.Body("Колесо выберет демонстрационную линию оправ.");
    private readonly Border _resultCard;
    private readonly Image _resultImage = new() { Aspect = Aspect.AspectFit, HeightRequest = 100 };
    private readonly Label _resultTitle = LeroUi.Title(string.Empty);
    private readonly Label _resultNote = new()
    {
        Text = "Демонстрационная локальная графика. Наличие и цена требуют подключения каталога.",
        TextColor = LeroUi.Muted,
        FontSize = 12,
        HorizontalTextAlignment = TextAlignment.Center
    };
    private readonly Button _spinButton;
    private readonly Button _backButton;
    private readonly Label _titleLabel = LeroUi.Title("Рулетка оправ");
    private bool _spinning;
    private int _spinGeneration;
    private double _lastWidth;
    private double _lastHeight;

    public RoulettePage()
    {
        _spinButton = LeroUi.PrimaryButton("Запустить рулетку", async (_, _) => await SpinAsync());
        _backButton = LeroUi.SecondaryButton("← Меню", async (_, _) => await ReturnHomeAsync());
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

        _lastWidth = width;
        _lastHeight = height;
        ConfigureSceneLayout(width, height);
    }

    private void ConfigureSceneLayout(double width, double height)
    {
        var landscape = width > height;
        var compactPortrait = !landscape && width < 500;
        _root.Padding = new Thickness(
            Math.Clamp(width * 0.045, 16, 68),
            compactPortrait ? 10 : Math.Clamp(height * 0.03, 16, 40));
        _root.RowSpacing = compactPortrait ? 8 : 14;
        _backButton.HeightRequest = compactPortrait ? 46 : 54;
        _titleLabel.FontSize = compactPortrait ? 28 : 32;
        _status.FontSize = compactPortrait ? 14 : 16;
        _scene.ColumnDefinitions.Clear();
        _scene.RowDefinitions.Clear();
        _scene.RowSpacing = compactPortrait ? 6 : 12;
        _scene.ColumnSpacing = 14;
        if (landscape)
        {
            _scene.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            _scene.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            _scene.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetColumn(_wheelStage, 0);
            Grid.SetRow(_wheelStage, 0);
            Grid.SetColumn(_resultCard, 1);
            Grid.SetRow(_resultCard, 0);
        }
        else
        {
            _scene.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            _scene.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            _scene.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetColumn(_wheelStage, 0);
            Grid.SetRow(_wheelStage, 0);
            Grid.SetColumn(_resultCard, 0);
            Grid.SetRow(_resultCard, 1);
        }

        var measuredSceneHeight = _scene.Height > 0 ? _scene.Height : height * 0.48;
        var wheelSize = compactPortrait
            ? Math.Clamp(Math.Min(width * 0.40, measuredSceneHeight * 0.42), 118, 145)
            : Math.Clamp(Math.Min(width * (landscape ? 0.34 : 0.62), measuredSceneHeight * (landscape ? 0.82 : 0.55)), 170, 500);
        _wheel.WidthRequest = wheelSize;
        _wheel.HeightRequest = wheelSize;
        _wheel.Margin = new Thickness(0, compactPortrait ? 18 : 24, 0, 0);
        _wheelStage.HeightRequest = wheelSize + (compactPortrait ? 24 : 32);
        _pointer.FontSize = compactPortrait ? 27 : 38;
        _resultCard.Margin = compactPortrait ? new Thickness(2) : new Thickness(12);
        _resultCard.Padding = compactPortrait ? new Thickness(12) : new Thickness(18);
        _resultImage.HeightRequest = compactPortrait ? 48 : 100;
        _resultTitle.FontSize = compactPortrait ? 18 : 24;
        _resultNote.FontSize = compactPortrait ? 10 : 12;
        _spinButton.HeightRequest = compactPortrait ? 50 : 54;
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
        header.Add(_backButton);
        var titles = new VerticalStackLayout { Spacing = 2 };
        titles.Add(LeroUi.Eyebrow("Игра 03"));
        titles.Add(_titleLabel);
        header.Add(titles, 1, 0);
        _root.Add(header);
        _status.HorizontalTextAlignment = TextAlignment.Center;
        _root.Add(_status, 0, 1);

        _wheelStage.HorizontalOptions = LayoutOptions.Center;
        _wheelStage.VerticalOptions = LayoutOptions.Center;
        _wheelStage.Add(_wheel);
        _wheelStage.Add(_pointer);
        _scene.Add(_wheelStage);
        _scene.Add(_resultCard, 0, 1);
        _root.Add(new ScrollView
        {
            Content = _scene,
            VerticalScrollBarVisibility = ScrollBarVisibility.Never
        }, 0, 2);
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
        content.Add(_resultNote);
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
        ConfigureSceneLayout(_lastWidth, _lastHeight);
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

    internal async void BeginCaptureSecondSpin()
    {
        await SpinAsync();
        await Task.Delay(300);
        await SpinAsync();
    }
#endif
}
