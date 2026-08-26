using choosing_glasses.Services;
using SkiaSharp;
using System.Diagnostics;
using System.Text.RegularExpressions;
#if ANDROID
using Android.Graphics;
using Android.Media;
#endif

namespace choosing_glasses;

public sealed class GlassesRecommendationService
{
    private static readonly HashSet<string> AllowedFrameShapes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Clubmaster",
        "Wayfarer",
        "Авиаторы",
        "Бабочки",
        "Квадрат",
        "Кошачий глаз",
        "Круглые",
        "Маска",
        "Необычные",
        "Овальные",
        "Октагонал",
        "Прямоугольные",
        "Ромб",
        "Спортивные"
    };

    private static readonly HashSet<string> SunLensTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Антифары",
        "N/Polarized",
        "N/P Фотохром",
        "Polarized",
        "P Фотохром"
    };

    private static readonly HashSet<string> OpticalLensTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Имидж",
        "Компьютерные"
    };

    private static readonly HashSet<string> ExcludedAudiences = new(StringComparer.OrdinalIgnoreCase)
    {
        "Детские",
        "Подростковые"
    };

    private static readonly IReadOnlyDictionary<FaceShape, string[]> RecommendedShapes = new Dictionary<FaceShape, string[]>
    {
        [FaceShape.Oval] = ["rectangle", "square", "cat-eye", "aviator", "browline"],
        [FaceShape.Round] = ["rectangle", "square", "geometric", "browline"],
        [FaceShape.Square] = ["oval", "round", "aviator", "cat-eye"],
        [FaceShape.Heart] = ["oval", "round", "aviator", "rimless", "cat-eye"],
        [FaceShape.Oblong] = ["round", "oval", "browline", "cat-eye"]
    };

    private static readonly IReadOnlyDictionary<FaceShape, string[]> AvoidShapes = new Dictionary<FaceShape, string[]>
    {
        [FaceShape.Oval] = [],
        [FaceShape.Round] = ["round", "oval"],
        [FaceShape.Square] = ["square", "rectangle"],
        [FaceShape.Heart] = ["browline"],
        [FaceShape.Oblong] = ["rectangle", "geometric"]
    };

    private readonly MoySkladProductService _moySkladProductService = new();
    private readonly IYandexAiService _yandexAiService = new YandexAiService(new HttpClient());
    private readonly FaceFrameValidator _frameValidator = new();

    public PhotoValidationResult ValidatePhoto(byte[] photoBytes)
    {
        var frameValidation = _frameValidator.ValidateFrame(photoBytes);
        if (frameValidation.IsSupported)
        {
            return new PhotoValidationResult(frameValidation.IsValid, frameValidation.ErrorMessage);
        }

#if ANDROID
        var platformValidation = ValidateWithAndroidFaceDetector(photoBytes);
        if (platformValidation is not null)
        {
            return platformValidation;
        }
#endif

        using var image = CreateAnalysisBitmap(photoBytes);
        var metrics = ExtractFaceMetrics(image);

        if (!metrics.HasFace)
        {
            return new PhotoValidationResult(false, "Не видно человека в кадре. Встаньте в овал и перефотографируйтесь.");
        }

        if (metrics.WidthRatio <= 0.18 || metrics.HeightRatio <= 0.25
            || (metrics.TouchesImageEdge && (metrics.WidthRatio > 0.82 || metrics.HeightRatio > 0.92)))
        {
            return new PhotoValidationResult(false, "Лицо видно не полностью или оно слишком маленькое. Покажите лицо целиком внутри овала.");
        }

        if (Math.Abs(metrics.CenterX - 0.5) > 0.23 || Math.Abs(metrics.CenterY - 0.5) > 0.27)
        {
            return new PhotoValidationResult(false, "Лицо не по центру. Встаньте ровно в овал и перефотографируйтесь.");
        }

        return new PhotoValidationResult(true, null);
    }

    public async Task<PhotoValidationResult> ValidatePhotoAsync(
        byte[] photoBytes,
        CancellationToken cancellationToken = default)
    {
        var localValidation = ValidatePhoto(photoBytes);
        if (localValidation.IsValid)
        {
            return localValidation;
        }

        if (!_yandexAiService.IsConfigured)
        {
            return localValidation;
        }

        try
        {
            var aiResult = await _yandexAiService.AnalyzeFaceAsync(photoBytes, cancellationToken);
            if (aiResult is null || aiResult.FaceDetected is null || string.IsNullOrWhiteSpace(aiResult.Framing))
            {
                return localValidation;
            }

            if (aiResult.FaceDetected == false || string.Equals(aiResult.Framing, "no_face", StringComparison.OrdinalIgnoreCase))
            {
                return new PhotoValidationResult(false, "Лицо не найдено. Расположите лицо внутри овала и перефотографируйтесь.");
            }

            if (aiResult.FaceDetected != true || aiResult.FaceComplete == false)
            {
                return new PhotoValidationResult(false, "Лицо видно не полностью. Покажите лицо целиком внутри овала.");
            }

            if (string.Equals(aiResult.Framing, "outside", StringComparison.OrdinalIgnoreCase))
            {
                return new PhotoValidationResult(false, "Лицо находится вне овала. Встаньте ровно по центру и перефотографируйтесь.");
            }

            if (string.Equals(aiResult.Framing, "too_small", StringComparison.OrdinalIgnoreCase))
            {
                return new PhotoValidationResult(false, "Лицо слишком маленькое. Подойдите ближе к камере.");
            }

            if (aiResult.FaceDetected == true && aiResult.FaceComplete != false
                && string.Equals(aiResult.Framing, "good", StringComparison.OrdinalIgnoreCase))
            {
                return aiResult.FaceBox is not null && IsInsideGuide(aiResult.FaceBox)
                    ? new PhotoValidationResult(true, null)
                    : new PhotoValidationResult(false, "Лицо находится вне овала. Встаньте ровно по центру и перефотографируйтесь.");
            }

            return new PhotoValidationResult(false, "Не удалось подтвердить правильное положение лица. Расположите лицо целиком внутри овала.");
        }
        catch
        {
            return localValidation;
        }
    }

