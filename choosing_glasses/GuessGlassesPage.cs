using Microsoft.Maui.Controls.Shapes;

namespace choosing_glasses;

public sealed class GuessGlassesPage : LeroPage
{
    private readonly Grid _root = new();
    private readonly Grid _boxesGrid = new();
    private readonly Grid _header = new()
    {
        ColumnDefinitions =
        {
            new ColumnDefinition(GridLength.Auto),
            new ColumnDefinition(GridLength.Star)
        },
        ColumnSpacing = 16
    };
    private readonly Label _statusLabel = LeroUi.Body("Сначала покажем очки. Затем следите за коробкой.");
    private readonly Button _startButton;
    private readonly Button _repeatButton;
    private readonly Button _backButton;
    private readonly Label _titleLabel = LeroUi.Title("Угадай, где очки");
    private readonly Dictionary<int, Border> _boxes = new();
    private readonly Dictionary<int, Image> _glasses = new();
    private readonly Dictionary<int, Border> _lids = new();
    private readonly Dictionary<int, Label> _brandLabels = new();
    private readonly int[] _boxAtPosition = [0, 1, 2];
    private CancellationTokenSource? _roundCts;
    private BoxRound? _round;
    private bool _awaitingAnswer;
    private bool _roundAnimating;
    private double _animationWidth;
    private double _animationHeight;
    private int _roundGeneration;
    private int _nextSwapIndex;

    public GuessGlassesPage()
    {
        _startButton = LeroUi.PrimaryButton("Начать раунд", async (_, _) => await StartRoundAsync());
        _repeatButton = LeroUi.SecondaryButton("Ещё раз", async (_, _) => await StartRoundAsync());
        _backButton = LeroUi.SecondaryButton("← Меню", async (_, _) => await ReturnHomeAsync());
        _repeatButton.IsVisible = false;
        BuildLayout();
    }

    protected override void OnDisappearing()
    {
        _roundGeneration++;
        _roundAnimating = false;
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

        if (_roundAnimating
            && (Math.Abs(width - _animationWidth) > 12 || Math.Abs(height - _animationHeight) > 12))
        {
            CancelAnimationForResize();
        }

        var compactLandscape = width > height && height < 460;
        var padding = Math.Clamp(width * 0.05, 18, 72);
        var verticalPadding = compactLandscape ? 6d : Math.Clamp(height * 0.035, 18, 44);
        _root.Padding = new Thickness(padding, verticalPadding);
        _root.RowSpacing = compactLandscape ? 6 : 18;
        _header.ColumnSpacing = compactLandscape ? 10 : 16;
        _backButton.HeightRequest = compactLandscape ? 42 : 54;
        _backButton.FontSize = compactLandscape ? 13 : 16;
        _titleLabel.FontSize = compactLandscape ? 27 : 32;
        _statusLabel.FontSize = compactLandscape ? 14 : 17;
        _boxesGrid.ColumnSpacing = compactLandscape ? 12 : 16;
        if (!_roundAnimating)
        {
            var reservedHeight = compactLandscape ? 150d : 250d;
            ApplyBoxMetrics(Math.Max(100d, height - reservedHeight));
        }
    }

    private void BuildLayout()
    {
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        _root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _root.RowSpacing = 18;

        _header.Add(_backButton);
        var titles = new VerticalStackLayout { Spacing = 2 };
        titles.Add(LeroUi.Eyebrow("Игра 01"));
        titles.Add(_titleLabel);
        _header.Add(titles, 1, 0);
        _root.Add(_header);

        _statusLabel.HorizontalTextAlignment = TextAlignment.Center;
        _statusLabel.FontSize = 17;
        _root.Add(_statusLabel, 0, 1);

        _boxesGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        _boxesGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        _boxesGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        _boxesGrid.ColumnSpacing = 16;
        _boxesGrid.VerticalOptions = LayoutOptions.Fill;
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
        var lid = new Border
        {
            HeightRequest = 18,
            Margin = new Thickness(-7, 0),
            BackgroundColor = LeroUi.WineDark,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 8 }
        };
        _lids[boxId] = lid;
        body.Add(lid);
        body.Add(glasses, 0, 1);
        var brandLabel = new Label
        {
            Text = "L E R O",
            TextColor = Colors.White,
            CharacterSpacing = 4,
            FontSize = 14,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center
        };
        _brandLabels[boxId] = brandLabel;
        body.Add(brandLabel, 0, 2);

