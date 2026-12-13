namespace HeltonAgent.Core;

public class ConversationHistory
{
    private readonly List<Message> _messages = new();

    public ConversationHistory()
    {
        _messages.Add(new Message
        {
            Role = "system",
            Content = "Você é o Helton Agent, um assistente de programação. Responda em português, com clareza e objetividade."
        });
    }

    public void AddUserMessage(string content)
    {
        _messages.Add(new Message
        {
            Role = "user",
            Content = content
        });
    }

    public void AddAssistantMessage(string content)
    {
        _messages.Add(new Message
        {
            Role = "assistant",
            Content = content
        });
    }

    public List<Message> GetMessages()
    {
        return _messages;
    }
}

public class Message
{
    public string Role { get; set; } = "";
    public string Content { get; set; } = "";
}