#if ANDROID
    private static PhotoValidationResult? ValidateWithAndroidFaceDetector(byte[] photoBytes)
    {
        try
        {
            using var bitmap = BitmapFactory.DecodeByteArray(photoBytes, 0, photoBytes.Length);
            if (bitmap is null || bitmap.Width <= 0 || bitmap.Height <= 0)
            {
                return new PhotoValidationResult(false, "Не удалось прочитать кадр. Сделайте фото ещё раз.");
            }

            var faces = new FaceDetector.Face[1];
            var detector = new FaceDetector(bitmap.Width, bitmap.Height, 1);
            var faceCount = detector.FindFaces(bitmap, faces);
            if (faceCount <= 0 || faces[0] is null)
            {
                return new PhotoValidationResult(false, "Лицо не найдено. Расположите лицо целиком внутри овала.");
            }

            var face = faces[0];
            if (face.Confidence() < 0.45f)
            {
                return new PhotoValidationResult(false, "Лицо распознано неуверенно. Смотрите прямо в камеру.");
            }

            var midpoint = new Android.Graphics.PointF();
            face.GetMidPoint(midpoint);
            var centerX = midpoint.X / bitmap.Width;
            var eyeDistance = face.EyesDistance();
            var centerY = (midpoint.Y + eyeDistance * 0.65f) / bitmap.Height;
            var faceWidth = eyeDistance * 2.8f / bitmap.Width;
            var faceHeight = eyeDistance * 4.0f / bitmap.Height;
            var left = centerX - faceWidth / 2;
            var right = centerX + faceWidth / 2;
            var top = centerY - faceHeight / 2;
            var bottom = centerY + faceHeight / 2;

            if (faceWidth < 0.18 || faceHeight < 0.25)
            {
                return new PhotoValidationResult(false, "Лицо слишком маленькое. Подойдите ближе к камере.");
            }

            if (left < 0 || right > 1 || top < 0 || bottom > 1)
            {
                return new PhotoValidationResult(false, "Лицо видно не полностью. Покажите лицо целиком внутри овала.");
            }

            if (!IsInsideGuide(centerX, centerY, 0.23, 0.30, 1.06))
            {
                return new PhotoValidationResult(false, "Лицо находится вне овала. Встаньте ровно по центру.");
            }

            return new PhotoValidationResult(true, null);
        }
        catch
        {
            return null;
        }
    }
