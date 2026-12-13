using System.Net.Http.Json;
using System.Text.Json;

namespace HeltonAgent.AI;

public sealed class OllamaClient : IAiProvider
{
    private readonly HttpClient _httpClient;
    private readonly string _model;

    public OllamaClient(string baseUrl, string model)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new ArgumentException("Endereço do Ollama não informado.");

        if (string.IsNullOrWhiteSpace(model))
            throw new ArgumentException("Modelo Ollama não informado.");

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp &&
             uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("Endereço do Ollama inválido.");
        }

        _model = model;

        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromMinutes(5)
        };
    }

    public async Task<string> ChatAsync(string message)
    {
        var response = await ChatWithToolsAsync(
            new List<ChatMessage>
            {
                new() { Role = "user", Content = message }
            },
            new List<ToolDefinition>());

        return response.Content;
    }

    public async Task<ChatResponse> ChatWithToolsAsync(
        List<ChatMessage> messages,
        List<ToolDefinition> tools)
    {
        var ollamaMessages = messages.Select(message => new
        {
            role = message.Role,
            content = message.Content ?? "",
            tool_calls = message.Role == "assistant"
                ? message.ToolCalls?.Select(call => new
                {
                    function = new
                    {
                        name = call.Function.Name,
                        arguments = ParseArguments(call.Function.Arguments)
                    }
                }).ToArray()
                : null
        }).ToArray();

        var ollamaTools = tools.Select(tool => new
        {
            type = "function",
            function = new
            {
                name = tool.Name,
                description = tool.Description,
                parameters = tool.Parameters
            }
        }).ToArray();

        var request = new
        {
            model = _model,
            messages = ollamaMessages,
            tools = ollamaTools,
            stream = false
        };

        using var response = await _httpClient.PostAsJsonAsync(
            "api/chat", request);

        string json = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(
                $"Ollama HTTP {(int)response.StatusCode}: {json}");

        using var document = JsonDocument.Parse(json);

        if (!document.RootElement.TryGetProperty(
            "message", out var messageElement))
        {
            throw new InvalidOperationException(
                "Resposta do Ollama não contém a mensagem esperada.");
        }

        var result = new ChatResponse();

        if (messageElement.TryGetProperty("content", out var content))
            result.Content = content.GetString() ?? "";

        if (messageElement.TryGetProperty("tool_calls", out var calls) &&
            calls.ValueKind == JsonValueKind.Array)
        {
            foreach (var call in calls.EnumerateArray())
            {
                if (!call.TryGetProperty("function", out var function))
                    continue;

                string name = function.GetProperty("name").GetString() ?? "";

                if (string.IsNullOrWhiteSpace(name))
                    continue;

                JsonElement arguments = function.TryGetProperty(
                    "arguments", out var args)
                    ? args.Clone()
                    : JsonDocument.Parse("{}").RootElement.Clone();

                result.ToolCalls.Add(new ToolCall
                {
                    Id = Guid.NewGuid().ToString(),
                    Name = name,
                    Arguments = arguments
                });
            }
        }

        return result;
    }

    private static JsonElement ParseArguments(string arguments)
    {
        using var document = JsonDocument.Parse(
            string.IsNullOrWhiteSpace(arguments) ? "{}" : arguments);

        return document.RootElement.Clone();
    }

    public void Dispose() => _httpClient.Dispose();
}