        var box = new Border
        {
            BackgroundColor = LeroUi.Wine,
            Stroke = LeroUi.WineDark,
            StrokeThickness = 2,
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            Padding = 6,
            MinimumHeightRequest = 0,
            VerticalOptions = LayoutOptions.Center,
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
        var generation = ++_roundGeneration;
        _startButton.IsVisible = false;
        _repeatButton.IsVisible = false;
        _awaitingAnswer = false;
        ResetBoxes();
        await Task.Delay(32, token);
        var availableStageHeight = _boxesGrid.Height > 80d
            ? _boxesGrid.Height
            : Math.Max(100d, Height - (Width > Height && Height < 460d ? 150d : 250d));
        ApplyBoxMetrics(availableStageHeight);
        await Task.Delay(32, token);
        _round = BoxRoundEngine.Create(Random.Shared);
        _nextSwapIndex = 0;
        _roundAnimating = true;
        _animationWidth = Width;
        _animationHeight = Height;
        try
        {
            _statusLabel.Text = "Запомните коробку с очками";
            if (!await OpenLidAsync(_round.WinningBoxId, generation, token))
            {
                return;
            }
            await Task.Delay(1200, token);
            if (!await CloseLidAsync(_round.WinningBoxId, generation, token))
            {
                return;
            }
            _statusLabel.Text = "Следите внимательно…";

            for (var index = 0; index < _round.Swaps.Count; index++)
            {
                token.ThrowIfCancellationRequested();
                _nextSwapIndex = index;
                await AnimateSwapAsync(_round.Swaps[index], token);
                _nextSwapIndex = index + 1;
                await Task.Delay(170, token);
            }

            _statusLabel.Text = "Где очки? Нажмите на коробку";
            _awaitingAnswer = true;
            _roundAnimating = false;
            _header.IsVisible = true;
            _header.Opacity = 1d;
            _root.InvalidateMeasure();
        }
        catch (OperationCanceledException)
        {
            _roundAnimating = false;
            SnapBoxesToLogicalPositions();
        }
    }

#if DEBUG
    internal void BeginCaptureRound() => _ = StartRoundAsync();

