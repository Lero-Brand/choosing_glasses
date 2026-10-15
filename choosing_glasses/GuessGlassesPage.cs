using Microsoft.Maui.Controls.Shapes;

namespace choosing_glasses;

public sealed class GuessGlassesPage : LeroPage
{
    private readonly Grid _root = new();
    private readonly Grid _boxesGrid = new();
    private readonly Label _statusLabel = LeroUi.Body("Сначала покажем очки. Затем следите за коробкой.");
    private readonly Button _startButton;
    private readonly Button _repeatButton;
    private readonly Dictionary<int, Border> _boxes = new();
    private readonly Dictionary<int, Image> _glasses = new();
    private readonly int[] _boxAtPosition = [0, 1, 2];
    private CancellationTokenSource? _roundCts;
    private BoxRound? _round;
    private bool _awaitingAnswer;

    public GuessGlassesPage()
    {
        _startButton = LeroUi.PrimaryButton("Начать раунд", async (_, _) => await StartRoundAsync());
        _repeatButton = LeroUi.SecondaryButton("Ещё раз", async (_, _) => await StartRoundAsync());
        _repeatButton.IsVisible = false;
        BuildLayout();
    }

    protected override void OnDisappearing()
    {
        _roundCts?.Cancel();
        _roundCts?.Dispose();
        _roundCts = null;
        base.OnDisappearing();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var padding = Math.Clamp(width * 0.05, 18, 72);
        _root.Padding = new Thickness(padding, Math.Clamp(height * 0.035, 18, 44));
        var boxHeight = Math.Clamp(Math.Min(width / 3.5, height * 0.28), 125, 260);
        foreach (var box in _boxes.Values)
        {
            box.HeightRequest = boxHeight;
        }
    }

    private void BuildLayout()
    {
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowSpacing = 18;

        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 16 };
        header.Add(LeroUi.SecondaryButton("← Меню", async (_, _) => await ReturnHomeAsync()));
        var titles = new VerticalStackLayout { Spacing = 2 };
        titles.Add(LeroUi.Eyebrow("Игра 01"));
        titles.Add(LeroUi.Title("Угадай, где очки"));
        header.Add(titles, 1, 0);
        _root.Add(header);

        _statusLabel.HorizontalTextAlignment = TextAlignment.Center;
        _statusLabel.FontSize = 17;
        _root.Add(_statusLabel, 0, 1);

        _boxesGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        _boxesGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        _boxesGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        _boxesGrid.ColumnSpacing = 16;
        _boxesGrid.VerticalOptions = LayoutOptions.Center;
        for (var boxId = 0; boxId < 3; boxId++)
        {
            var box = CreateBox(boxId);
            _boxes[boxId] = box;
            _boxesGrid.Add(box, boxId, 0);
        }
        _root.Add(_boxesGrid, 0, 2);

        var actions = new HorizontalStackLayout { HorizontalOptions = LayoutOptions.Center, Spacing = 12 };
        actions.Add(_startButton);
        actions.Add(_repeatButton);
        _root.Add(actions, 0, 3);
        Content = _root;
    }

    private Border CreateBox(int boxId)
    {
        var glasses = new Image
        {
            Source = ImageSource.FromFile(LeroCatalog.OfflineFrames[boxId].Image),
            Aspect = Aspect.AspectFit,
            HeightRequest = 64,
            IsVisible = false
        };
        _glasses[boxId] = glasses;
        var body = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };
        body.Add(new Border
        {
            HeightRequest = 18,
            Margin = new Thickness(-7, 0),
            BackgroundColor = LeroUi.WineDark,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 8 }
        });
        body.Add(glasses, 0, 1);
        body.Add(new Label
        {
            Text = "L E R O",
            TextColor = Colors.White,
            CharacterSpacing = 4,
            FontSize = 14,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center
        }, 0, 2);

        var box = new Border
        {
            BackgroundColor = LeroUi.Wine,
            Stroke = LeroUi.WineDark,
            StrokeThickness = 2,
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            Padding = 16,
            MinimumHeightRequest = 130,
            Content = body
        };
        var tap = new TapGestureRecognizer { CommandParameter = boxId };
        tap.Tapped += OnBoxTapped;
        box.GestureRecognizers.Add(tap);
        return box;
    }

    private async Task StartRoundAsync()
    {
        RegisterInteraction();
        _roundCts?.Cancel();
        _roundCts?.Dispose();
        _roundCts = new CancellationTokenSource();
        var token = _roundCts.Token;
        _startButton.IsVisible = false;
        _repeatButton.IsVisible = false;
        _awaitingAnswer = false;
        ResetBoxes();
        _round = BoxRoundEngine.Create(Random.Shared);
        var winningBox = _boxes[_round.WinningBoxId];

        try
        {
            _statusLabel.Text = "Запомните коробку с очками";
            _glasses[_round.WinningBoxId].IsVisible = true;
            await winningBox.ScaleTo(1.05, 250, Easing.CubicOut);
            await Task.Delay(1200, token);
            await winningBox.ScaleTo(1, 250, Easing.CubicIn);
            _glasses[_round.WinningBoxId].IsVisible = false;
            _statusLabel.Text = "Следите внимательно…";

            foreach (var swap in _round.Swaps)
            {
                token.ThrowIfCancellationRequested();
                await AnimateSwapAsync(swap, token);
                await Task.Delay(170, token);
            }

            _statusLabel.Text = "Где очки? Нажмите на коробку";
            _awaitingAnswer = true;
        }
        catch (OperationCanceledException)
        {
        }
    }

