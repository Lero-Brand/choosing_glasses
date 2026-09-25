using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Collections.Concurrent;

namespace choosing_glasses;

public sealed class MoySkladProductService
{
    private static readonly TimeSpan ProductCacheLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan NetworkTimeout = TimeSpan.FromSeconds(20);
    private static readonly ConcurrentDictionary<string, CachedProducts> ProductCache = new();
    private const string GenericProductsCacheKey = "generic-frame-products";
    private const string LegacyProductsCacheKey = "legacy-frame-products";
    private const string CatalogProductsCacheKey = "catalog-products";
    private const int ProductsPerShapeLimit = 15;
    private const string AssortmentEndpoint = "https://api.moysklad.ru/api/remap/1.2/entity/assortment";
    private const string ProductsEndpoint = "https://api.moysklad.ru/api/remap/1.2/entity/product";
    private const string LensTypeAttributeFilter = "https://api.moysklad.ru/api/remap/1.2/entity/product/metadata/attributes/6cb34466-3a41-11ed-0a80-0d1d0003f59f";
    private const string FrameShapeAttributeFilter = "https://api.moysklad.ru/api/remap/1.2/entity/product/metadata/attributes/70ef5218-838e-11ed-0a80-0140003a6894";
    private const string AudienceAttributeFilter = "https://api.moysklad.ru/api/remap/1.2/entity/product/metadata/attributes/e109d106-1332-11ed-0a80-00a300263a3a";
    private const string HideFromSiteAttributeFilter = "https://api.moysklad.ru/api/remap/1.2/entity/product/metadata/attributes/c8a911e1-917d-11ed-0a80-0f510005ea90";
    private const string LensTypeDictionaryEndpoint = "https://api.moysklad.ru/api/remap/1.2/entity/customentity/1a991916-3a41-11ed-0a80-0f7b00042116";
    private const string FrameShapeDictionaryEndpoint = "https://api.moysklad.ru/api/remap/1.2/entity/customentity/5501baba-838e-11ed-0a80-09160038a192";
    private const string AudienceDictionaryEndpoint = "https://api.moysklad.ru/api/remap/1.2/entity/customentity/7e3c681f-1330-11ed-0a80-00a30025be34";
    private static readonly string[] SearchTerms = ["оправа", "очки"];
    private static readonly string[] SunLensTypes = ["Антифары", "N/Polarized", "N/P Фотохром", "Polarized", "P Фотохром"];
    private static readonly string[] OpticalLensTypes = ["Имидж", "Компьютерные"];
    private static readonly string AttributeFrameShape = "Форма очков";
    private static readonly string AttributeBrand = "Бренд очков";
    private static readonly string AttributeColor = "Цвет";
    private static readonly string AttributeSize = "Размер очков";
    private static readonly string AttributeMaterial = "Материал очков";
    private static readonly string AttributeLensType = "Тип линз";
    private static readonly string AttributeDesign = "Дизайн";
    private static readonly string AttributeHideFromSite = "Скрыть с сайта";
    private static readonly string AttributeAudience = "Пол";
    private static readonly string SalePriceName = "Цена продажи";
    private static readonly HashSet<string> ExcludedAudiences = new(StringComparer.OrdinalIgnoreCase)
    {
        "Детские",
        "Подростковые"
    };