#endif

    private static bool IsInsideGuide(YandexFaceBox faceBox)
    {
        if (faceBox.Width <= 0 || faceBox.Height <= 0
            || faceBox.Width < 0.18 || faceBox.Height < 0.25
            || faceBox.Left < 0 || faceBox.Top < 0
            || faceBox.Left + faceBox.Width > 1
            || faceBox.Top + faceBox.Height > 1
            || faceBox.Left < 0.03 || faceBox.Top < 0.03
            || faceBox.Left + faceBox.Width > 0.97
            || faceBox.Top + faceBox.Height > 0.97)
        {
            return false;
        }

        var centerX = faceBox.Left + faceBox.Width / 2;
        var centerY = faceBox.Top + faceBox.Height / 2;
        return IsInsideGuide(centerX, centerY, 0.27, 0.34, 1.06);
    }

    private static bool IsInsideGuide(
        double centerX,
        double centerY,
        double radiusX,
        double radiusY,
        double tolerance)
    {
        return Math.Pow((centerX - 0.5) / radiusX, 2)
               + Math.Pow((centerY - 0.5) / radiusY, 2) <= tolerance;
    }

    public async Task<RecommendationSessionResult> AnalyzeAsync(
        byte[] photoBytes,
        GlassesCategory category,
        AudiencePreference audience,
        CancellationToken cancellationToken = default)
    {
        var totalStopwatch = Stopwatch.StartNew();
        var stageStopwatch = Stopwatch.StartNew();
        using var image = CreateAnalysisBitmap(photoBytes);
        var metrics = ExtractFaceMetrics(image);
        var localAnalysisDuration = stageStopwatch.Elapsed;

        stageStopwatch.Restart();
        var analysis = await AnalyzeFaceAsync(photoBytes, metrics, cancellationToken);
        var aiDuration = stageStopwatch.Elapsed;

        var productLoad = await _moySkladProductService.GetFrameProductsAsync(
            category,
            ExpandPreferredShapes(analysis),
            audience,
            cancellationToken);

        stageStopwatch.Restart();
        var items = await RankCatalogAsync(photoBytes, productLoad.Products, category, analysis, audience, cancellationToken);
        var rankingDuration = stageStopwatch.Elapsed;
        totalStopwatch.Stop();

        var timings = new RecommendationTimings(
            localAnalysisDuration,
            aiDuration,
            productLoad.DictionariesDuration,
            productLoad.ProductsDuration,
            rankingDuration,
            totalStopwatch.Elapsed,
            productLoad.CacheHit);

        return new RecommendationSessionResult(
            analysis,
            items,
            category == GlassesCategory.Sun ? "Солнцезащитные очки" : "Оправа для зрения",
            timings);
    }

    private async Task<FaceAnalysisResult> AnalyzeFaceAsync(
        byte[] photoBytes,
        FaceMetrics localMetrics,
        CancellationToken cancellationToken)
    {
        if (!_yandexAiService.IsConfigured)
        {
            return BuildFaceAnalysis(localMetrics);
        }

        try
        {
            var aiResult = await _yandexAiService.AnalyzeFaceAsync(photoBytes, cancellationToken);
            return aiResult is null ? BuildFaceAnalysis(localMetrics) : BuildFaceAnalysis(aiResult, localMetrics);
        }
        catch
        {
            return BuildFaceAnalysis(localMetrics);
        }
    }

    private static IReadOnlyList<string> ExpandPreferredShapes(FaceAnalysisResult analysis)
    {
        var shapes = analysis.RecommendedShapes.ToList();

        switch (analysis.EyeSet)
        {
            case EyeSet.Narrow:
                shapes.AddRange(["cat-eye", "aviator", "rectangle"]);
                break;
            case EyeSet.Wide:
                shapes.AddRange(["oval", "round", "browline"]);
                break;
        }

        return shapes
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static SKBitmap CreateAnalysisBitmap(byte[] photoBytes)
    {
        using var source = SKBitmap.Decode(photoBytes) ?? throw new InvalidOperationException("РќРµ СѓРґР°Р»РѕСЃСЊ РїСЂРѕС‡РёС‚Р°С‚СЊ РёР·РѕР±СЂР°Р¶РµРЅРёРµ.");
        var target = new SKBitmap(240, 240, source.ColorType, source.AlphaType);

        using var canvas = new SKCanvas(target);
        canvas.Clear(SKColors.Black);

        var scale = Math.Min(240f / source.Width, 240f / source.Height);
        var scaledWidth = source.Width * scale;
        var scaledHeight = source.Height * scale;
        var offsetX = (240f - scaledWidth) / 2f;
        var offsetY = (240f - scaledHeight) / 2f;

        canvas.DrawBitmap(
            source,
            new SKRect(offsetX, offsetY, offsetX + scaledWidth, offsetY + scaledHeight),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
        canvas.Flush();

        return target;
    }

    private static FaceMetrics ExtractFaceMetrics(SKBitmap image)
    {
        var mask = new bool[image.Width, image.Height];
        var left = image.Width;
        var right = 0;
        var top = image.Height;
        var bottom = 0;
        var warmPixels = 0;
        var sumX = 0d;
        var sumY = 0d;
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var pixel = image.GetPixel(x, y);
                if (!IsSkinLike(pixel))
                {
                    continue;
                }

                mask[x, y] = true;
                warmPixels++;
                sumX += x;
                sumY += y;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
            }
        }

        var largestComponent = FindLargestComponent(mask, image.Width, image.Height);
        if (largestComponent.Count < 80)
        {
            return FaceMetrics.Empty;
        }

        left = largestComponent.Min(point => point.X);
        right = largestComponent.Max(point => point.X);
        top = largestComponent.Min(point => point.Y);
        bottom = largestComponent.Max(point => point.Y);
        warmPixels = largestComponent.Count;
        sumX = largestComponent.Sum(point => point.X);
        sumY = largestComponent.Sum(point => point.Y);

        var faceWidth = right - left + 1;
        var faceHeight = bottom - top + 1;
        var coverage = warmPixels / (double)(faceWidth * faceHeight);
        var touchesImageEdge = left <= image.Width * 0.03
                               || right >= image.Width * 0.97
                               || top <= image.Height * 0.03
                               || bottom >= image.Height * 0.97;
        var symmetry = MeasureSymmetry(mask, left, right, top, bottom);
        var foreheadWidth = AverageBandWidth(mask, left, right, top + (int)(faceHeight * 0.18), top + (int)(faceHeight * 0.32));
        var cheekWidth = AverageBandWidth(mask, left, right, top + (int)(faceHeight * 0.42), top + (int)(faceHeight * 0.62));
        var jawWidth = AverageBandWidth(mask, left, right, top + (int)(faceHeight * 0.72), top + (int)(faceHeight * 0.90));

        return new FaceMetrics(
            true,
            faceWidth / (double)image.Width,
            faceHeight / (double)image.Height,
            sumX / warmPixels / image.Width,
            sumY / warmPixels / image.Height,
            faceHeight / (double)Math.Max(faceWidth, 1),
            symmetry,
            foreheadWidth,
            cheekWidth,
            jawWidth,
            warmPixels,
            coverage,
            touchesImageEdge);
    }

    private static List<(int X, int Y)> FindLargestComponent(bool[,] mask, int width, int height)
    {
        var visited = new bool[width, height];
        var largest = new List<(int X, int Y)>();
        var neighbors = new (int X, int Y)[]
        {
            (-1, -1), (0, -1), (1, -1),
            (-1, 0),            (1, 0),
            (-1, 1),  (0, 1),   (1, 1)
        };

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (!mask[x, y] || visited[x, y])
                {
                    continue;
                }

                var component = new List<(int X, int Y)>();
                var queue = new Queue<(int X, int Y)>();
                queue.Enqueue((x, y));
                visited[x, y] = true;

                while (queue.Count > 0)
                {
                    var point = queue.Dequeue();
                    component.Add(point);

                    foreach (var neighbor in neighbors)
                    {
                        var nextX = point.X + neighbor.X;
                        var nextY = point.Y + neighbor.Y;
                        if (nextX < 0 || nextX >= width || nextY < 0 || nextY >= height
                            || visited[nextX, nextY] || !mask[nextX, nextY])
                        {
                            continue;
                        }

                        visited[nextX, nextY] = true;
                        queue.Enqueue((nextX, nextY));
                    }
                }

                if (component.Count > largest.Count)
                {
                    largest = component;
                }
            }
        }

        return largest;
    }

    private static FaceAnalysisResult BuildFaceAnalysis(FaceMetrics metrics)
    {
        if (!metrics.HasFace)
        {
            return new FaceAnalysisResult(
                FaceShape.Oval,
                FaceShapeLabel(FaceShape.Oval),
                EyeSet.Medium,
                EyeSetLabel(EyeSet.Medium),
                FrameWidth.Medium,
                WidthLabel(FrameWidth.Medium),
                50,
                RecommendedShapes[FaceShape.Oval],
                AvoidShapes[FaceShape.Oval]);
        }

        var faceShape = DetectFaceShape(metrics.Aspect, metrics.ForeheadWidth, metrics.CheekWidth, metrics.JawWidth, metrics.Symmetry);
        var eyeSet = DetectEyeSet(metrics);
        var width = metrics.WidthRatio switch
        {
            < 0.34 => FrameWidth.Narrow,
            > 0.48 => FrameWidth.Wide,
            _ => FrameWidth.Medium
        };

        var confidence = (int)Math.Clamp(
            50 + Math.Round(metrics.WarmPixels / 95d) + Math.Round((1 - Math.Abs(metrics.Symmetry - 0.5)) * 22),
            60,
            93);

        return new FaceAnalysisResult(
            faceShape,
            FaceShapeLabel(faceShape),
            eyeSet,
            EyeSetLabel(eyeSet),
            width,
            WidthLabel(width),
            confidence,
            RecommendedShapes[faceShape],
            AvoidShapes[faceShape]);
    }

    private static FaceAnalysisResult BuildFaceAnalysis(YandexFaceAnalysis aiResult, FaceMetrics fallbackMetrics)
    {
        var faceShape = aiResult.FaceShape?.ToLowerInvariant() switch
        {
            "round" => FaceShape.Round,
            "square" => FaceShape.Square,
            "heart" => FaceShape.Heart,
            "oblong" => FaceShape.Oblong,
            _ => FaceShape.Oval
        };

        var width = aiResult.Width?.ToLowerInvariant() switch
        {
            "narrow" => FrameWidth.Narrow,
            "wide" => FrameWidth.Wide,
            _ => FrameWidth.Medium
        };
        var eyeSet = aiResult.EyeSet?.ToLowerInvariant() switch
        {
            "narrow" => EyeSet.Narrow,
            "wide" => EyeSet.Wide,
            _ => EyeSet.Medium
        };

        var recommendedShapes = NormalizeShapes(aiResult.RecommendedShapes, RecommendedShapes[faceShape]);
        var avoidShapes = NormalizeShapes(aiResult.AvoidShapes, AvoidShapes[faceShape]);
        var confidence = (int)Math.Clamp(
            Math.Round(aiResult.Confidence > 0 ? aiResult.Confidence * 100 : BuildFaceAnalysis(fallbackMetrics).Confidence),
            50,
            98);

        return new FaceAnalysisResult(
            faceShape,
            FaceShapeLabel(faceShape),
            eyeSet,
            EyeSetLabel(eyeSet),
            width,
            WidthLabel(width),
            confidence,
            recommendedShapes,
            avoidShapes);
    }

    private static IReadOnlyList<FrameRecommendation> RankCatalog(
        IReadOnlyList<MoySkladProduct> products,
        GlassesCategory category,
        FaceAnalysisResult analysis,
        AudiencePreference audience)
    {
        var rankedProducts = products
            .Where(product => MatchesCategory(product, category, audience))
            .Select(product =>
            {
                var normalizedShape = NormalizeShape(product.FrameShape, product.Name, product.PathName);
                var normalizedWidth = NormalizeWidth(product.Size, product.Name, product.PathName);
                var stock = Convert.ToInt32(Math.Round(product.Stock, MidpointRounding.AwayFromZero));
                var score = 42;
                var reasons = new List<string>();

                if (!string.IsNullOrWhiteSpace(normalizedShape)
                    && analysis.RecommendedShapes.Contains(normalizedShape, StringComparer.OrdinalIgnoreCase))
                {
                    score += 24;
                    reasons.Add($"Форма {ShapeLabel(normalizedShape).ToLowerInvariant()} подходит к лицу");
                }

                if (!string.IsNullOrWhiteSpace(normalizedShape)
                    && analysis.AvoidShapes.Contains(normalizedShape, StringComparer.OrdinalIgnoreCase))
                {
                    score -= 16;
                    reasons.Add($"Форма {ShapeLabel(normalizedShape).ToLowerInvariant()} спорная для этой геометрии");
                }

                if (normalizedWidth is not null)
                {
                    if (normalizedWidth == analysis.Width)
                    {
                        score += 16;
                        reasons.Add("Посадка совпадает по ширине");
                    }
                    else if (normalizedWidth == FrameWidth.Medium || analysis.Width == FrameWidth.Medium)
                    {
                        score += 8;
                        reasons.Add("Посадка близка к оптимальной");
                    }
                    else
                    {
                        score -= 8;
                        reasons.Add("Ширину лучше примерить");
                    }
                }

                if (stock > 0)
                {
                    score += stock >= 4 ? 10 : 5;
                    reasons.Add(stock >= 4 ? "Модель уверенно в наличии" : "Модель есть в наличии");
                }
                else
                {
                    reasons.Add("Остаток не передан складом");
                }

                if (category == GlassesCategory.Sun && normalizedShape is "aviator" or "cat-eye")
                {
                    score += 4;
                }

                if (category == GlassesCategory.Optical && normalizedShape is "rectangle" or "browline" or "rimless")
                {
                    score += 4;
                }

                return new FrameRecommendation(
                    product.Article ?? product.Code ?? product.Id,
                    BuildDisplayName(product),
                    normalizedShape ?? string.Empty,
                    !string.IsNullOrWhiteSpace(normalizedShape) ? ShapeLabel(normalizedShape) : (product.FrameShape ?? "Оправа"),
                    product.Color ?? "не указан",
                    product.Material ?? "не указан",
                    product.ImageUrl,
                    product.SalePrice is decimal price ? FormatPrice(price) : "Цена по запросу",
                    StockLabel(stock),
                    (int)Math.Clamp(score, 1, 99),
                    string.Join(", ", reasons.Take(3)));
            })
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Name)
            .ToArray();

        var targetColor = rankedProducts
            .Where(item => HasActualColor(item.Color))
            .GroupBy(item => NormalizeColor(item.Color), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key)
            .Select(group => group.Key)
            .FirstOrDefault();

        return rankedProducts
            .Where(item => targetColor is null || string.Equals(NormalizeColor(item.Color), targetColor, StringComparison.OrdinalIgnoreCase))
            .GroupBy(GetModelKey, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .Take(5)
            .Select((item, index) => item with { IsBest = index == 0 })
            .ToArray();
    }

    private async Task<IReadOnlyList<FrameRecommendation>> RankCatalogAsync(
        byte[] photoBytes,
        IReadOnlyList<MoySkladProduct> products,
        GlassesCategory category,
        FaceAnalysisResult analysis,
        AudiencePreference audience,
        CancellationToken cancellationToken)
    {
        var ranked = RankCatalog(products, category, analysis, audience).ToArray();
        if (ranked.Length == 0 || !_yandexAiService.IsConfigured || !IsAiRerankingEnabled)
        {
            return ranked;
        }

        try
        {
            var aiItems = await _yandexAiService.RerankFramesAsync(analysis, category, ranked, cancellationToken);
            var aiMap = aiItems
                .Where(item => !string.IsNullOrWhiteSpace(item.Sku))
                .GroupBy(item => item.Sku!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

            return ranked
                .Select(item =>
                {
                    if (!aiMap.TryGetValue(item.Sku, out var aiItem))
                    {
                        return item;
                    }

                    var score = (int)Math.Clamp(Math.Round((item.Score * 0.45) + (aiItem.Score * 0.55)), 1, 99);
                    var reason = string.IsNullOrWhiteSpace(aiItem.Reason) ? item.ReasonSummary : aiItem.Reason!;
                    return item with { Score = score, ReasonSummary = reason };
                })
                .OrderByDescending(item => item.Score)
                .ThenBy(item => item.Name)
                .GroupBy(GetModelKey, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .Take(5)
                .Select((item, index) => item with { IsBest = index == 0 })
                .ToArray();
        }
        catch
        {
            return ranked;
        }
    }

    private static bool IsAiRerankingEnabled =>
        string.Equals(
            Environment.GetEnvironmentVariable("ENABLE_AI_RERANKING"),
            "true",
            StringComparison.OrdinalIgnoreCase);

    private static bool MatchesCategory(MoySkladProduct product, GlassesCategory category, AudiencePreference audience)
    {
        if (product.IsHiddenFromSite)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(product.Audience)
            && ExcludedAudiences.Contains(product.Audience))
        {
            return false;
        }

        if (!MatchesAudience(product.Audience, audience))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(product.FrameShape)
            && !AllowedFrameShapes.Contains(product.FrameShape))
        {
            return false;
        }

        var haystack = string.Join(
            " ",
            product.Name,
            product.PathName,
            product.Brand,
            product.FrameShape,
            product.Color,
            product.Size,
            product.LensType,
            product.Design,
            product.Code).ToLowerInvariant();

        var isSun = haystack.Contains("солнц")
                    || haystack.Contains("очки")
                    || haystack.Contains("polarized")
                    || haystack.Contains("n/polarized")
                    || haystack.Contains("поляр")
                    || haystack.Contains("фотохром")
                    || haystack.Contains("sale очки")
                    || haystack.Contains("/лето/")
                    || haystack.Contains("sun")
                    || haystack.Contains("uv")
                    || haystack.Contains("clip");

        var isOptical = haystack.Contains("оптик")
                        || haystack.Contains("оправ")
                        || haystack.Contains("медицинские очки")
                        || haystack.Contains("компьютерные")
                        || haystack.Contains("имидж");

        var lensType = product.LensType?.Trim();

        return category switch
        {
            GlassesCategory.Sun => lensType is not null
                                  && SunLensTypes.Contains(lensType)
                                  && isSun,
            GlassesCategory.Optical => lensType is not null
                                      && OpticalLensTypes.Contains(lensType)
                                      && isOptical,
            _ => true
        };
    }

    private static bool MatchesAudience(string? productAudience, AudiencePreference audience)
    {
        if (string.IsNullOrWhiteSpace(productAudience))
        {
            return true;
        }

        return audience switch
        {
            AudiencePreference.Women => productAudience.Equals("Женские", StringComparison.OrdinalIgnoreCase)
                                        || productAudience.Equals("Унисекс", StringComparison.OrdinalIgnoreCase),
            AudiencePreference.Men => productAudience.Equals("Мужские", StringComparison.OrdinalIgnoreCase)
                                      || productAudience.Equals("Унисекс", StringComparison.OrdinalIgnoreCase),
            _ => true
        };
    }

    private static string? NormalizeShape(params string?[] values)
    {
        var haystack = string.Join(" ", values.Where(value => !string.IsNullOrWhiteSpace(value))).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(haystack))
        {
            return null;
        }

        if (haystack.Contains("авиатор") || haystack.Contains("aviator")) return "aviator";
        if (haystack.Contains("cat") || haystack.Contains("кош") || haystack.Contains("лисий") || haystack.Contains("кошачий")) return "cat-eye";
        if (haystack.Contains("бабоч")) return "cat-eye";
        if (haystack.Contains("browline") || haystack.Contains("клабмастер") || haystack.Contains("clubmaster")) return "browline";
        if (haystack.Contains("rimless") || haystack.Contains("безобод")) return "rimless";
        if (haystack.Contains("геометр") || haystack.Contains("октагон")) return "geometric";
        if (haystack.Contains("wayfarer")) return "rectangle";
        if (haystack.Contains("прямоуг") || haystack.Contains("rectangle") || haystack.Contains("маска")) return "rectangle";
        if (haystack.Contains("квадрат") || haystack.Contains("square")) return "square";
        if (haystack.Contains("кругл") || haystack.Contains("round")) return "round";
        if (haystack.Contains("овал") || haystack.Contains("oval")) return "oval";

        return null;
    }

    private static string GetModelKey(FrameRecommendation item)
    {
        var code = ExtractModelCode(item.Sku) ?? ExtractModelCode(item.Name);
        if (!string.IsNullOrWhiteSpace(code))
        {
            return code;
        }

        var key = item.Name.Trim();
        if (HasActualColor(item.Color))
        {
            key = key.Replace(item.Color, string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        return string.Join(' ', key.Split([' ', '-', '/', ','], StringSplitOptions.RemoveEmptyEntries));
    }

    private static string? ExtractModelCode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var match = Regex.Match(
            value,
            @"(?<![A-Za-zА-Яа-я0-9])(?<code>[A-Za-zА-Яа-я]*-?\d{3,})(?:/\d+)?(?:/[A-Za-zА-Яа-я0-9]+)?",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        return match.Success
            ? match.Groups["code"].Value.ToUpperInvariant()
            : null;
    }

    private static bool HasActualColor(string color) =>
        !string.IsNullOrWhiteSpace(color)
        && !string.Equals(color, "не указан", StringComparison.OrdinalIgnoreCase);

    private static string NormalizeColor(string color) =>
        color.Trim().Replace('ё', 'е').ToLowerInvariant();

    private static string BuildDisplayName(MoySkladProduct product)
    {
        var genericNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Оправа",
            "Оправа/Имидж",
            "Очки",
            "Очки Sale",
            "Очки S",
            "Очки s",
            "Дизайн Очки"
        };

        var model = product.Code ?? product.Design ?? product.Article;
        if (genericNames.Contains(product.Name) && !string.IsNullOrWhiteSpace(model))
        {
            return string.Join(" ", new[] { product.Brand, model }.Where(value => !string.IsNullOrWhiteSpace(value))).Trim();
        }

        if (product.Name.Contains("Дизайн", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(model))
        {
            return string.Join(" ", new[] { product.Brand, model }.Where(value => !string.IsNullOrWhiteSpace(value))).Trim();
        }

        var brandedName = string.Join(" ", new[] { product.Brand, product.Name }.Where(value => !string.IsNullOrWhiteSpace(value))).Trim();
        return string.IsNullOrWhiteSpace(brandedName) ? (product.Code ?? product.Article ?? product.Name) : brandedName;
    }

    private static IReadOnlyList<string> NormalizeShapes(string[]? values, IReadOnlyList<string> fallback)
    {
        if (values is null || values.Length == 0)
        {
            return fallback;
        }

        var normalized = values
            .Select(value => NormalizeShape(value))
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Cast<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return normalized.Length == 0 ? fallback : normalized;
    }

    private static FrameWidth? NormalizeWidth(params string?[] values)
    {
        var haystack = string.Join(" ", values.Where(value => !string.IsNullOrWhiteSpace(value))).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(haystack))
        {
            return null;
        }

        if (haystack.Contains("узк")) return FrameWidth.Narrow;
        if (haystack.Contains("шир")) return FrameWidth.Wide;

        var numbers = haystack
            .Replace("×", " ")
            .Replace("х", " ")
            .Split([' ', '/', '-', ';', ',', 'x'], StringSplitOptions.RemoveEmptyEntries)
            .Select(token => int.TryParse(token, out var number) ? number : (int?)null)
            .Where(number => number.HasValue)
            .Select(number => number!.Value)
            .ToArray();

        if (numbers.Length == 0)
        {
            return null;
        }

        var max = numbers.Max();
        if (max >= 140)
        {
            return FrameWidth.Wide;
        }

        if (max <= 132)
        {
            return FrameWidth.Narrow;
        }

        return FrameWidth.Medium;
    }

    private static bool IsSkinLike(SKColor pixel)
    {
        var r = pixel.Red;
        var g = pixel.Green;
        var b = pixel.Blue;

        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var cb = 128 - 0.168736 * r - 0.331264 * g + 0.5 * b;
        var cr = 128 + 0.5 * r - 0.418688 * g - 0.081312 * b;

        return r > 55
               && g > 35
               && b > 20
               && max - min > 20
               && r > g + 5
               && r > b + 10
               && cb is >= 77 and <= 127
               && cr is >= 133 and <= 173;
    }

    private static double AverageBandWidth(bool[,] mask, int left, int right, int fromY, int toY)
    {
        var total = 0d;
        var rows = 0;

        for (var y = Math.Max(0, fromY); y <= Math.Min(mask.GetLength(1) - 1, toY); y++)
        {
            var rowLeft = int.MaxValue;
            var rowRight = int.MinValue;

            for (var x = left; x <= right; x++)
            {
                if (!mask[x, y])
                {
                    continue;
                }

                rowLeft = Math.Min(rowLeft, x);
                rowRight = Math.Max(rowRight, x);
            }

            if (rowRight > rowLeft)
            {
                total += rowRight - rowLeft + 1;
                rows++;
            }
        }

        return rows == 0 ? 0 : total / rows;
    }

    private static double MeasureSymmetry(bool[,] mask, int left, int right, int top, int bottom)
    {
        var half = (left + right) / 2;
        var leftPixels = 0;
        var rightPixels = 0;

        for (var y = top; y <= bottom; y++)
        {
            for (var x = left; x <= right; x++)
            {
                if (!mask[x, y])
                {
                    continue;
                }

                if (x <= half)
                {
                    leftPixels++;
                }
                else
                {
                    rightPixels++;
                }
            }
        }

        var total = leftPixels + rightPixels;
        return total == 0 ? 0.5 : leftPixels / (double)total;
    }

    private static FaceShape DetectFaceShape(double aspect, double foreheadWidth, double cheekWidth, double jawWidth, double symmetry)
    {
        var foreheadToJaw = jawWidth == 0 ? 1 : foreheadWidth / jawWidth;
        var cheekDominance = Math.Max(foreheadWidth, jawWidth) == 0 ? 1 : cheekWidth / Math.Max(foreheadWidth, jawWidth);

        if (aspect > 1.47)
        {
            return FaceShape.Oblong;
        }

        if (foreheadToJaw > 1.12 && jawWidth < cheekWidth * 0.82)
        {
            return FaceShape.Heart;
        }

        if (Math.Abs(foreheadWidth - jawWidth) / Math.Max(jawWidth, 1) < 0.12 && cheekDominance < 1.05 && aspect < 1.3)
        {
            return FaceShape.Square;
        }

        if (aspect < 1.18 && cheekDominance > 1.07 && symmetry is > 0.44 and < 0.56)
        {
            return FaceShape.Round;
        }

        return FaceShape.Oval;
    }

    private static EyeSet DetectEyeSet(FaceMetrics metrics)
    {
        if (metrics.Symmetry < 0.44 || metrics.Symmetry > 0.56)
        {
            return EyeSet.Narrow;
        }

        if (metrics.WidthRatio < 0.28)
        {
            return EyeSet.Wide;
        }

        return EyeSet.Medium;
    }

    public static string FaceShapeLabel(FaceShape faceShape) => faceShape switch
    {
        FaceShape.Round => "Круглое лицо",
        FaceShape.Square => "Квадратное лицо",
        FaceShape.Heart => "Сердцевидное лицо",
        FaceShape.Oblong => "Вытянутое лицо",
        _ => "Овальное лицо"
    };

    public static string EyeSetLabel(EyeSet eyeSet) => eyeSet switch
    {
        EyeSet.Narrow => "Близкая посадка глаз",
        EyeSet.Wide => "Широкая посадка глаз",
        _ => "Средняя посадка глаз"
    };

    public static string WidthLabel(FrameWidth width) => width switch
    {
        FrameWidth.Narrow => "Узкая",
        FrameWidth.Wide => "Широкая",
        _ => "Средняя"
    };

    public static string ShapeLabel(string shape) => shape switch
    {
        "rectangle" => "Прямоугольная",
        "square" => "Квадратная",
        "round" => "Круглая",
        "oval" => "Овальная",
        "cat-eye" => "Кошачий глаз",
        "aviator" => "Авиатор",
        "browline" => "Browline",
        "geometric" => "Геометрическая",
        "rimless" => "Безободковая",
        _ => shape
    };

    public static string FormatPrice(decimal price) => $"{price:N0} ₽";

    public static string StockLabel(int stock) => stock switch
    {
        <= 0 => "Уточнить остаток",
        <= 2 => $"Остаток {stock}",
        _ => $"В наличии {stock}"
    };
}

