using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace HeltonAgent.AI;

public sealed class GeminiClient : IAiProvider
{
    private readonly HttpClient _http = new();
    private readonly string _endpoint;
    private readonly string _apiKey;

    public GeminiClient(string endpoint, string model, string apiKey)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            throw new ArgumentException("Endpoint Gemini não informado.");

        if (string.IsNullOrWhiteSpace(model))
            throw new ArgumentException("Modelo Gemini não informado.");

        if (string.IsNullOrWhiteSpace(apiKey))
            throw new ArgumentException("API Key Gemini não informada.");

        _apiKey = apiKey;

        _endpoint = endpoint.Contains(":generateContent",
            StringComparison.OrdinalIgnoreCase)
            ? endpoint
            : $"{endpoint.TrimEnd('/')}/models/{Uri.EscapeDataString(model)}:generateContent";

        _http.Timeout = TimeSpan.FromMinutes(5);
    }

    public async Task<ChatResponse> ChatWithToolsAsync(
        List<ChatMessage> messages,
        List<ToolDefinition> tools)
    {
        var request = new JsonObject
        {
            ["contents"] = BuildContents(messages)
        };

        var system = messages.FirstOrDefault(m => m.Role == "system");

        if (!string.IsNullOrWhiteSpace(system?.Content))
        {
            request["systemInstruction"] = new JsonObject
            {
                ["parts"] = new JsonArray
                {
                    new JsonObject { ["text"] = system.Content }
                }
            };
        }

        if (tools.Count > 0)
        {
            var declarations = new JsonArray();

            foreach (var tool in tools)
            {
                var parameters = JsonSerializer.SerializeToNode(
                    tool.Parameters);

                NormalizeSchema(parameters);

                declarations.Add(new JsonObject
                {
                    ["name"] = tool.Name,
                    ["description"] = tool.Description,
                    ["parameters"] = parameters
                });
            }

            request["tools"] = new JsonArray
            {
                new JsonObject
                {
                    ["functionDeclarations"] = declarations
                }
            };
        }

        using var httpRequest = new HttpRequestMessage(
            HttpMethod.Post, _endpoint);

        httpRequest.Headers.TryAddWithoutValidation(
            "x-goog-api-key", _apiKey);

        httpRequest.Content = new StringContent(
            request.ToJsonString(),
            Encoding.UTF8,
            "application/json");

        using var response = await _http.SendAsync(httpRequest);
        string json = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(
                $"Gemini HTTP {(int)response.StatusCode}: {json}");

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (!root.TryGetProperty("candidates", out var candidates) ||
            candidates.GetArrayLength() == 0)
            throw new InvalidOperationException(
                $"Gemini não retornou candidatos: {json}");

        var candidate = candidates[0];

        if (!candidate.TryGetProperty("content", out var content))
            throw new InvalidOperationException(
                "Gemini retornou resposta sem conteúdo.");

        var result = new ChatResponse();

        if (content.TryGetProperty("parts", out var parts))
        {
            result.ProviderData = parts.GetRawText();

            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("text", out var text))
                    result.Content += text.GetString() ?? "";

                if (part.TryGetProperty("functionCall", out var call))
                {
                    var arguments = call.TryGetProperty("args", out var args)
                        ? args.Clone()
                        : JsonDocument.Parse("{}").RootElement.Clone();

                    result.ToolCalls.Add(new ToolCall
                    {
                        Id = call.TryGetProperty("id", out var id)
                            ? id.GetString() ?? Guid.NewGuid().ToString()
                            : Guid.NewGuid().ToString(),
                        Name = call.GetProperty("name").GetString() ?? "",
                        Arguments = arguments
                    });
                }
            }
        }

        return result;
    }

    private static JsonArray BuildContents(List<ChatMessage> messages)
    {
        var contents = new JsonArray();

        var functionNames = messages
            .Where(m => m.ToolCalls != null)
            .SelectMany(m => m.ToolCalls!)
            .GroupBy(c => c.Id)
            .ToDictionary(g => g.Key, g => g.First().Function.Name);

        for (int i = 0; i < messages.Count; i++)
        {
            var message = messages[i];

            if (message.Role == "system")
                continue;

            if (message.Role == "tool")
            {
                var parts = new JsonArray();

                while (i < messages.Count && messages[i].Role == "tool")
                {
                    var tool = messages[i];
                    var toolId = tool.ToolCallId ?? "";

                    if (!functionNames.TryGetValue(toolId, out var name))
                        throw new InvalidOperationException(
                            $"Ferramenta não identificada no histórico: {toolId}");

                    parts.Add(new JsonObject
                    {
                        ["functionResponse"] = new JsonObject
                        {
                            ["name"] = name,
                            ["response"] = new JsonObject
                            {
                                ["result"] = tool.Content ?? ""
                            }
                        }
                    });

                    i++;
                }

                i--;

                contents.Add(new JsonObject
                {
                    ["role"] = "user",
                    ["parts"] = parts
                });

                continue;
            }

            var messageParts = new JsonArray();

            if (message.Role == "assistant" &&
                !string.IsNullOrWhiteSpace(message.ProviderData))
            {
                var saved = JsonNode.Parse(message.ProviderData) as JsonArray;

                if (saved != null)
                {
                    foreach (var part in saved)
                        messageParts.Add(part?.DeepClone());
                }
            }
            else if (message.Role == "assistant" &&
                     message.ToolCalls?.Count > 0)
            {
                foreach (var call in message.ToolCalls)
                {
                    messageParts.Add(new JsonObject
                    {
                        ["functionCall"] = new JsonObject
                        {
                            ["name"] = call.Function.Name,
                            ["args"] = JsonNode.Parse(call.Function.Arguments)
                                ?? new JsonObject()
                        }
                    });
                }
            }
            else
            {
                messageParts.Add(new JsonObject
                {
                    ["text"] = message.Content ?? ""
                });
            }

            contents.Add(new JsonObject
            {
                ["role"] = message.Role == "assistant" ? "model" : "user",
                ["parts"] = messageParts
            });
        }

        return contents;
    }

    private static void NormalizeSchema(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            string[] unsupported =
            {
                "additionalProperties",
                "$schema",
                "$id",
                "title",
                "default",
                "examples",
                "const"
            };

            foreach (var key in unsupported)
                obj.Remove(key);

            if (obj["type"] is JsonValue type &&
                type.TryGetValue<string>(out var value))
            {
                obj["type"] = value.ToUpperInvariant();
            }

            foreach (var property in obj.ToList())
                NormalizeSchema(property.Value);
        }
        else if (node is JsonArray array)
        {
            foreach (var item in array)
                NormalizeSchema(item);
        }
    }

    public void Dispose() => _http.Dispose();
}
