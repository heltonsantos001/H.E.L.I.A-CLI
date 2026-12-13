
using Microsoft.Data.Sqlite;

namespace HeltonAgent.Data.Repositories;

public class MessageRepository
{
    private readonly string _connectionString;

    public MessageRepository()
    {
        string folder = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData
            ),
            "Helia"
        );

        string databasePath = Path.Combine(folder, "helia.db");

        _connectionString = $"Data Source={databasePath}";
    }

    public async Task SaveAsync(
        int conversationId,
        string role,
        string content)
    {
        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO Messages
                (ConversationId, Role, Content, CreatedAt)
            VALUES
                ($conversationId, $role, $content, $createdAt);
            """;

        command.Parameters.AddWithValue("$conversationId", conversationId);
        command.Parameters.AddWithValue("$role", role);
        command.Parameters.AddWithValue("$content", content);
        command.Parameters.AddWithValue("$createdAt", DateTime.UtcNow.ToString("O"));

        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<MessageRecord>> GetByConversationAsync(
        int conversationId)
    {
        var messages = new List<MessageRecord>();

        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Id, ConversationId, Role, Content, CreatedAt
            FROM Messages
            WHERE ConversationId = $conversationId
            ORDER BY Id ASC;
            """;

        command.Parameters.AddWithValue("$conversationId", conversationId);

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            messages.Add(new MessageRecord
            {
                Id = reader.GetInt32(0),
                ConversationId = reader.GetInt32(1),
                Role = reader.GetString(2),
                Content = reader.GetString(3),
                CreatedAt = reader.GetString(4)
            });
        }

        return messages;
    }
}

public class MessageRecord
{
    public int Id { get; set; }
    public int ConversationId { get; set; }
    public string Role { get; set; } = "";
    public string Content { get; set; } = "";
    public string CreatedAt { get; set; } = "";
}
