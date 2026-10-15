namespace choosing_glasses;

public sealed class ZodiacRecommendationService
{
    private const int RecommendationLimit = 4;
    private const int CatalogPoolSize = 100;
    private readonly MoySkladProductService _productService = new();

    public async Task<ZodiacRecommendationSession> GetRecommendationsAsync(
        ZodiacProfile profile,
        GlassesCategory category,
        AudiencePreference audience,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var catalogResult = await TimedOperation.RunAsync(async timeoutToken =>
            {
                var products = await _productService.GetCatalogProductsAsync(timeoutToken);
                var recommendations = BuildRecommendations(products, profile);
                if (recommendations.Count == 0)
                {
                    products = await _productService.GetLegacyFrameProductsAsync(timeoutToken);
                    recommendations = BuildRecommendations(products, profile);
                }

                return recommendations;
            }, TimeSpan.FromSeconds(4), cancellationToken);

            if (catalogResult.Status == TimedOperationStatus.TimedOut)
            {
                return CreateOfflineSession(profile, category, audience);
            }

            var recommendations = catalogResult.Value ?? [];

            return recommendations.Count == 0
                ? CreateOfflineSession(profile, category, audience)
                : new ZodiacRecommendationSession(profile, category, audience, recommendations, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return CreateOfflineSession(profile, category, audience);
        }
    }

    public static ZodiacRecommendationSession CreateOfflineSession(
        ZodiacProfile profile,
        GlassesCategory category,
        AudiencePreference audience)
    {
        var firstIndex = ((int)profile.Sign * RecommendationLimit) % LeroCatalog.OfflineFrames.Count;
        var recommendations = Enumerable.Range(0, RecommendationLimit)
            .Select(index => LeroCatalog.OfflineFrames[(firstIndex + index) % LeroCatalog.OfflineFrames.Count])
            .Select((frame, index) => new FrameRecommendation(
                frame.Id,
                frame.Name,
                string.Empty,
                frame.Shape,
                "Демо",
                frame.Material,
                "Размер уточняется",
                $"resource:{frame.Image}",
                "Цена по каталогу",
                "Наличие не проверено",
                0,
                profile.StyleNote)
            {
                IsBest = index == 0
            })
            .ToArray();

        return new ZodiacRecommendationSession(
            profile,
            category,
            audience,
            recommendations,
            "Офлайн-демонстрация: цены и наличие не актуализированы.");
    }

    private static IReadOnlyList<FrameRecommendation> BuildRecommendations(
        IReadOnlyList<MoySkladProduct> products,
        ZodiacProfile profile)
    {
        var catalog = products
            .Where(product => product.Stock is null or > 0m)
            .Where(product => !product.IsHiddenFromSite)
            .GroupBy(product => product.Id, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(product => StableHash(product.Id))
            .ThenBy(product => product.Id, StringComparer.Ordinal)
            .Take(CatalogPoolSize)
            .ToArray();

        if (catalog.Length == 0)
        {
            return [];
        }

        var firstIndex = ((int)profile.Sign * RecommendationLimit) % catalog.Length;
        return Enumerable.Range(0, Math.Min(RecommendationLimit, catalog.Length))
            .Select(index => CreateRecommendation(
                catalog[(firstIndex + index) % catalog.Length],
                profile,
                index))
            .Select((item, index) => item with { IsBest = index == 0 })
            .ToArray();
    }

    private static FrameRecommendation CreateRecommendation(
        MoySkladProduct product,
        ZodiacProfile profile,
        int positionIndex)
    {
        var shapeKey = NormalizeShape(product.FrameShape, product.Name, product.PathName);
        var score = 96 - positionIndex * 4;
        var stock = product.Stock is decimal stockValue
            ? Convert.ToInt32(Math.Round(stockValue, MidpointRounding.AwayFromZero))
            : (int?)null;

        return new FrameRecommendation(
            product.Article ?? product.Code ?? product.Id,
            BuildDisplayName(product),
            shapeKey ?? string.Empty,
            ShapeLabel(shapeKey, product.FrameShape),
            product.Color ?? "Цвет не указан",
            product.Material ?? "Материал не указан",
            product.Size ?? "Размер не указан",
            product.ImageUrl,
            product.SalePrice is decimal price ? GlassesRecommendationService.FormatPrice(price) : "Цена по запросу",
            GlassesRecommendationService.StockLabel(stock),
            score,
            profile.StyleNote);
    }

    private static uint StableHash(string value)
    {
        const uint offsetBasis = 2166136261;
        const uint prime = 16777619;
        var hash = offsetBasis;

        foreach (var character in value)
        {
            hash = unchecked((hash ^ character) * prime);
        }

        return hash;
    }

    private static string BuildDisplayName(MoySkladProduct product)
    {
        if (string.IsNullOrWhiteSpace(product.Brand)
            || product.Name.Contains(product.Brand, StringComparison.OrdinalIgnoreCase))
        {
            return product.Name;
        }

        return $"{product.Brand} {product.Name}";
    }

    private static string ShapeLabel(string? normalizedShape, string? sourceShape) => normalizedShape switch
    {
        "aviator" => "Авиаторы",
        "cat-eye" => "Кошачий глаз",
        "browline" => "Броулайн",
        "rimless" => "Безободковая",
        "geometric" => "Геометрическая",
        "rectangle" => "Прямоугольная",
        "square" => "Квадратная",
        "round" => "Круглая",
        "oval" => "Овальная",
        _ => sourceShape ?? "Оправа"
    };

    private static string? NormalizeShape(string? shape, params string?[] sources)
    {
        var value = string.Join(" ", new[] { shape }.Concat(sources).Where(text => !string.IsNullOrWhiteSpace(text))).ToLowerInvariant();

        if (value.Contains("авиатор")) return "aviator";
        if (value.Contains("кошач") || value.Contains("бабоч")) return "cat-eye";
        if (value.Contains("clubmaster") || value.Contains("броулайн")) return "browline";
        if (value.Contains("безобод") || value.Contains("необыч")) return "rimless";
        if (value.Contains("октагон") || value.Contains("ромб") || value.Contains("геометр")) return "geometric";
        if (value.Contains("прямоуголь") || value.Contains("wayfarer") || value.Contains("маска")) return "rectangle";
        if (value.Contains("квадрат")) return "square";
        if (value.Contains("кругл")) return "round";
        if (value.Contains("овал")) return "oval";

        return null;
    }
}

public sealed record ZodiacRecommendationSession(
    ZodiacProfile Profile,
    GlassesCategory Category,
    AudiencePreference Audience,
    IReadOnlyList<FrameRecommendation> Recommendations,
    string? CatalogMessage = null);
