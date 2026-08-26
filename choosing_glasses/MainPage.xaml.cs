using CommunityToolkit.Maui.Core;
using Microsoft.Maui.Graphics;
using SkiaSharp;

namespace choosing_glasses;

public partial class MainPage : ContentPage
{
    private const int PositioningDelayMilliseconds = 2500;
    private const int CaptureTimeoutMilliseconds = 20000;
    private readonly GlassesRecommendationService _recommendationService = new();
    private readonly FaceGuideDrawable _guideDrawable = new();
    private bool _isProcessing;
    private double _lastLayoutScale;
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

        // Keeps the same proportions whether Android exposes 1080x1920 pixels or density-independent units.
        var scale = Math.Clamp(Math.Min(width / 390d, height / 844d), 1d, 1.8d);
        if (Math.Abs(scale - _lastLayoutScale) < 0.01d)
        {
            return;
        }

        _lastLayoutScale = scale;
        ApplyLayoutScale(scale);
    }

    private void ApplyLayoutScale(double scale)
    {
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
            HintLabel.Text = "Смотрите в камеру справа от экрана";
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
            var photoBytes = NormalizeCapturedPhoto(memory.ToArray());
            var validation = await _recommendationService.ValidatePhotoAsync(photoBytes);

            if (!validation.IsValid)
            {
                HintLabel.Text = "Смотрите в камеру справа от экрана";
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

    private static byte[] NormalizeCapturedPhoto(byte[] sourceBytes)
    {
        using var encodedStream = new SKMemoryStream(sourceBytes);
        using var codec = SKCodec.Create(encodedStream) ?? throw new InvalidOperationException("Не удалось прочитать фото.");
        using var source = SKBitmap.Decode(codec) ?? throw new InvalidOperationException("Не удалось обработать фото.");
        using var oriented = ApplyEncodedOrientation(source, codec.EncodedOrigin);
        using var flipped = new SKBitmap(oriented.Width, oriented.Height, oriented.ColorType, oriented.AlphaType);
        using var canvas = new SKCanvas(flipped);
        canvas.Translate(oriented.Width, 0);
        canvas.Scale(-1, 1);
        canvas.DrawBitmap(oriented, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
        canvas.Flush();
        using var image = SKImage.FromBitmap(flipped);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 92);
        return data.ToArray();
    }

    private static SKBitmap ApplyEncodedOrientation(SKBitmap source, SKEncodedOrigin origin)
    {
        var swapsDimensions = origin is SKEncodedOrigin.LeftTop
            or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom
            or SKEncodedOrigin.LeftBottom;
        var oriented = new SKBitmap(
            swapsDimensions ? source.Height : source.Width,
            swapsDimensions ? source.Width : source.Height,
            source.ColorType,
            source.AlphaType);

        using var canvas = new SKCanvas(oriented);
        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Translate(source.Width, 0);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.Translate(source.Width, source.Height);
                canvas.RotateDegrees(180);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Translate(0, source.Height);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.Translate(0, source.Width);
                canvas.RotateDegrees(-90);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(source.Height, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.Translate(source.Height, 0);
                canvas.RotateDegrees(90);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, source.Width);
                canvas.RotateDegrees(-90);
                break;
        }

        canvas.DrawBitmap(source, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
        canvas.Flush();
        return oriented;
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
        // Keep a small margin around the face while letting it occupy most of the guide.
        var ovalWidth = MathF.Min(width * 0.30f, height * 0.37f / 1.34f);
        var ovalHeight = ovalWidth * 1.34f;
        var ovalX = Math.Clamp(
            (width - ovalWidth) / 2f,
            24f,
            width - ovalWidth - 24f);
        // The D-01 camera is above/right of the portrait screen: raise the guide by
        // exactly 10% of its height while keeping it horizontally centered.
        var ovalY = Math.Max(16f, (height - ovalHeight) / 2f - ovalHeight * 0.10f);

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