    private readonly HttpClient _httpClient = new(new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
    })
    {
        Timeout = NetworkTimeout
    };

    public async Task<IReadOnlyList<MoySkladProduct>> GetFrameProductsAsync(
        GlassesCategory category,
        IReadOnlyList<string> preferredShapes,
        AudiencePreference audience,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = BuildProductCacheKey(category, preferredShapes, audience);
        if (ProductCache.TryGetValue(cacheKey, out var cachedProducts)
            && cachedProducts.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return cachedProducts.Products;
        }

        var accessToken = Environment.GetEnvironmentVariable("MOYSKLAD_TOKEN");
        var login = Environment.GetEnvironmentVariable("MOYSKLAD_LOGIN");
        var password = Environment.GetEnvironmentVariable("MOYSKLAD_PASSWORD");

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            accessToken = AppSecrets.MoySkladAccessToken;
        }

        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
        {
            login = AppSecrets.MoySkladLogin;
            password = AppSecrets.MoySkladPassword;
        }

        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            try
            {
                var result = await LoadFilteredWithGenericFallbackAsync(
                    () => LoadFilteredFrameProductsByTokenAsync(accessToken, category, preferredShapes, audience, cancellationToken),
                    () => LoadFrameProductsByTokenAsync(accessToken, cancellationToken),
                    () => LoadLegacyFrameProductsByTokenAsync(accessToken, cancellationToken),
                    cancellationToken);
                ProductCache[cacheKey] = new CachedProducts(result, DateTimeOffset.UtcNow.Add(ProductCacheLifetime));
                return result;
            }
            catch (HttpRequestException exception) when (
                exception.StatusCode == HttpStatusCode.Unauthorized
                && HasBasicCredentials(login, password))
            {
                // A stale token must not prevent the configured Basic credentials from loading products.
            }
        }

        var loadedResult = await LoadFilteredWithGenericFallbackAsync(
            () => LoadFilteredFrameProductsAsync(login, password, category, preferredShapes, audience, cancellationToken),
            () => LoadFrameProductsAsync(login, password, cancellationToken),
            () => LoadLegacyFrameProductsAsync(login, password, cancellationToken),
            cancellationToken);
        ProductCache[cacheKey] = new CachedProducts(loadedResult, DateTimeOffset.UtcNow.Add(ProductCacheLifetime));
        return loadedResult;
    }

    private static string BuildProductCacheKey(
        GlassesCategory category,
        IReadOnlyList<string> preferredShapes,
        AudiencePreference audience)
    {
        var shapesKey = string.Join(",", preferredShapes
            .Where(shape => !string.IsNullOrWhiteSpace(shape))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(shape => shape, StringComparer.OrdinalIgnoreCase));

        return $"{category}|{audience}|{shapesKey}";
    }

    private sealed record CachedProducts(
        IReadOnlyList<MoySkladProduct> Products,
        DateTimeOffset ExpiresAt);

    private static async Task<IReadOnlyList<MoySkladProduct>> LoadFilteredWithGenericFallbackAsync(
        Func<Task<IReadOnlyList<MoySkladProduct>>> loadFilteredAsync,
        Func<Task<IReadOnlyList<MoySkladProduct>>> loadGenericAsync,
        Func<Task<IReadOnlyList<MoySkladProduct>>> loadLegacyAsync,
        CancellationToken cancellationToken)
    {
        try
        {
            var filteredProducts = await loadFilteredAsync();
            if (filteredProducts.Count > 0)
            {
                return filteredProducts;
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested
                                          && (exception is HttpRequestException or TaskCanceledException))
        {
        }

        return await LoadGenericWithLegacyFallbackAsync(loadGenericAsync, loadLegacyAsync, cancellationToken);
    }

    private static async Task<IReadOnlyList<MoySkladProduct>> LoadGenericWithLegacyFallbackAsync(
        Func<Task<IReadOnlyList<MoySkladProduct>>> loadGenericAsync,
        Func<Task<IReadOnlyList<MoySkladProduct>>> loadLegacyAsync,
        CancellationToken cancellationToken)
    {
        try
        {
            var genericProducts = await loadGenericAsync();
            return genericProducts.Count > 0
                ? genericProducts
                : await loadLegacyAsync();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested
                                          && (exception is HttpRequestException or TaskCanceledException))
        {
            return await loadLegacyAsync();
        }
    }

    public async Task<IReadOnlyList<MoySkladProduct>> GetFrameProductsAsync(CancellationToken cancellationToken = default)
    {
        if (ProductCache.TryGetValue(GenericProductsCacheKey, out var cachedProducts)
            && cachedProducts.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return cachedProducts.Products;
        }

        var accessToken = Environment.GetEnvironmentVariable("MOYSKLAD_TOKEN");
        var login = Environment.GetEnvironmentVariable("MOYSKLAD_LOGIN");
        var password = Environment.GetEnvironmentVariable("MOYSKLAD_PASSWORD");

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            accessToken = AppSecrets.MoySkladAccessToken;
        }

        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
        {
            login = AppSecrets.MoySkladLogin;
            password = AppSecrets.MoySkladPassword;
        }

        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            try
            {
                var result = await LoadGenericWithLegacyFallbackAsync(
                    () => LoadFrameProductsByTokenAsync(accessToken, cancellationToken),
                    () => LoadLegacyFrameProductsByTokenAsync(accessToken, cancellationToken),
                    cancellationToken);
                ProductCache[GenericProductsCacheKey] = new CachedProducts(result, DateTimeOffset.UtcNow.Add(ProductCacheLifetime));
                return result;
            }
            catch (HttpRequestException exception) when (
                exception.StatusCode == HttpStatusCode.Unauthorized
                && HasBasicCredentials(login, password))
            {
                // Retry below with Basic authorization.
            }
        }

        var loadedResult = await LoadGenericWithLegacyFallbackAsync(
            () => LoadFrameProductsAsync(login, password, cancellationToken),
            () => LoadLegacyFrameProductsAsync(login, password, cancellationToken),
            cancellationToken);
        ProductCache[GenericProductsCacheKey] = new CachedProducts(loadedResult, DateTimeOffset.UtcNow.Add(ProductCacheLifetime));
        return loadedResult;
    }

    public async Task<IReadOnlyList<MoySkladProduct>> GetCatalogProductsAsync(CancellationToken cancellationToken = default)
    {
        if (ProductCache.TryGetValue(CatalogProductsCacheKey, out var cachedProducts)
            && cachedProducts.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return cachedProducts.Products;
        }

        var accessToken = Environment.GetEnvironmentVariable("MOYSKLAD_TOKEN");
        var login = Environment.GetEnvironmentVariable("MOYSKLAD_LOGIN");
        var password = Environment.GetEnvironmentVariable("MOYSKLAD_PASSWORD");

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            accessToken = AppSecrets.MoySkladAccessToken;
        }

        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
        {
            login = AppSecrets.MoySkladLogin;
            password = AppSecrets.MoySkladPassword;
        }

        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            try
            {
                var result = await LoadGenericWithLegacyFallbackAsync(
                    () => LoadCatalogProductsAsync(new AuthenticationHeaderValue("Bearer", accessToken), cancellationToken),
                    () => LoadLegacyCatalogProductsAsync(new AuthenticationHeaderValue("Bearer", accessToken), cancellationToken),
                    cancellationToken);
                ProductCache[CatalogProductsCacheKey] = new CachedProducts(result, DateTimeOffset.UtcNow.Add(ProductCacheLifetime));
                return result;
            }
            catch (HttpRequestException exception) when (
                exception.StatusCode == HttpStatusCode.Unauthorized
                && HasBasicCredentials(login, password))
            {
                // Retry below with Basic authorization.
            }
        }

        var authHeader = CreateBasicAuthHeader(login, password);
        var loadedResult = await LoadGenericWithLegacyFallbackAsync(
            () => LoadCatalogProductsAsync(authHeader, cancellationToken),
            () => LoadLegacyCatalogProductsAsync(authHeader, cancellationToken),
            cancellationToken);
        ProductCache[CatalogProductsCacheKey] = new CachedProducts(loadedResult, DateTimeOffset.UtcNow.Add(ProductCacheLifetime));
        return loadedResult;
    }

    public async Task<IReadOnlyList<MoySkladProduct>> GetLegacyFrameProductsAsync(CancellationToken cancellationToken = default)
    {
        if (ProductCache.TryGetValue(LegacyProductsCacheKey, out var cachedProducts)
            && cachedProducts.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return cachedProducts.Products;
        }

        var accessToken = Environment.GetEnvironmentVariable("MOYSKLAD_TOKEN");
        var login = Environment.GetEnvironmentVariable("MOYSKLAD_LOGIN");
        var password = Environment.GetEnvironmentVariable("MOYSKLAD_PASSWORD");

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            accessToken = AppSecrets.MoySkladAccessToken;
        }

        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
        {
            login = AppSecrets.MoySkladLogin;
            password = AppSecrets.MoySkladPassword;
        }

        IReadOnlyList<MoySkladProduct> result;
        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            try
            {
                result = await LoadLegacyFrameProductsByTokenAsync(accessToken, cancellationToken);
            }
            catch (HttpRequestException exception) when (
                exception.StatusCode == HttpStatusCode.Unauthorized
                && HasBasicCredentials(login, password))
            {
                result = await LoadLegacyFrameProductsAsync(login, password, cancellationToken);
            }
        }
        else
        {
            result = await LoadLegacyFrameProductsAsync(login, password, cancellationToken);
        }

        ProductCache[LegacyProductsCacheKey] = new CachedProducts(result, DateTimeOffset.UtcNow.Add(ProductCacheLifetime));
        return result;
    }

    public async Task<IReadOnlyList<MoySkladProduct>> FindFramesAsync(
        string login,
        string password,
        IReadOnlyList<string> preferredFrameShapes,
        CancellationToken cancellationToken = default)
    {
        var products = await LoadFrameProductsAsync(login, password, cancellationToken);

        return products
            .Select(product => new
            {
                Product = product,
                Score = ScoreProduct(product, preferredFrameShapes)
            })
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Product.Name)
            .Take(12)
            .Select(item => item.Product)
            .ToArray();
    }

    private async Task<IReadOnlyList<MoySkladProduct>> LoadCatalogProductsAsync(
        AuthenticationHeaderValue authHeader,
        CancellationToken cancellationToken) =>
        await LoadProductsByRequestUrisAsync([BuildCatalogRequestUri()], authHeader, cancellationToken);

    private async Task<IReadOnlyList<MoySkladProduct>> LoadLegacyCatalogProductsAsync(
        AuthenticationHeaderValue authHeader,
        CancellationToken cancellationToken) =>
        await LoadProductsByRequestUrisAsync([BuildLegacyCatalogRequestUri()], authHeader, cancellationToken);

    private async Task<IReadOnlyList<MoySkladProduct>> LoadFrameProductsAsync(
        string login,
        string password,
        CancellationToken cancellationToken)
    {
        return await LoadProductsBySearchTermsAsync(
            CreateBasicAuthHeader(login, password),
            BuildSearchRequestUri,
            cancellationToken);
    }

    private async Task<IReadOnlyList<MoySkladProduct>> LoadLegacyFrameProductsAsync(
        string login,
        string password,
        CancellationToken cancellationToken)
    {
        return await LoadProductsBySearchTermsAsync(
            CreateBasicAuthHeader(login, password),
            BuildLegacySearchRequestUri,
            cancellationToken);
    }

    private async Task<IReadOnlyList<MoySkladProduct>> LoadProductsBySearchTermsAsync(
        AuthenticationHeaderValue authHeader,
        Func<string, string> buildRequestUri,
        CancellationToken cancellationToken)
    {
        var products = new List<MoySkladProduct>();

        foreach (var searchTerm in SearchTerms)
        {
            var requestUri = buildRequestUri(searchTerm);
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.Authorization = authHeader;
            request.Headers.TryAddWithoutValidation("Accept", "application/json;charset=utf-8");
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw CreateMoySkladHttpException(response);
            }

            var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
            products.AddRange(ParseProducts(responseText));
        }

        return products
            .GroupBy(product => product.Id)
            .Select(group => group.First())
            .ToArray();
    }

    private async Task<IReadOnlyList<MoySkladProduct>> LoadFilteredFrameProductsAsync(
        string login,
        string password,
        GlassesCategory category,
        IReadOnlyList<string> preferredShapes,
        AudiencePreference audience,
        CancellationToken cancellationToken)
    {
        var authHeader = CreateBasicAuthHeader(login, password);
        var (lensTypeMap, frameShapeMap, audienceMap) = await LoadFilterDictionariesAsync(authHeader, cancellationToken);
        var requestUris = BuildFilteredRequestUris(category, preferredShapes, audience, lensTypeMap, frameShapeMap, audienceMap);
        var products = await LoadProductsByRequestUrisAsync(requestUris, authHeader, cancellationToken);

        if (products.Count == 0 && preferredShapes.Count > 0)
        {
            requestUris = BuildFilteredRequestUris(category, [], audience, lensTypeMap, frameShapeMap, audienceMap);
            products = await LoadProductsByRequestUrisAsync(requestUris, authHeader, cancellationToken);
        }

        return products;
    }

    private async Task<IReadOnlyList<MoySkladProduct>> LoadFrameProductsByTokenAsync(
        string accessToken,
        CancellationToken cancellationToken)
    {
        return await LoadProductsBySearchTermsAsync(
            new AuthenticationHeaderValue("Bearer", accessToken),
            BuildSearchRequestUri,
            cancellationToken);
    }

    private async Task<IReadOnlyList<MoySkladProduct>> LoadLegacyFrameProductsByTokenAsync(
        string accessToken,
        CancellationToken cancellationToken)
    {
        return await LoadProductsBySearchTermsAsync(
            new AuthenticationHeaderValue("Bearer", accessToken),
            BuildLegacySearchRequestUri,
            cancellationToken);
    }

    private async Task<IReadOnlyList<MoySkladProduct>> LoadFilteredFrameProductsByTokenAsync(
        string accessToken,
        GlassesCategory category,
        IReadOnlyList<string> preferredShapes,
        AudiencePreference audience,
        CancellationToken cancellationToken)
    {
        var authHeader = new AuthenticationHeaderValue("Bearer", accessToken);
        var (lensTypeMap, frameShapeMap, audienceMap) = await LoadFilterDictionariesAsync(authHeader, cancellationToken);
        var requestUris = BuildFilteredRequestUris(category, preferredShapes, audience, lensTypeMap, frameShapeMap, audienceMap);
        var products = await LoadProductsByRequestUrisAsync(requestUris, authHeader, cancellationToken);

        if (products.Count == 0 && preferredShapes.Count > 0)
        {
            requestUris = BuildFilteredRequestUris(category, [], audience, lensTypeMap, frameShapeMap, audienceMap);
            products = await LoadProductsByRequestUrisAsync(requestUris, authHeader, cancellationToken);
        }

        return products;
    }

    private async Task<(Dictionary<string, string> LensTypes, Dictionary<string, string> FrameShapes, Dictionary<string, string> Audiences)>
        LoadFilterDictionariesAsync(
            AuthenticationHeaderValue authHeader,
            CancellationToken cancellationToken)
    {
        var lensTypesTask = LoadDictionaryMapAsync(authHeader, LensTypeDictionaryEndpoint, cancellationToken);
        var frameShapesTask = LoadDictionaryMapAsync(authHeader, FrameShapeDictionaryEndpoint, cancellationToken);
        var audiencesTask = LoadDictionaryMapAsync(authHeader, AudienceDictionaryEndpoint, cancellationToken);

        await Task.WhenAll(lensTypesTask, frameShapesTask, audiencesTask);
        return (await lensTypesTask, await frameShapesTask, await audiencesTask);
    }

    private async Task<List<MoySkladProduct>> LoadProductsByRequestUrisAsync(
        IReadOnlyList<string> requestUris,
        AuthenticationHeaderValue authHeader,
        CancellationToken cancellationToken)
    {
        var products = new List<MoySkladProduct>();

        foreach (var requestUri in requestUris)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.Authorization = authHeader;
            request.Headers.TryAddWithoutValidation("Accept", "application/json;charset=utf-8");
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw CreateMoySkladHttpException(response);
            }

            var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
            products.AddRange(ParseProducts(responseText));
        }

        return products
            .GroupBy(product => product.Id)
            .Select(group => group.First())
            .ToList();
    }

    private async Task<Dictionary<string, string>> LoadDictionaryMapAsync(
        AuthenticationHeaderValue authHeader,
        string dictionaryEndpoint,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, dictionaryEndpoint);
        request.Headers.Authorization = authHeader;
        request.Headers.TryAddWithoutValidation("Accept", "application/json;charset=utf-8");
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw CreateMoySkladHttpException(response);
        }

        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        using var document = JsonDocument.Parse(responseText);
        if (!document.RootElement.TryGetProperty("rows", out var rows) || rows.ValueKind != JsonValueKind.Array)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        return rows
            .EnumerateArray()
            .Select(row => new
            {
                Name = GetString(row, "name"),
                Href = row.TryGetProperty("meta", out var meta) ? GetString(meta, "href") : null
            })
            .Where(item => !string.IsNullOrWhiteSpace(item.Name) && !string.IsNullOrWhiteSpace(item.Href))
            .ToDictionary(item => item.Name!, item => item.Href!, StringComparer.OrdinalIgnoreCase);
    }

    private static IReadOnlyList<string> BuildFilteredRequestUris(
        GlassesCategory category,
        IReadOnlyList<string> preferredShapes,
        AudiencePreference audience,
        IReadOnlyDictionary<string, string> lensTypeMap,
        IReadOnlyDictionary<string, string> frameShapeMap,
        IReadOnlyDictionary<string, string> audienceMap)
    {
        var lensNames = category == GlassesCategory.Sun ? SunLensTypes : OpticalLensTypes;
        var lensFilters = lensNames
            .Where(lensTypeMap.ContainsKey)
            .Select(name => lensTypeMap[name])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var audienceFilters = MapAudience(audience)
            .Where(audienceMap.ContainsKey)
            .Select(name => audienceMap[name])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var shapeNames = MapPreferredShapes(preferredShapes)
            .Where(frameShapeMap.ContainsKey)
            .Select(name => frameShapeMap[name])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        // A value list is an OR selection.  Send one request per combination so the
        // API does not treat several values of the same attribute as a single AND filter.
        var requestUris = new List<string>();
        foreach (var lensFilter in lensFilters)
        {
            foreach (var audienceFilter in audienceFilters.DefaultIfEmpty<string?>(null))
            {
                if (shapeNames.Length == 0)
                {
                    requestUris.Add(BuildFilteredProductsUri(lensFilter, null, audienceFilter));
                    continue;
                }

                foreach (var shapeFilter in shapeNames)
                {
                    requestUris.Add(BuildFilteredProductsUri(lensFilter, shapeFilter, audienceFilter));
                }
            }
        }

        return requestUris.Count == 0
            ? SearchTerms.Select(BuildSearchRequestUri).ToArray()
            : requestUris;
    }

    private static string BuildFilteredProductsUri(
        string lensTypeHref,
        string? frameShapeHref,
        string? audienceHref)
    {
        var filters = new List<string>
        {
            "type=product",
            $"{HideFromSiteAttributeFilter}=false",
            $"{LensTypeAttributeFilter}={lensTypeHref}"
        };

        if (!string.IsNullOrWhiteSpace(audienceHref))
        {
            filters.Add($"{AudienceAttributeFilter}={audienceHref}");
        }

        if (!string.IsNullOrWhiteSpace(frameShapeHref))
        {
            filters.Add($"{FrameShapeAttributeFilter}={frameShapeHref}");
        }

        var uriBuilder = new UriBuilder(AssortmentEndpoint)
        {
            Query = $"limit={ProductsPerShapeLimit}&stockMode=positiveOnly&expand=attributes,images&filter={Uri.EscapeDataString(string.Join(';', filters))}"
        };

        return uriBuilder.Uri.AbsoluteUri;
    }

    private static string BuildSearchRequestUri(string searchTerm)
    {
        var filter = Uri.EscapeDataString("type=product");
        var uriBuilder = new UriBuilder(AssortmentEndpoint)
        {
            Query = $"limit=100&search={Uri.EscapeDataString(searchTerm)}&stockMode=positiveOnly&expand=attributes,images&filter={filter}"
        };

        return uriBuilder.Uri.AbsoluteUri;
    }

    private static string BuildCatalogRequestUri()
    {
        var filter = Uri.EscapeDataString("type=product");
        var uriBuilder = new UriBuilder(AssortmentEndpoint)
        {
            Query = $"limit=100&stockMode=positiveOnly&expand=attributes,images&filter={filter}"
        };

        return uriBuilder.Uri.AbsoluteUri;
    }

    private static string BuildLegacySearchRequestUri(string searchTerm) =>
        $"{ProductsEndpoint}?limit=100&search={Uri.EscapeDataString(searchTerm)}&expand=attributes,images";

    private static string BuildLegacyCatalogRequestUri() =>
        $"{ProductsEndpoint}?limit=100&expand=attributes,images";

    private static IReadOnlyList<string> MapAudience(AudiencePreference audience)
    {
        return audience switch
        {
            AudiencePreference.Women => ["Женские", "Унисекс"],
            AudiencePreference.Men => ["Мужские", "Унисекс"],
            _ => []
        };
    }

    private static IReadOnlyList<string> MapPreferredShapes(IReadOnlyList<string> preferredShapes)
    {
        return preferredShapes
            .SelectMany(shape => shape.ToLowerInvariant() switch
            {
                "aviator" => ["Авиаторы"],
                "cat-eye" => ["Кошачий глаз", "Бабочки"],
                "browline" => ["Clubmaster"],
                "rimless" => ["Необычные"],
                "geometric" => ["Октагонал", "Ромб", "Необычные"],
                "rectangle" => ["Прямоугольные", "Wayfarer", "Маска"],
                "square" => ["Квадрат"],
                "round" => ["Круглые"],
                "oval" => ["Овальные"],
                _ => Array.Empty<string>()
            })
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static IReadOnlyList<MoySkladProduct> ParseProducts(string responseText)
    {
        using var document = JsonDocument.Parse(responseText);

        if (!document.RootElement.TryGetProperty("rows", out var rows) || rows.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<MoySkladProduct>();
        }

        return rows
            .EnumerateArray()
            .Select(ParseProduct)
            .Where(product => product is not null)
            .Cast<MoySkladProduct>()
            .ToArray();
    }

    private static MoySkladProduct? ParseProduct(JsonElement row)
    {
        var name = GetString(row, "name");
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var attributes = ReadAttributes(row);
        var price = ReadSalePrice(row);

        attributes.TryGetValue(AttributeFrameShape, out var frameShape);
        attributes.TryGetValue(AttributeBrand, out var brand);
        attributes.TryGetValue(AttributeColor, out var color);
        attributes.TryGetValue(AttributeSize, out var size);
        attributes.TryGetValue(AttributeMaterial, out var material);
        attributes.TryGetValue(AttributeLensType, out var lensType);
        attributes.TryGetValue(AttributeDesign, out var design);
        attributes.TryGetValue(AttributeHideFromSite, out var hideFromSite);
        attributes.TryGetValue(AttributeAudience, out var audience);
        var stock = ReadStock(row);
        var imageUrl = ReadImageUrl(row);

        return new MoySkladProduct(
            GetString(row, "id") ?? Guid.NewGuid().ToString("N"),
            name,
            GetString(row, "article"),
            GetString(row, "code"),
            GetString(row, "pathName"),
            brand,
            frameShape,
            color,
            size,
            material,
            lensType,
            design,
            audience,
            string.Equals(hideFromSite, "yes", StringComparison.OrdinalIgnoreCase),
            imageUrl,
            price,
            stock);
    }

    private static string? ReadImageUrl(JsonElement row)
    {
        if (!row.TryGetProperty("images", out var images)
            || !images.TryGetProperty("rows", out var rows)
            || rows.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var image in rows.EnumerateArray())
        {
            if (image.TryGetProperty("miniature", out var miniature))
            {
                var url = GetString(miniature, "downloadHref") ?? GetString(miniature, "href");
                if (!string.IsNullOrWhiteSpace(url))
                {
                    return url;
                }
            }

            if (image.TryGetProperty("tiny", out var tiny))
            {
                var url = GetString(tiny, "href");
                if (!string.IsNullOrWhiteSpace(url))
                {
                    return url;
                }
            }
        }

        return null;
    }

    private static Dictionary<string, string> ReadAttributes(JsonElement row)
    {
        var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (!row.TryGetProperty("attributes", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            return attributes;
        }

        foreach (var item in items.EnumerateArray())
        {
            var name = GetString(item, "name");
            if (string.IsNullOrWhiteSpace(name) || !item.TryGetProperty("value", out var value))
            {
                continue;
            }

            var text = value.ValueKind switch
            {
                JsonValueKind.Object => GetString(value, "name"),
                JsonValueKind.String => value.GetString(),
                JsonValueKind.True => "yes",
                JsonValueKind.False => "no",
                JsonValueKind.Number => value.ToString(),
                _ => null
            };

            if (!string.IsNullOrWhiteSpace(text))
            {
                attributes[name] = text;
            }
        }

        return attributes;
    }

    private static decimal? ReadSalePrice(JsonElement row)
    {
        if (!row.TryGetProperty("salePrices", out var salePrices) || salePrices.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var price in salePrices.EnumerateArray())
        {
            if (!price.TryGetProperty("priceType", out var priceType)
                || !priceType.TryGetProperty("name", out var priceTypeName)
                || !string.Equals(priceTypeName.GetString(), SalePriceName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (price.TryGetProperty("value", out var value) && value.TryGetDecimal(out var kopecks))
            {
                return kopecks / 100m;
            }
        }

        return null;
    }

    private static decimal? ReadStock(JsonElement row)
    {
        if (row.TryGetProperty("stock", out var stock) && stock.TryGetDecimal(out var stockValue))
        {
            return stockValue;
        }

        if (row.TryGetProperty("quantity", out var quantity) && quantity.TryGetDecimal(out var quantityValue))
        {
            return quantityValue;
        }

        return null;
    }

    private static int ScoreProduct(MoySkladProduct product, IReadOnlyList<string> preferredFrameShapes)
    {
        var score = 0;
        var haystack = string.Join(
            " ",
            product.Name,
            product.Article,
            product.PathName,
            product.Brand,
            product.FrameShape,
            product.Color,
            product.Size,
            product.Material);

        foreach (var shape in preferredFrameShapes)
        {
            if (haystack.Contains(shape, StringComparison.OrdinalIgnoreCase))
            {
                score += string.Equals(product.FrameShape, shape, StringComparison.OrdinalIgnoreCase) ? 10 : 4;
            }
        }

        return score;
    }

    private static AuthenticationHeaderValue CreateBasicAuthHeader(string login, string password)
    {
        var bytes = Encoding.UTF8.GetBytes($"{login}:{password}");
        return new AuthenticationHeaderValue("Basic", Convert.ToBase64String(bytes));
    }

    private static bool HasBasicCredentials(string? login, string? password) =>
        !string.IsNullOrWhiteSpace(login) && !string.IsNullOrWhiteSpace(password);

    private static HttpRequestException CreateMoySkladHttpException(HttpResponseMessage response)
    {
        var message = response.StatusCode == HttpStatusCode.Unauthorized
            ? "МойСклад отклонил авторизацию. Проверьте данные доступа."
            : $"MoySklad {(int)response.StatusCode} {response.ReasonPhrase}.";

        return new HttpRequestException(message, null, response.StatusCode);
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        return element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.String
                ? property.GetString()
                : null;
    }
}

public sealed record MoySkladProduct(
    string Id,
    string Name,
    string? Article,
    string? Code,
    string? PathName,
    string? Brand,
    string? FrameShape,
    string? Color,
    string? Size,
    string? Material,
    string? LensType,
    string? Design,
    string? Audience,
    bool IsHiddenFromSite,
    string? ImageUrl,
    decimal? SalePrice,
    decimal? Stock);