public sealed record PhotoValidationResult(bool IsValid, string? ErrorMessage);

public sealed record RecommendationSessionResult(
    FaceAnalysisResult Analysis,
    IReadOnlyList<FrameRecommendation> Recommendations,
    string Title,
    RecommendationTimings Timings);

public sealed class RecommendationTimings(
    TimeSpan localAnalysisDuration,
    TimeSpan aiDuration,
    TimeSpan moySkladDictionariesDuration,
    TimeSpan moySkladProductsDuration,
    TimeSpan rankingDuration,
    TimeSpan selectionTotalDuration,
    bool moySkladCacheHit)
{
    public TimeSpan LocalAnalysisDuration { get; } = localAnalysisDuration;
    public TimeSpan AiDuration { get; } = aiDuration;
    public TimeSpan MoySkladDictionariesDuration { get; } = moySkladDictionariesDuration;
    public TimeSpan MoySkladProductsDuration { get; } = moySkladProductsDuration;
    public TimeSpan RankingDuration { get; } = rankingDuration;
    public TimeSpan SelectionTotalDuration { get; } = selectionTotalDuration;
    public bool MoySkladCacheHit { get; } = moySkladCacheHit;
    public TimeSpan ResultsPresentationDuration { get; private set; }

    public void SetResultsPresentationDuration(TimeSpan duration)
    {
        ResultsPresentationDuration = duration;
    }
}

