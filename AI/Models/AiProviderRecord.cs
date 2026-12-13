namespace HeltonAgent.AI.Models;

public sealed class AiProviderRecord
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ProviderType { get; set; } = "";
    public string BaseUrl { get; set; } = "";
    public string ApiKey { get; set; } = "";
}

public sealed class AiModelRecord
{
    public int Id { get; set; }
    public int ProviderId { get; set; }
    public string ModelName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string ProviderName { get; set; } = "";
    public string ProviderType { get; set; } = "";
    public string BaseUrl { get; set; } = "";
}

public sealed class ActiveAiModel
{
    public int ModelId { get; set; }
}