    internal async void BeginCaptureExtreme()
    {
        try
        {
            _startButton.IsVisible = false;
            _repeatButton.IsVisible = false;
            ResetBoxes();
            _statusLabel.Text = "Безопасное разнесение коробок";
            await Task.Delay(32);
            ApplyBoxMetrics(Math.Max(80d, _boxesGrid.Height));
            await Task.Delay(32);

            var first = _boxes[_boxAtPosition[0]];
            var second = _boxes[_boxAtPosition[1]];
            var third = _boxes[_boxAtPosition[2]];
            var columnWidth = Math.Max(1d, (_boxesGrid.Width - _boxesGrid.ColumnSpacing * 2d) / 3d);
            var distance = columnWidth + _boxesGrid.ColumnSpacing;
            var plan = BoxMotionGeometry.CreateSafePlan(
                distance,
                first.Width,
                first.Height,
                second.Width,
                second.Height,
                third.Height,
                availableStageHeight: _boxesGrid.Height);
            await Task.WhenAll(
                first.TranslateTo(0d, -plan.VerticalOffset, 180, Easing.CubicInOut),
                second.TranslateTo(0d, plan.VerticalOffset, 180, Easing.CubicInOut));
            await Task.WhenAll(
                first.TranslateTo(distance / 2d, -plan.VerticalOffset, 180, Easing.CubicInOut),
                second.TranslateTo(-distance / 2d, plan.VerticalOffset, 180, Easing.CubicInOut));
        }
        catch (Exception exception)
        {
            _statusLabel.Text = $"Capture error: {exception.Message} stage={_boxesGrid.Width:F0}×{_boxesGrid.Height:F0} box={_boxes[0].Width:F0}×{_boxes[0].Height:F0}";
        }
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
        var thirdId = _boxAtPosition.First(id => id != firstId && id != secondId);
        var plan = BoxMotionGeometry.CreateSafePlan(
            distance,
            first.Width,
            first.Height,
            second.Width,
            second.Height,
            _boxes[thirdId].Height,
            availableStageHeight: _boxesGrid.Height);

        await Task.WhenAll(
            first.TranslateTo(0, -plan.VerticalOffset, 180, Easing.CubicInOut),
            second.TranslateTo(0, plan.VerticalOffset, 180, Easing.CubicInOut));
        if (token.IsCancellationRequested)
        {
            first.TranslationX = first.TranslationY = 0;
            second.TranslationX = second.TranslationY = 0;
        }
        token.ThrowIfCancellationRequested();
        await Task.WhenAll(
            first.TranslateTo(distance, -plan.VerticalOffset, 360, Easing.CubicInOut),
            second.TranslateTo(-distance, plan.VerticalOffset, 360, Easing.CubicInOut));
        if (token.IsCancellationRequested)
        {
            first.TranslationX = first.TranslationY = 0;
            second.TranslationX = second.TranslationY = 0;
        }
        token.ThrowIfCancellationRequested();
        await Task.WhenAll(
            first.TranslateTo(distance, 0, 180, Easing.CubicInOut),
            second.TranslateTo(-distance, 0, 180, Easing.CubicInOut));
        if (token.IsCancellationRequested)
        {
            first.TranslationX = first.TranslationY = 0;
            second.TranslationX = second.TranslationY = 0;
        }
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
        var winningBox = _boxes[_round.WinningBoxId];
        winningBox.Stroke = correct ? LeroUi.Success : Color.FromArgb("#D0923A");
        winningBox.StrokeThickness = 6;
        await OpenLidAsync(_round.WinningBoxId, _roundGeneration, _roundCts?.Token ?? CancellationToken.None);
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
            _lids[position].TranslationY = 0;
            _lids[position].RotationX = 0;
        }
    }

    private async Task<bool> OpenLidAsync(int boxId, int generation, CancellationToken token)
    {
        var lid = _lids[boxId];
        var lift = Math.Clamp(_boxes[boxId].Height * 0.12d, 6d, 16d);
        await Task.WhenAll(
            lid.TranslateTo(0, -lift, 220, Easing.CubicOut),
            lid.RotateXTo(-55, 220, Easing.CubicOut),
            _boxes[boxId].ScaleTo(1.04, 220, Easing.CubicOut));
        if (token.IsCancellationRequested || generation != _roundGeneration)
        {
            lid.TranslationY = 0;
            lid.RotationX = 0;
            _boxes[boxId].Scale = 1;
            return false;
        }

        _glasses[boxId].IsVisible = true;
        return true;
    }

    private async Task<bool> CloseLidAsync(int boxId, int generation, CancellationToken token)
    {
        if (token.IsCancellationRequested || generation != _roundGeneration)
        {
            return false;
        }

        _glasses[boxId].IsVisible = false;
        var lid = _lids[boxId];
        await Task.WhenAll(
            lid.TranslateTo(0, 0, 220, Easing.CubicIn),
            lid.RotateXTo(0, 220, Easing.CubicIn),
            _boxes[boxId].ScaleTo(1, 220, Easing.CubicIn));
        return !token.IsCancellationRequested && generation == _roundGeneration;
    }

    private void CancelAnimationForResize()
    {
        _roundCts?.Cancel();
        _roundCts?.Dispose();
        _roundCts = new CancellationTokenSource();
        _roundGeneration++;
        _roundAnimating = false;
        foreach (var box in _boxes.Values)
        {
            box.AbortAnimation("TranslationTo");
            box.TranslationX = 0;
            box.TranslationY = 0;
        }

        if (_round is null)
        {
            return;
        }

        var finalPositions = BoxRoundEngine.ApplyRemainingSwaps(_boxAtPosition, _round.Swaps, _nextSwapIndex);
        Array.Copy(finalPositions, _boxAtPosition, _boxAtPosition.Length);
        SnapBoxesToLogicalPositions();
        _awaitingAnswer = true;
        _statusLabel.Text = "Размер экрана изменился. Где очки?";
    }

    private void SnapBoxesToLogicalPositions()
    {
        for (var position = 0; position < _boxAtPosition.Length; position++)
        {
            var boxId = _boxAtPosition[position];
            var box = _boxes[boxId];
            Grid.SetColumn(box, position);
            box.TranslationX = box.TranslationY = 0;
        }
    }

    private void ApplyBoxMetrics(double availableStageHeight)
    {
        var stageWidth = _boxesGrid.Width > 0
            ? _boxesGrid.Width
            : Math.Max(1d, Width - _root.Padding.HorizontalThickness);
        var columnWidth = Math.Max(1d, (stageWidth - _boxesGrid.ColumnSpacing * 2d) / 3d);
        var preferredHeight = Math.Clamp(columnWidth * 1.02d, 48d, 260d);
        var boxHeight = BoxMotionGeometry.FitBoxHeight(availableStageHeight, preferredHeight);

        foreach (var pair in _boxes)
        {
            var boxId = pair.Key;
            var box = pair.Value;
            box.MinimumHeightRequest = 0;
            box.HeightRequest = boxHeight;
            box.Padding = Math.Clamp(boxHeight * 0.07d, 3d, 14d);
            _lids[boxId].HeightRequest = Math.Clamp(boxHeight * 0.11d, 6d, 18d);
            _lids[boxId].Margin = new Thickness(-Math.Clamp(boxHeight * 0.04d, 2d, 7d), 0d);
            _glasses[boxId].HeightRequest = Math.Clamp(boxHeight * 0.38d, 22d, 64d);
            _brandLabels[boxId].FontSize = Math.Clamp(boxHeight * 0.10d, 8d, 14d);
            _brandLabels[boxId].CharacterSpacing = boxHeight < 75d ? 2d : 4d;
        }
    }

}
