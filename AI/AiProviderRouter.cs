using HeltonAgent.AI.Repositories;
using HeltonAgent.AI.Models;
using System.Net;

namespace HeltonAgent.AI;

public sealed class AiProviderRouter : IAiProvider
{
    private readonly AiProviderRepository _repository;

    public AiProviderRouter(AiProviderRepository repository)
    {
        _repository = repository;
    }

    public async Task<ChatResponse> ChatWithToolsAsync(
        List<ChatMessage> messages,
        List<ToolDefinition> tools)
    {
        int? activeId = await _repository.GetActiveModelIdAsync();
        string strategy = await _repository.GetRoutingStrategyAsync();
        var routes = await _repository.GetModelRoutesAsync();
        var candidates = new List<AiModelRecord>();

        AiModelRecord? activeModel = null;

        if (activeId.HasValue)
        {
            activeModel = await _repository.GetModelAsync(activeId.Value);

            if (activeModel == null)
                throw new InvalidOperationException(
                    "O modelo ativo não foi encontrado.");
        }

        var enabledRoutes = routes.Where(route => route.Enabled);

        IEnumerable<AiModelRecord> orderedRoutes = strategy switch
        {
            "free" => enabledRoutes
                .OrderByDescending(route => route.IsFree)
                .ThenBy(route => route.Priority)
                .ThenBy(route => route.Model.Id)
                .Select(route => route.Model),

            "priority" => enabledRoutes
                .OrderBy(route => route.Priority)
                .ThenBy(route => route.Model.Id)
                .Select(route => route.Model),

            _ => enabledRoutes
                .OrderByDescending(route => route.IsFree)
                .ThenBy(route => route.Priority)
                .ThenBy(route => route.Model.Id)
                .Select(route => route.Model)
        };

        // O modelo ativado sempre tem prioridade.
        if (activeModel != null)
            candidates.Add(activeModel);

        // As rotas habilitadas são utilizadas como fallback.
        foreach (var model in orderedRoutes)
        {
            if (candidates.All(candidate => candidate.Id != model.Id))
                candidates.Add(model);
        }

        if (candidates.Count == 0)
            throw new InvalidOperationException(
                "Nenhum modelo configurado. Ative um modelo ou habilite rotas.");

        var errors = new List<string>();

        foreach (var model in candidates)
        {
            try
            {
                var provider = await _repository.GetProviderAsync(
                    model.ProviderId);

                if (provider == null)
                    throw new InvalidOperationException(
                        $"Provedor não encontrado: {model.ProviderName}");

                using IAiProvider client = CreateClient(provider, model);

                var response = await client.ChatWithToolsAsync(messages, tools);

                await _repository.SetLastUsedModelAsync(model.Id);

                return response;
            }
            catch (Exception ex)
            {
                errors.Add($"{model.DisplayName}: {ex.Message}");
            }
        }

        throw new InvalidOperationException(
            "Todos os modelos disponíveis falharam:\n" +
            string.Join("\n", errors));
    }

    private static IAiProvider CreateClient(
        AiProviderRecord provider,
        AiModelRecord model)
    {
        return provider.ProviderType.ToLowerInvariant() switch
        {
            "cloudflare" => new CloudflareClient(
                provider.BaseUrl,
                provider.ApiKey,
                model.ModelName),

            "ollama" => new OllamaClient(
                provider.BaseUrl,
                model.ModelName),

            "openai-compatible" => new OpenAiCompatibleClient(
                provider.BaseUrl,
                model.ModelName,
                provider.ApiKey),

            "gemini" => new GeminiClient(
                provider.BaseUrl,
                model.ModelName,
                provider.ApiKey),

            _ => throw new NotSupportedException(
                $"Provedor não suportado: {provider.ProviderType}")
        };
    }

    public void Dispose()
    {
    }
}
