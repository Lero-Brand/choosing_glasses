using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace choosing_glasses.Services;

public class YandexAiService : IYandexAiService
{
    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly string _folderId;
    private readonly string _model;

    public YandexAiService(HttpClient http)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _apiKey = Environment.GetEnvironmentVariable("YANDEX_AI_STUDIO_KEY")
            ?? Environment.GetEnvironmentVariable("YANDAX_AI_KEY")
            ?? AppSecrets.YandexAiStudioApiKey;
        _folderId = Environment.GetEnvironmentVariable("YANDEX_FOLDER_ID")
            ?? Environment.GetEnvironmentVariable("YC_FOLDER_ID")
            ?? AppSecrets.YandexAiStudioFolderId;
        _model = Environment.GetEnvironmentVariable("YANDEX_AI_MODEL")
            ?? AppSecrets.YandexAiStudioModel;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey) && !string.IsNullOrWhiteSpace(_folderId);

    public async Task<YandexFaceAnalysis?> AnalyzeFaceAsync(byte[] photoBytes, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            return null;
        }

        var base64Image = Convert.ToBase64String(photoBytes);
        var prompt = """
            Analyze the face in the photo for eyeglass selection.
            Return only valid JSON without markdown.
            Schema:
            {
              "faceDetected":true,
              "faceComplete":true,
              "framing":"good|too_small|outside|no_face",
              "faceBox":{"left":0.0,"top":0.0,"width":0.0,"height":0.0},
              "faceShape":"oval|round|square|heart|oblong",
              "eyeSet":"narrow|medium|wide",
              "width":"narrow|medium|wide",
              "recommendedShapes":["rectangle","square","round","oval","cat-eye","aviator","browline","geometric","rimless"],
              "avoidShapes":["rectangle","square","round","oval","cat-eye","aviator","browline","geometric","rimless"],
              "confidence":0.0
            }
            Coordinates in faceBox are normalized to the image: left and top are the upper-left corner, width and height are the face bounding box size, all from 0.0 to 1.0. Set faceDetected to false and framing to no_face when there is no clearly visible human face. Set faceComplete to false when any part of the face is cut off by the image edge or is not visible. Set framing to good only when the complete face is near the center and fits inside a centered vertical oval; use too_small when the face is tiny and outside when it is visibly away from the center. Never guess a face from a hand, hair, skin-colored object, or background.
            Do not identify the person. Do not infer age, health, ethnicity, or gender.
            """;

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://ai.api.cloud.yandex.net/v1/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Api-Key", _apiKey);
        request.Headers.Add("OpenAI-Project", _folderId);

        var payload = new
        {
            model = $"gpt://{_folderId}/{_model}",
            temperature = 0.1,
            messages = new object[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = prompt },
                        new
                        {
                            type = "image_url",
                            image_url = new
                            {
                                url = $"data:image/jpeg;base64,{base64Image}"
                            }
                        }
                    }
                }
            }
        };

        request.Content = new StringContent(
            JsonSerializer.Serialize(payload),
            Encoding.UTF8,
            "application/json");

        using var response = await _http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Yandex AI {(int)response.StatusCode}: {body}");
        }

        using var document = JsonDocument.Parse(body);
        var content = document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        var json = content.Replace("```json", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("```", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim();

        var result = JsonSerializer.Deserialize<YandexFaceAnalysis>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        return result;
    }

    public async Task<IReadOnlyList<YandexRankedItem>> RerankFramesAsync(
        FaceAnalysisResult analysis,
        GlassesCategory category,
        IReadOnlyList<FrameRecommendation> items,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured || items.Count == 0)
        {
            return Array.Empty<YandexRankedItem>();
        }

        var payloadItems = items.Select(item => new
        {
            sku = item.Sku,
            name = item.Name,
            shape = item.ShapeText,
            material = item.Material,
            color = item.Color,
            size = item.Size,
            score = item.Score
        });

        var analysisJson = JsonSerializer.Serialize(new
        {
            faceShape = analysis.FaceShape.ToString().ToLowerInvariant(),
            eyeSet = analysis.EyeSet.ToString().ToLowerInvariant(),
            width = analysis.Width.ToString().ToLowerInvariant(),
            recommendedShapes = analysis.RecommendedShapes,
            avoidShapes = analysis.AvoidShapes,
            category = category == GlassesCategory.Sun ? "sun" : "optical"
        });
        var itemsJson = JsonSerializer.Serialize(payloadItems);
        var prompt =
            "Re-rank eyewear items for the analyzed person.\n" +
            "Return only valid JSON without markdown.\n" +
            $"Use this analysis:\n{analysisJson}\n" +
            $"Items:\n{itemsJson}\n" +
            "Return schema:\n" +
            "{\"items\":[{\"sku\":\"string\",\"score\":0,\"reason\":\"short russian text\"}]}\n" +
            "The items are the five strongest locally scored candidates for each recommended frame shape. " +
            "Compare candidates within every shape, preserve shape diversity, and evaluate their shape, color, material and raw catalog size. " +
            "All candidates are already in stock. Do not add or subtract points based on stock quantity.";

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://ai.api.cloud.yandex.net/v1/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Api-Key", _apiKey);
        request.Headers.Add("OpenAI-Project", _folderId);

        var payload = new
        {
            model = $"gpt://{_folderId}/{_model}",
            temperature = 0.1,
            messages = new object[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = prompt }
                    }
                }
            }
        };

        request.Content = new StringContent(
            JsonSerializer.Serialize(payload),
            Encoding.UTF8,
            "application/json");

        using var response = await _http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Yandex AI {(int)response.StatusCode}: {body}");
        }

        using var document = JsonDocument.Parse(body);
        var content = document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        if (string.IsNullOrWhiteSpace(content))
        {
            return Array.Empty<YandexRankedItem>();
        }

        var json = content.Replace("```json", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("```", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim();

        var result = JsonSerializer.Deserialize<YandexRankedItemsResponse>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        return result?.Items ?? Array.Empty<YandexRankedItem>();
    }
}

public interface IYandexAiService
{
    bool IsConfigured { get; }

    Task<YandexFaceAnalysis?> AnalyzeFaceAsync(byte[] photoBytes, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<YandexRankedItem>> RerankFramesAsync(
        FaceAnalysisResult analysis,
        GlassesCategory category,
        IReadOnlyList<FrameRecommendation> items,
        CancellationToken cancellationToken = default);
}

public sealed record YandexFaceAnalysis(
    string? FaceShape,
    string? EyeSet,
    string? Width,
    string[]? RecommendedShapes,
    string[]? AvoidShapes,
    double Confidence,
    bool? FaceDetected = null,
    string? Framing = null,
    bool? FaceComplete = null,
    YandexFaceBox? FaceBox = null);

public sealed record YandexFaceBox(double Left, double Top, double Width, double Height);

public sealed record YandexRankedItem(
    string? Sku,
    int Score,
    string? Reason);

internal sealed record YandexRankedItemsResponse(
    YandexRankedItem[]? Items);
