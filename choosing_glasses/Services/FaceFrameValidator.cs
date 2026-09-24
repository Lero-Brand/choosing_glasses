using SkiaSharp;
#if ANDROID
using Android.Graphics;
using Android.Media;
#endif

namespace choosing_glasses.Services;

public sealed class FaceFrameValidator
{
    public FaceFrameValidationResult ValidateFrame(
        byte[] frameData,
        int width,
        int height,
        FaceValidationConfig? config = null)
    {
        config ??= new FaceValidationConfig();

#if ANDROID
        using var decodedBitmap = BitmapFactory.DecodeByteArray(frameData, 0, frameData.Length);
        if (decodedBitmap is null)
        {
            return FaceFrameValidationResult.Rejected("Не удалось прочитать кадр.");
        }

        using var bitmap = ConvertToRgb565(decodedBitmap);
        Bitmap? resizedBitmap = null;
        var detectorBitmap = bitmap;
        var longestSide = Math.Max(bitmap.Width, bitmap.Height);
        // Keep more eye detail when the customer stands slightly farther from the
        // low-quality D-01 camera. This affects detection only, not the UI preview.
        if (longestSide > 1280)
        {
            var resizeScale = 1280.0 / longestSide;
            resizedBitmap = Bitmap.CreateScaledBitmap(
                bitmap,
                Math.Max(1, (int)Math.Round(bitmap.Width * resizeScale)),
                Math.Max(1, (int)Math.Round(bitmap.Height * resizeScale)),
                true);
            detectorBitmap = resizedBitmap;
        }

        using (resizedBitmap)
        {
        var detector = new FaceDetector(detectorBitmap.Width, detectorBitmap.Height, 1);
        var faces = new FaceDetector.Face[1];
        if (detector.FindFaces(detectorBitmap, faces) <= 0 || faces[0] is null)
        {
            return FaceFrameValidationResult.Rejected("Лицо не найдено.");
        }

        var face = faces[0];
        if (face.Confidence() < config.MinConfidence)
        {
            return FaceFrameValidationResult.Rejected("Лицо распознано неуверенно.");
        }

        var midpoint = new Android.Graphics.PointF();
        face.GetMidPoint(midpoint);
        var eyeDistance = face.EyesDistance();
        if (eyeDistance <= 0)
        {
            return FaceFrameValidationResult.Rejected("Не удалось определить положение лица.");
        }

        // Honor Pad X9b Max is used upright and close to the customer.  The old
        // D-01 estimate was deliberately narrow, which clipped cheeks and chin
        // before the face reached the wider portrait guide.  Estimate the full
        // face here so validation uses the same visual footprint as that guide.
        var faceWidth = eyeDistance * (float)config.FaceWidthFromEyeDistance;
        var faceHeight = eyeDistance * (float)config.FaceHeightFromEyeDistance;
        var faceCenterX = midpoint.X;
        var faceCenterY = midpoint.Y + eyeDistance * (float)config.FaceCenterYOffsetFromEyes;
        var detectorFaceRect = new FaceRect(
            faceCenterX - faceWidth / 2,
            faceCenterY - faceHeight / 2,
            faceWidth,
            faceHeight);

        var scaleX = bitmap.Width / (double)detectorBitmap.Width;
        var scaleY = bitmap.Height / (double)detectorBitmap.Height;
        var faceRect = new FaceRect(
            detectorFaceRect.Left * scaleX,
            detectorFaceRect.Top * scaleY,
            detectorFaceRect.Width * scaleX,
            detectorFaceRect.Height * scaleY);

        var frameWidth = width > 0 ? width : bitmap.Width;
        var frameHeight = height > 0 ? height : bitmap.Height;
        var sizeResult = ValidateSize(faceRect, frameWidth, frameHeight, config);
        if (sizeResult is not null)
        {
            return FaceFrameValidationResult.Rejected(sizeResult);
        }

        var centerResult = ValidateCenter(faceRect, frameWidth, frameHeight, config);
        if (centerResult is not null)
        {
            return FaceFrameValidationResult.Rejected(centerResult);
        }

        using var image = SKBitmap.Decode(frameData);
        if (image is null)
        {
            return FaceFrameValidationResult.Rejected("Не удалось обработать изображение.");
        }

        var qualityResult = ValidateImageQuality(image, faceRect, bitmap.Width, bitmap.Height, config);
        return qualityResult is null
            ? FaceFrameValidationResult.Accepted(faceRect)
            : FaceFrameValidationResult.Rejected(qualityResult);
        }
#else
        return FaceFrameValidationResult.Unsupported("На этой платформе нет встроенного детектора лица.");
#endif
    }

#if ANDROID
    private static Bitmap ConvertToRgb565(Bitmap source)
    {
        var target = Bitmap.CreateBitmap(source.Width, source.Height, Bitmap.Config.Rgb565!);
        using var canvas = new Canvas(target);
        canvas.DrawBitmap(source, 0, 0, null);
        return target;
    }
#endif

