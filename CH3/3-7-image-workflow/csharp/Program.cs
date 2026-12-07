#pragma warning disable OPENAI001
using System.ClientModel;
using System.ClientModel.Primitives;
using System.Text.Json;
using OpenAI;
using OpenAI.Images;
using OpenAI.Responses;

string apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")
    ?? throw new InvalidOperationException("OPENAI_API_KEY is required.");
string model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-5.6-luna";
string projectDirectory = FindProjectDirectory("Chapter37.csproj");
string imagePath = Path.GetFullPath(Path.Combine(
    projectDirectory,
    "../../../assets/dashboard-input.png"));
string generatedPath = Path.Combine(projectDirectory, "dashboard-generated.png");
string editedPath = Path.Combine(projectDirectory, "dashboard-edited.png");

string FindProjectDirectory(string projectFile)
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory);
         directory is not null;
         directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, projectFile)))
        {
            return directory.FullName;
        }
    }
    throw new DirectoryNotFoundException($"找不到 {projectFile} 所在的專案資料夾。");
}

async Task SavePngAsync(GeneratedImage image, string path)
{
    byte[] bytes = image.ImageBytes.ToArray();
    byte[] signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    if (bytes.Length < signature.Length || !bytes.AsSpan(0, 8).SequenceEqual(signature))
    {
        throw new InvalidOperationException("Image API 沒有回傳有效的 PNG bytes。");
    }
    await File.WriteAllBytesAsync(path, bytes);
}

bool IsModerationBlocked(ClientResultException error)
{
    PipelineResponse? response = error.GetRawResponse();
    if (response is null)
    {
        return false;
    }

    try
    {
        using JsonDocument body = JsonDocument.Parse(response.Content.ToString());
        return body.RootElement.TryGetProperty("error", out JsonElement errorObject)
            && errorObject.TryGetProperty("code", out JsonElement code)
            && code.GetString() == "moderation_blocked";
    }
    catch (JsonException)
    {
        return false;
    }
    catch (InvalidOperationException)
    {
        return false;
    }
}

string GetRequestId(ClientResultException error)
{
    PipelineResponse? response = error.GetRawResponse();
    return response is not null
        && response.Headers.TryGetValue("x-request-id", out string? requestId)
        && !string.IsNullOrWhiteSpace(requestId)
            ? requestId
            : "unknown";
}

async Task<GeneratedImage> RunImageRequestAsync(
    Func<Task<ClientResult<GeneratedImage>>> operation)
{
    try
    {
        ClientResult<GeneratedImage> result = await operation();
        return result.Value;
    }
    catch (ClientResultException error) when (IsModerationBlocked(error))
    {
        throw new InvalidOperationException(
            "圖片請求被安全檢查阻擋，請修改提示或輸入圖片。"
            + $"request_id={GetRequestId(error)}",
            error);
    }
}

Console.WriteLine($"vision_model={model}");
Console.WriteLine("image_model=gpt-image-2");
Console.WriteLine();

ResponsesClient responsesClient = new(apiKey);
CreateResponseOptions visionOptions = new()
{
    Model = model,
    Instructions = "請使用臺灣繁體中文，不要使用簡體中文。",
    ReasoningOptions = new ResponseReasoningOptions
    {
        ReasoningEffortLevel = ResponseReasoningEffortLevel.Low,
    },
    MaxOutputTokenCount = 1000,
};
visionOptions.InputItems.Add(ResponseItem.CreateUserMessageItem(
[
    ResponseContentPart.CreateInputTextPart(
        "請列出這張 dashboard 最需要優先修正的三個 UI 問題。"),
    ResponseContentPart.CreateInputImagePart(
        BinaryData.FromBytes(
            await File.ReadAllBytesAsync(imagePath),
            "image/png"),
        ResponseImageDetailLevel.High),
]));

ResponseResult vision = await responsesClient.CreateResponseAsync(visionOptions);
if (vision.Status != ResponseStatus.Completed)
{
    string reason = vision.IncompleteStatusDetails?.Reason?.ToString() ?? "unknown";
    throw new InvalidOperationException($"圖像理解回應未完成：{vision.Status} ({reason})");
}

Console.WriteLine("VISION ANALYSIS");
Console.WriteLine(vision.GetOutputText());

OpenAIClientOptions imageClientOptions = new()
{
    RetryPolicy = new ClientRetryPolicy(2),
};
ImageClient imageClient = new(
    "gpt-image-2",
    new ApiKeyCredential(apiKey),
    imageClientOptions);
GeneratedImage generated = await RunImageRequestAsync(() => imageClient.GenerateImageAsync(
    "A clean light-theme SaaS analytics dashboard mockup for an AI developer tutorial. Use charts, metric tiles and a left sidebar. Use blank geometric placeholders for all labels. Do not render letters, words, numbers, logos, symbols or ideograms anywhere in the image.",
    new ImageGenerationOptions
    {
        Quality = GeneratedImageQuality.LowQuality,
        Size = GeneratedImageSize.W1024xH1024,
    },
    CancellationToken.None));
await SavePngAsync(generated, generatedPath);

GeneratedImage edited = await RunImageRequestAsync(() => imageClient.GenerateImageEditAsync(
    generatedPath,
    "Keep the dashboard layout. Change the accent color to emerald green, increase chart contrast, and make the three top metric tiles more prominent. Keep every label as a blank shape. Do not add any letters, words, numbers, logos, symbols or ideograms.",
    new ImageEditOptions
    {
        Quality = GeneratedImageQuality.LowQuality,
        Size = GeneratedImageSize.W1024xH1024,
    }));
await SavePngAsync(edited, editedPath);

Console.WriteLine();
Console.WriteLine($"generated={Path.GetFileName(generatedPath)}");
Console.WriteLine($"edited={Path.GetFileName(editedPath)}");