public sealed record FaceAnalysisResult(
    FaceShape FaceShape,
    string FaceShapeText,
    EyeSet EyeSet,
    string EyeSetText,
    FrameWidth Width,
    string WidthText,
    int Confidence,
    IReadOnlyList<string> RecommendedShapes,
    IReadOnlyList<string> AvoidShapes);

public sealed record FrameRecommendation(
    string Sku,
    string Name,
    string ShapeKey,
    string ShapeText,
    string Color,
    string Material,
    string? ImageUrl,
    string PriceText,
    string StockText,
    int Score,
    string ReasonSummary)
{
    public bool IsBest { get; init; }
}

internal sealed record FaceMetrics(
    bool HasFace,
    double WidthRatio,
    double HeightRatio,
    double CenterX,
    double CenterY,
    double Aspect,
    double Symmetry,
    double ForeheadWidth,
    double CheekWidth,
    double JawWidth,
    int WarmPixels,
    double Coverage,
    bool TouchesImageEdge)
{
    public static FaceMetrics Empty => new(false, 0, 0, 0, 0, 0, 0.5, 0, 0, 0, 0, 0, false);
}

public enum GlassesCategory
{
    Sun,
    Optical
}

public enum AudiencePreference
{
    Women,
    Men
}

public enum FrameWidth
{
    Narrow,
    Medium,
    Wide
}

public enum FaceShape
{
    Oval,
    Round,
    Square,
    Heart,
    Oblong
}

public enum EyeSet
{
    Narrow,
    Medium,
    Wide
}



