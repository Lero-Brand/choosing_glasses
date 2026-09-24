using CommunityToolkit.Maui.Core;
using Microsoft.Maui.Graphics;

namespace choosing_glasses;

public partial class MainPage : ContentPage
{
    private const int PositioningDelayMilliseconds = 2500;
    private const int CaptureTimeoutMilliseconds = 20000;
    private readonly GlassesRecommendationService _recommendationService = new();
    private readonly FaceGuideDrawable _guideDrawable = new();
    private bool _isProcessing;
    private double _lastLayoutWidth;
    private double _lastLayoutHeight;
    private GlassesCategory _selectedCategory = GlassesCategory.Sun;

    public MainPage()
    {
        InitializeComponent();
        GuideView.Drawable = _guideDrawable;
        CameraBorder.SizeChanged += OnCameraViewportSizeChanged;
        CameraPreview.HandlerChanged += OnCameraHandlerChanged;
        UpdateCategorySelection();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        if (width <= 0 || height <= 0)
        {
            return;
        }

        if (Math.Abs(width - _lastLayoutWidth) < 1d
            && Math.Abs(height - _lastLayoutHeight) < 1d)
        {
            return;
        }

        _lastLayoutWidth = width;
        _lastLayoutHeight = height;
        ApplyLayoutScale(width, height);
    }

    private void ApplyLayoutScale(double width, double height)
    {
        if (height > width && width >= 700)
        {
            var tabletScale = Math.Clamp(width / 1040d, 0.92d, 1.10d);
            var sideInset = Math.Clamp(width * 0.052d, 44d, 72d);

            RootGrid.RowSpacing = 14 * tabletScale;
            HeaderBorder.Padding = new Thickness(20 * tabletScale, 12 * tabletScale);
            LogoBorder.WidthRequest = 54 * tabletScale;
            LogoBorder.HeightRequest = 54 * tabletScale;
            TitleLabel.FontSize = 24 * tabletScale;
            SubtitleLabel.FontSize = 15 * tabletScale;
            HintLabel.FontSize = 18 * tabletScale;

            CameraBorder.Margin = new Thickness(sideInset, 0);
            CameraBorder.MinimumHeightRequest = Math.Clamp(height * 0.43d, 620d, 820d);

            CategoryStack.Margin = new Thickness(sideInset, 24 * tabletScale, sideInset, 0);
            CategoryStack.Spacing = 14 * tabletScale;
            SunOptionBorder.Padding = 18 * tabletScale;
            OpticalOptionBorder.Padding = 18 * tabletScale;
            SunIconBorder.WidthRequest = 66 * tabletScale;
            SunIconBorder.HeightRequest = 66 * tabletScale;
            OpticalIconBorder.WidthRequest = 66 * tabletScale;
            OpticalIconBorder.HeightRequest = 66 * tabletScale;
            SunLabel.FontSize = 20 * tabletScale;
            OpticalLabel.FontSize = 20 * tabletScale;
            SunRadioGrid.WidthRequest = 30 * tabletScale;
            SunRadioGrid.HeightRequest = 30 * tabletScale;
            OpticalRadioGrid.WidthRequest = 30 * tabletScale;
            OpticalRadioGrid.HeightRequest = 30 * tabletScale;
            SunRadioDot.WidthRequest = 12 * tabletScale;
            SunRadioDot.HeightRequest = 12 * tabletScale;
            OpticalRadioDot.WidthRequest = 12 * tabletScale;
            OpticalRadioDot.HeightRequest = 12 * tabletScale;

            ActionGrid.Margin = new Thickness(sideInset, 0, sideInset, 20 * tabletScale);
            AnalyzeButton.HeightRequest = 68 * tabletScale;
            AnalyzeButton.FontSize = 24 * tabletScale;
            AnalyzeButton.CornerRadius = (int)Math.Round(22 * tabletScale);
            BusyIndicator.WidthRequest = 36 * tabletScale;
            BusyIndicator.HeightRequest = 36 * tabletScale;
            return;
        }

        // Keep the compact layout on phones and small screens.
        var scale = Math.Clamp(Math.Min(width / 390d, height / 844d), 1d, 1.8d);
        RootGrid.RowSpacing = 10 * scale;
        HeaderBorder.Padding = new Thickness(16 * scale, 10 * scale);
        LogoBorder.WidthRequest = 42 * scale;
        LogoBorder.HeightRequest = 42 * scale;
        TitleLabel.FontSize = 18 * scale;
        SubtitleLabel.FontSize = 12 * scale;
        HintLabel.FontSize = 12 * scale;

        CameraBorder.Margin = new Thickness(14 * scale, 0);
        CameraBorder.MinimumHeightRequest = 340 * scale;

        CategoryStack.Margin = new Thickness(14 * scale, 24 * scale, 14 * scale, 0);
        CategoryStack.Spacing = 10 * scale;
        SunOptionBorder.Padding = 12 * scale;
        OpticalOptionBorder.Padding = 12 * scale;
        SunIconBorder.WidthRequest = 52 * scale;
        SunIconBorder.HeightRequest = 52 * scale;
        OpticalIconBorder.WidthRequest = 52 * scale;
        OpticalIconBorder.HeightRequest = 52 * scale;
        SunLabel.FontSize = 15 * scale;
        OpticalLabel.FontSize = 15 * scale;
        SunRadioGrid.WidthRequest = 24 * scale;
        SunRadioGrid.HeightRequest = 24 * scale;
        OpticalRadioGrid.WidthRequest = 24 * scale;
        OpticalRadioGrid.HeightRequest = 24 * scale;
        SunRadioDot.WidthRequest = 10 * scale;
        SunRadioDot.HeightRequest = 10 * scale;
        OpticalRadioDot.WidthRequest = 10 * scale;
        OpticalRadioDot.HeightRequest = 10 * scale;

        ActionGrid.Margin = new Thickness(14 * scale, 0, 14 * scale, 16 * scale);
        AnalyzeButton.HeightRequest = 54 * scale;
        AnalyzeButton.FontSize = 20 * scale;
        AnalyzeButton.CornerRadius = (int)Math.Round(18 * scale);
        BusyIndicator.WidthRequest = 30 * scale;
        BusyIndicator.HeightRequest = 30 * scale;
    }

