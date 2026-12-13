using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace HeltonAgent.AI;

public sealed class OpenAiCompatibleClient : IAiProvider
{
    private readonly HttpClient _httpClient;
    private readonly string _model;

    public OpenAiCompatibleClient(
        string baseUrl,
        string model,
        string? apiKey = null)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new ArgumentException("Endpoint não informado.");

        if (string.IsNullOrWhiteSpace(model))
            throw new ArgumentException("Modelo não informado.");

        _model = model;

        string normalizedUrl = baseUrl.TrimEnd('/') + "/";

        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(normalizedUrl),
            Timeout = TimeSpan.FromMinutes(5)
        };

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", apiKey);
        }
    }

    public async Task<ChatResponse> ChatWithToolsAsync(
        List<ChatMessage> messages,
        List<ToolDefinition> tools)
    {
        var request = new
        {
            model = _model,
            messages,
            tools = tools.Select(tool => new
            {
                type = "function",
                function = new
                {
                    name = tool.Name,
                    description = tool.Description,
                    parameters = tool.Parameters
                }
            }).ToArray(),
            tool_choice = "auto"
        };

        using var response = await _httpClient.PostAsJsonAsync(
            "chat/completions",
            request
        );

        string json = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"API HTTP {(int)response.StatusCode}: {json}"
            );
        }

        using JsonDocument document = JsonDocument.Parse(json);

        JsonElement root = document.RootElement;

        if (!root.TryGetProperty("choices", out JsonElement choices) ||
            choices.ValueKind != JsonValueKind.Array ||
            choices.GetArrayLength() == 0)
        {
            throw new InvalidOperationException(
                "A API não retornou nenhuma resposta válida."
            );
        }

        JsonElement message = choices[0].GetProperty("message");

        var result = new ChatResponse();

        if (message.TryGetProperty("content", out JsonElement content))
        {
            result.Content = content.ValueKind switch
            {
                JsonValueKind.String => content.GetString() ?? "",
                JsonValueKind.Null => "",
                _ => content.GetRawText()
            };
        }

        if (message.TryGetProperty(
            "tool_calls", out JsonElement calls) &&
            calls.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement call in calls.EnumerateArray())
            {
                JsonElement function = call.GetProperty("function");
                JsonElement arguments = function.GetProperty("arguments");

                string argumentsJson =
                    arguments.ValueKind == JsonValueKind.String
                        ? arguments.GetString() ?? "{}"
                        : arguments.GetRawText();

                using JsonDocument argumentsDocument =
                    JsonDocument.Parse(argumentsJson);

                result.ToolCalls.Add(new ToolCall
                {
                    Id = call.GetProperty("id").GetString() ?? "",
                    Name = function.GetProperty("name").GetString() ?? "",
                    Arguments = argumentsDocument.RootElement.Clone()
                });
            }
        }

        return result;
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}