    public FaceFrameValidationResult ValidateFrame(
        byte[] frameData,
        FaceValidationConfig? config = null)
    {
        using var image = SKBitmap.Decode(frameData);
        return image is null
            ? FaceFrameValidationResult.Rejected("Не удалось обработать изображение.")
            : ValidateFrame(frameData, image.Width, image.Height, config);
    }

    public Task<FaceFrameValidationResult> ValidateFrameAsync(
        byte[] frameData,
        int width,
        int height,
        FaceValidationConfig? config = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(ValidateFrame(frameData, width, height, config));
    }

    private static string? ValidateSize(
        FaceRect faceRect,
        int frameWidth,
        int frameHeight,
        FaceValidationConfig config)
    {
        if (faceRect.Width <= 0 || faceRect.Height <= 0)
        {
            return "Не удалось определить границы лица.";
        }

        var faceRatio = faceRect.Width * faceRect.Height / (double)(frameWidth * frameHeight);
        if (faceRatio < config.FaceRatioMin || faceRatio > config.FaceRatioMax)
        {
            return "Лицо слишком маленькое или слишком крупное.";
        }

        // A close portrait can naturally leave a small margin outside the estimated
        // rectangle without cutting off the actual face.
        var horizontalTolerance = frameWidth * config.EdgeToleranceRatio;
        var verticalTolerance = frameHeight * config.EdgeToleranceRatio;
        if (faceRect.Left < -horizontalTolerance || faceRect.Top < -verticalTolerance
            || faceRect.Right > frameWidth + horizontalTolerance
            || faceRect.Bottom > frameHeight + verticalTolerance)
        {
            return "Лицо видно не полностью.";
        }

        return null;
    }

    private static string? ValidateCenter(
        FaceRect faceRect,
        int frameWidth,
        int frameHeight,
        FaceValidationConfig config)
    {
        var faceCx = faceRect.CenterX;
        var faceCy = faceRect.CenterY;
        var frameCx = frameWidth / 2.0;
        // The portrait guide is nearly centred instead of being raised for the
        // D-01's side camera.  Keeping this value in the config lets the capture
        // screen and validator use the same geometry.
        var frameCy = frameHeight * config.GuideCenterYRatio;
        var dx = Math.Abs(faceCx - frameCx) / (frameWidth / 2.0);
        var dy = Math.Abs(faceCy - frameCy) / (frameHeight / 2.0);

        return dx > config.CenterDxMax || dy > config.CenterDyMax
            ? "Лицо находится вне центральной зоны."
            : null;
    }

