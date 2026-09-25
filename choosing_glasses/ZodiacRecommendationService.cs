namespace choosing_glasses;

public sealed class ZodiacRecommendationService
{
    private const int RecommendationLimit = 4;
    private readonly MoySkladProductService _productService = new();

    public async Task<ZodiacRecommendationSession> GetRecommendationsAsync(
        ZodiacProfile profile,
        GlassesCategory category,
        AudiencePreference audience,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var products = await _productService.GetFrameProductsAsync(cancellationToken);
            var recommendations = BuildRecommendations(products, profile);

            if (recommendations.Count == 0)
            {
                products = await _productService.GetLegacyFrameProductsAsync(cancellationToken);
                recommendations = BuildRecommendations(products, profile);
            }

            var catalogMessage = recommendations.Count == 0
                ? "Подходящих позиций в наличии пока нет."
                : null;
            return new ZodiacRecommendationSession(profile, category, audience, recommendations, catalogMessage);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return new ZodiacRecommendationSession(
                profile,
                category,
                audience,
                [],
                "Позиции пока недоступны. Попробуйте ещё раз.");
        }
    }

    private static IReadOnlyList<FrameRecommendation> BuildRecommendations(
        IReadOnlyList<MoySkladProduct> products,
        ZodiacProfile profile)
    {
        return products
            .Where(product => product.Stock is null or > 0m)
            .Where(product => !product.IsHiddenFromSite)
            .Select(product => CreateRecommendation(product, profile))
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Name)
            .GroupBy(item => item.Sku, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .Take(RecommendationLimit)
            .Select((item, index) => item with { IsBest = index == 0 })
            .ToArray();
    }

    private static FrameRecommendation CreateRecommendation(MoySkladProduct product, ZodiacProfile profile)
    {
        var shapeKey = NormalizeShape(product.FrameShape, product.Name, product.PathName);
        var shapeRank = profile.PreferredShapes
            .Select((shape, index) => new { shape, index })
            .FirstOrDefault(item => string.Equals(item.shape, shapeKey, StringComparison.OrdinalIgnoreCase))
            ?.index ?? profile.PreferredShapes.Count;
        var stockBonus = product.Stock is >= 5m ? 4 : product.Stock is >= 2m ? 2 : 0;
        var score = Math.Clamp(92 - shapeRank * 8 + stockBonus, 58, 96);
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