    private void OnCameraViewportSizeChanged(object? sender, EventArgs e)
    {
        if (CameraBorder.Width <= 0 || CameraBorder.Height <= 0)
        {
            return;
        }

        var guideBounds = _guideDrawable.GetGuideBounds((float)CameraBorder.Width, (float)CameraBorder.Height);
        ScanLine.WidthRequest = guideBounds.Width;
        ScanLine.TranslationX = guideBounds.Center.X - (float)CameraBorder.Width / 2f;
        ScanLine.TranslationY = guideBounds.Center.Y - (float)CameraBorder.Height / 2f;
        GuideView.Invalidate();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await StartCameraAsync();
    }

    protected override void OnDisappearing()
    {
        try
        {
            CameraPreview.StopCameraPreview();
        }
        catch
        {
        }

        base.OnDisappearing();
    }

    private async Task StartCameraAsync()
    {
        try
        {
            await EnsureCameraPermissionAsync();

            var cameras = await CameraPreview.GetAvailableCameras(CancellationToken.None);
            CameraPreview.SelectedCamera = cameras.FirstOrDefault(camera => camera.Position == CameraPosition.Front)
                                           ?? cameras.FirstOrDefault();

            if (CameraPreview.SelectedCamera is null)
            {
                throw new InvalidOperationException("Камера не найдена на устройстве.");
            }

            // 1080p is detailed enough for face detection without the long 8 MP capture latency
            // seen on the D-01 front camera.
            var preferredResolution = CameraPreview.SelectedCamera.SupportedResolutions
                .Where(size => size.Width >= 1280 && size.Height >= 720)
                .OrderBy(size => Math.Abs(size.Width * size.Height - 1920d * 1080d))
                .FirstOrDefault();
            if (preferredResolution.Width > 0 && preferredResolution.Height > 0)
            {
                CameraPreview.ImageCaptureResolution = preferredResolution;
            }

            await CameraPreview.StartCameraPreview(CancellationToken.None);
            ConfigureCameraPreviewScaling();
            CameraPreview.IsVisible = true;
            PlaceholderLayer.IsVisible = false;
            HintLabel.Text = "Смотрите прямо в камеру";
        }
        catch (Exception ex)
        {
            CameraPreview.IsVisible = false;
            PlaceholderLayer.IsVisible = true;
            PlaceholderLabel.Text = ex.Message;
            HintLabel.Text = "Камера недоступна";
        }
    }

    private void OnSunCategoryTapped(object? sender, TappedEventArgs e)
    {
        _selectedCategory = GlassesCategory.Sun;
        UpdateCategorySelection();
    }

    private void OnOpticalCategoryTapped(object? sender, TappedEventArgs e)
    {
        _selectedCategory = GlassesCategory.Optical;
        UpdateCategorySelection();
    }

