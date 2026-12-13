using HeltonAgent.AI;

namespace HeltonAgent.AI;

public interface IAiProvider : IDisposable
{
    Task<ChatResponse> ChatWithToolsAsync(
        List<ChatMessage> messages,
        List<ToolDefinition> tools);
}