    private static string? ValidateImageQuality(
        SKBitmap image,
        FaceRect faceRect,
        int detectorWidth,
        int detectorHeight,
        FaceValidationConfig config)
    {
        var scaleX = image.Width / (double)detectorWidth;
        var scaleY = image.Height / (double)detectorHeight;
        var left = Math.Clamp((int)Math.Round(faceRect.Left * scaleX), 0, image.Width - 1);
        var top = Math.Clamp((int)Math.Round(faceRect.Top * scaleY), 0, image.Height - 1);
        var right = Math.Clamp((int)Math.Round(faceRect.Right * scaleX), left + 1, image.Width);
        var bottom = Math.Clamp((int)Math.Round(faceRect.Bottom * scaleY), top + 1, image.Height);

        var cropLeft = left + (right - left) * 15 / 100;
        var cropTop = top + (bottom - top) * 15 / 100;
        var cropRight = right - (right - left) * 15 / 100;
        var cropBottom = bottom - (bottom - top) * 15 / 100;

        var brightness = 0d;
        var brightnessSquared = 0d;
        var pixels = 0;
        var laplacianTotal = 0d;
        var laplacianSquared = 0d;

        for (var y = Math.Max(cropTop, 1); y < Math.Min(cropBottom, image.Height - 1); y++)
        {
            for (var x = Math.Max(cropLeft, 1); x < Math.Min(cropRight, image.Width - 1); x++)
            {
                var current = Luma(image.GetPixel(x, y));
                var leftLuma = Luma(image.GetPixel(x - 1, y));
                var rightLuma = Luma(image.GetPixel(x + 1, y));
                var topLuma = Luma(image.GetPixel(x, y - 1));
                var bottomLuma = Luma(image.GetPixel(x, y + 1));
                var laplacian = 4 * current - leftLuma - rightLuma - topLuma - bottomLuma;

                brightness += current;
                brightnessSquared += current * current;
                laplacianTotal += laplacian;
                laplacianSquared += laplacian * laplacian;
                pixels++;
            }
        }

        if (pixels == 0)
        {
            return "Не удалось оценить качество изображения.";
        }

        var meanBrightness = brightness / pixels;
        if (meanBrightness < config.BrightnessMin || meanBrightness > config.BrightnessMax)
        {
            return "Недостаточное или слишком сильное освещение.";
        }

        var brightnessVariance = Math.Max(0, brightnessSquared / pixels - meanBrightness * meanBrightness);
        var brightnessStdDev = Math.Sqrt(brightnessVariance);
        if (brightnessStdDev < config.BrightnessStdDevMin || brightnessStdDev > config.BrightnessStdDevMax)
        {
            return "На лице слишком мало деталей или слишком сильные блики и тени.";
        }

        var laplacianMean = laplacianTotal / pixels;
        var laplacianVariance = Math.Max(0, laplacianSquared / pixels - laplacianMean * laplacianMean);
        if (Math.Sqrt(laplacianVariance) < config.SharpnessThreshold)
        {
            return "Кадр недостаточно чёткий.";
        }

        return null;
    }

    private static double Luma(SKColor color) =>
        0.299 * color.Red + 0.587 * color.Green + 0.114 * color.Blue;
}

public sealed class FaceValidationConfig
{
    // Honor Pad X9b Max is held in portrait mode at a closer distance than the
    // previous desktop installation.  Keep the detector permissive enough for a
    // natural pose, while still requiring a complete, centered face.
    public double MinConfidence { get; set; } = 0.26;
    public double FaceRatioMin { get; set; } = 0.065;
    public double FaceRatioMax { get; set; } = 0.80;
    public double CenterDxMax { get; set; } = 0.34;
    public double CenterDyMax { get; set; } = 0.31;
    public double EdgeToleranceRatio { get; set; } = 0.045;
    public double GuideCenterYRatio { get; set; } = 0.47;
    public double FaceWidthFromEyeDistance { get; set; } = 3.0;
    public double FaceHeightFromEyeDistance { get; set; } = 4.15;
    public double FaceCenterYOffsetFromEyes { get; set; } = 0.62;
    public double SharpnessThreshold { get; set; } = 3.5;
    public double BrightnessMin { get; set; } = 15;
    public double BrightnessMax { get; set; } = 250;
    public double BrightnessStdDevMin { get; set; } = 2;
    public double BrightnessStdDevMax { get; set; } = 130;
}

public sealed record FaceFrameValidationResult(
    bool IsValid,
    bool IsSupported,
    string? ErrorMessage,
    FaceRect? FaceRect)
{
    public static FaceFrameValidationResult Accepted(FaceRect faceRect) =>
        new(true, true, null, faceRect);

    public static FaceFrameValidationResult Rejected(string message) =>
        new(false, true, message, null);

    public static FaceFrameValidationResult Unsupported(string message) =>
        new(false, false, message, null);
}

public readonly record struct FaceRect(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;
    public double Bottom => Top + Height;
    public double CenterX => Left + Width / 2;
    public double CenterY => Top + Height / 2;
}
