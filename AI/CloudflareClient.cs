using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HeltonAgent.Data.Repositories;

namespace HeltonAgent.AI;

public sealed class CloudflareClient : IAiProvider
{
    private readonly HttpClient _httpClient;
    private readonly string _model;

    public CloudflareClient(string accountId, string apiToken, string model)
    {
        if (string.IsNullOrWhiteSpace(accountId))
            throw new ArgumentException("Account ID da Cloudflare não informado.");

        if (string.IsNullOrWhiteSpace(apiToken))
            throw new ArgumentException("API Token da Cloudflare não informado.");

        if (string.IsNullOrWhiteSpace(model))
            throw new ArgumentException("Modelo Cloudflare não informado.");

        _model = model;

        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(
                $"https://api.cloudflare.com/client/v4/accounts/{accountId.Trim()}/"),
            Timeout = TimeSpan.FromMinutes(3)
        };

        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", apiToken);
    }

    public async Task<string> ChatAsync(List<MessageRecord> messages)
    {
        var request = new
        {
            messages = messages.Select(m => new
            {
                role = m.Role,
                content = m.Content
            }).ToArray()
        };

        using var response = await _httpClient.PostAsJsonAsync(
            $"ai/run/{_model}", request);

        string json = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(
                $"Cloudflare HTTP {(int)response.StatusCode}: {json}");

        using var document = JsonDocument.Parse(json);

        return document.RootElement
            .GetProperty("result")
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? "";
    }

    public async Task<ChatResponse> ChatWithToolsAsync(
        List<ChatMessage> messages,
        List<ToolDefinition> tools)
    {
        var request = new
        {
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
            $"ai/run/{_model}", request);

        string json = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(
                $"Cloudflare HTTP {(int)response.StatusCode}: {json}");

        using var document = JsonDocument.Parse(json);

        JsonElement message = document.RootElement
            .GetProperty("result")
            .GetProperty("choices")[0]
            .GetProperty("message");

        var result = new ChatResponse();

        if (message.TryGetProperty("content", out var content) &&
            content.ValueKind == JsonValueKind.String)
        {
            result.Content = content.GetString() ?? "";
        }

        if (message.TryGetProperty("tool_calls", out var calls) &&
            calls.ValueKind == JsonValueKind.Array)
        {
            foreach (var call in calls.EnumerateArray())
            {
                var function = call.GetProperty("function");
                var arguments = function.GetProperty("arguments");

                using var argsDocument = arguments.ValueKind == JsonValueKind.String
                    ? JsonDocument.Parse(arguments.GetString() ?? "{}")
                    : JsonDocument.Parse(arguments.GetRawText());

                result.ToolCalls.Add(new ToolCall
                {
                    Id = call.TryGetProperty("id", out var id)
                        ? id.GetString() ?? Guid.NewGuid().ToString()
                        : Guid.NewGuid().ToString(),
                    Name = function.GetProperty("name").GetString() ?? "",
                    Arguments = argsDocument.RootElement.Clone()
                });
            }
        }

        return result;
    }

    public void Dispose() => _httpClient.Dispose();
}
