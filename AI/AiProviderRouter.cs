using HeltonAgent.AI.Repositories;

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

        if (activeId is null)
        {
            throw new InvalidOperationException(
                "Nenhum modelo ativo. Configure um provedor usando /modelo.");
        }

        var model = await _repository.GetModelAsync(activeId.Value)
            ?? throw new InvalidOperationException(
                "O modelo ativo não foi encontrado. Configure novamente em /modelo.");

        var provider = await _repository.GetProviderAsync(model.ProviderId)
            ?? throw new InvalidOperationException(
                "O provedor do modelo não foi encontrado.");

        using IAiProvider client = provider.ProviderType.ToLowerInvariant() switch
        {
            "cloudflare" => new CloudflareClient(
                provider.BaseUrl,
                provider.ApiKey,
                model.ModelName),

            "ollama" => new OllamaClient(
                provider.BaseUrl,
                model.ModelName),

            _ => throw new NotSupportedException(
                $"Provedor não suportado nesta versão: {provider.ProviderType}")
        };

        return await client.ChatWithToolsAsync(messages, tools);
    }

    public void Dispose()
    {
    }
}