#if DEBUG
    internal void PrepareCapturePreview()
    {
        _startButton.IsVisible = false;
        _repeatButton.IsVisible = false;
        ResetBoxes();
        _statusLabel.Text = "Запомните коробку с очками";
        _glasses[0].IsVisible = true;
    }
#endif

    private async Task AnimateSwapAsync(BoxSwap swap, CancellationToken token)
    {
        var firstId = _boxAtPosition[swap.LeftPosition];
        var secondId = _boxAtPosition[swap.RightPosition];
        var first = _boxes[firstId];
        var second = _boxes[secondId];
        var columnWidth = Math.Max(1, (_boxesGrid.Width - _boxesGrid.ColumnSpacing * 2) / 3d);
        var distance = (swap.RightPosition - swap.LeftPosition) * (columnWidth + _boxesGrid.ColumnSpacing);
        await Task.WhenAll(
            first.TranslateTo(distance, -26, 430, Easing.CubicInOut),
            second.TranslateTo(-distance, 26, 430, Easing.CubicInOut));
        token.ThrowIfCancellationRequested();
        Grid.SetColumn(first, swap.RightPosition);
        Grid.SetColumn(second, swap.LeftPosition);
        first.TranslationX = first.TranslationY = 0;
        second.TranslationX = second.TranslationY = 0;
        (_boxAtPosition[swap.LeftPosition], _boxAtPosition[swap.RightPosition]) =
            (_boxAtPosition[swap.RightPosition], _boxAtPosition[swap.LeftPosition]);
    }

    private async void OnBoxTapped(object? sender, TappedEventArgs e)
    {
        if (!_awaitingAnswer || _round is null || e.Parameter is not int boxId)
        {
            return;
        }

        RegisterInteraction();
        _awaitingAnswer = false;
        var selectedPosition = Array.IndexOf(_boxAtPosition, boxId);
        var correct = selectedPosition == _round.FinalWinningPosition;
        _glasses[_round.WinningBoxId].IsVisible = true;
        var winningBox = _boxes[_round.WinningBoxId];
        winningBox.Stroke = correct ? LeroUi.Success : Color.FromArgb("#D0923A");
        winningBox.StrokeThickness = 6;
        await winningBox.ScaleTo(1.07, 230, Easing.CubicOut);
        await winningBox.ScaleTo(1, 230, Easing.CubicIn);
        _statusLabel.Text = correct ? "Верно — вы не потеряли оправу из виду" : "Очки были здесь. Попробуйте ещё один раунд";
        _repeatButton.IsVisible = true;
    }

    private void ResetBoxes()
    {
        for (var position = 0; position < 3; position++)
        {
            _boxAtPosition[position] = position;
            var box = _boxes[position];
            Grid.SetColumn(box, position);
            box.TranslationX = box.TranslationY = 0;
            box.Scale = 1;
            box.Stroke = LeroUi.WineDark;
            box.StrokeThickness = 2;
            _glasses[position].IsVisible = false;
        }
    }
}