    private async void OnAnalyzeClicked(object? sender, EventArgs e)
    {
        if (_isProcessing)
        {
            return;
        }

        if (!CameraPreview.IsVisible)
        {
            await DisplayAlert("Камера недоступна", "Нужно разрешить доступ к камере.", "OK");
            return;
        }

        try
        {
            SetBusy(true);
            HintLabel.Text = "Примите положение и не двигайтесь";

            // Calling StartCameraPreview again asks CameraX to focus and meter at the center.
            // The one-second pause then lets the slower D-01 sensor settle before capture.
            await CameraPreview.StartCameraPreview(CancellationToken.None);
            await Task.Delay(PositioningDelayMilliseconds);

            HintLabel.Text = "Фиксируем кадр";
            ScanLine.IsVisible = true;

            using var captureCts = new CancellationTokenSource(CaptureTimeoutMilliseconds);
            await using var media = await CameraPreview.CaptureImage(captureCts.Token);
            using var memory = new MemoryStream();
            await media.CopyToAsync(memory, captureCts.Token);
            var photoBytes = memory.ToArray();
            var validation = await _recommendationService.ValidatePhotoAsync(photoBytes);

            if (!validation.IsValid)
            {
                HintLabel.Text = "Смотрите прямо в камеру";
                await DisplayAlert("Плохой кадр", validation.ErrorMessage ?? "Не удалось распознать лицо.", "OK");
                return;
            }

            await Navigation.PushAsync(new AudienceSelectionPage(photoBytes, _selectedCategory));
        }
        catch (OperationCanceledException)
        {
            HintLabel.Text = "Сделайте фото ещё раз";
            await DisplayAlert(
                "Перефотографируйте",
                "Камера планшета не успела передать кадр. Не двигайтесь после нажатия и попробуйте ещё раз.",
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlert("Ошибка съёмки", ex.Message, "OK");
        }
        finally
        {
            ScanLine.IsVisible = false;
            SetBusy(false);
        }
    }

    private void OnCameraHandlerChanged(object? sender, EventArgs e)
    {
        ConfigureCameraPreviewScaling();
    }

    private void ConfigureCameraPreviewScaling()
    {
#if ANDROID
        if (CameraPreview.Handler?.PlatformView is AndroidX.Camera.View.PreviewView previewView)
        {
            previewView.SetScaleType(AndroidX.Camera.View.PreviewView.ScaleType.FillCenter!);
        }
#endif
    }

    private void UpdateCategorySelection()
    {
        ApplySelection(SunOptionBorder, SunRadio, SunRadioDot, _selectedCategory == GlassesCategory.Sun);
        ApplySelection(OpticalOptionBorder, OpticalRadio, OpticalRadioDot, _selectedCategory == GlassesCategory.Optical);
    }

    private static void ApplySelection(Border optionBorder, Border radioBorder, Border radioDot, bool isSelected)
    {
        optionBorder.Stroke = Color.FromArgb(isSelected ? "#5B64FF" : "#E1E6F2");
        radioBorder.Stroke = Color.FromArgb(isSelected ? "#5B64FF" : "#C9D0E2");
        radioDot.IsVisible = isSelected;
    }

    private void SetBusy(bool isBusy)
    {
        _isProcessing = isBusy;
        AnalyzeButton.IsEnabled = !isBusy;
        SunOptionBorder.InputTransparent = isBusy;
        OpticalOptionBorder.InputTransparent = isBusy;
        BusyIndicator.IsVisible = isBusy;
        BusyIndicator.IsRunning = isBusy;
    }

    private static async Task EnsureCameraPermissionAsync()
    {
        var status = await Permissions.CheckStatusAsync<Permissions.Camera>();
        if (status != PermissionStatus.Granted)
        {
            status = await Permissions.RequestAsync<Permissions.Camera>();
        }

        if (status != PermissionStatus.Granted)
        {
            throw new PermissionException("Доступ к камере не выдан.");
        }
    }
}

internal sealed class FaceGuideDrawable : IDrawable
{
    public RectF GetGuideBounds(float width, float height)
    {
        const float ratio = 1.28f;
        var ovalWidth = MathF.Min(width * 0.56f, height * 0.82f / ratio);
        var ovalHeight = ovalWidth * ratio;
        var ovalX = (width - ovalWidth) / 2f;
        var ovalY = Math.Clamp(
            height * 0.47f - ovalHeight / 2f,
            16f,
            height - ovalHeight - 16f);

        return new RectF(ovalX, ovalY, ovalWidth, ovalHeight);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.StrokeColor = Color.FromArgb("#E6FFFFFF");
        canvas.StrokeSize = Math.Clamp(dirtyRect.Width * 0.004f, 2.2f, 4f);
        canvas.StrokeDashPattern = [10, 7];

        var bounds = GetGuideBounds(dirtyRect.Width, dirtyRect.Height);
        canvas.DrawEllipse(bounds.X, bounds.Y, bounds.Width, bounds.Height);
    }
}
