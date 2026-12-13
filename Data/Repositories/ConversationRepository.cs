
using Microsoft.Data.Sqlite;

namespace HeltonAgent.Data.Repositories;

public class ConversationRepository
{
    private readonly string _connectionString;

    public ConversationRepository()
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

    public async Task<int> CreateAsync(string title)
    {
        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO Conversations (Title, CreatedAt)
            VALUES ($title, $createdAt);

            SELECT last_insert_rowid();
            """;

        command.Parameters.AddWithValue("$title", title);
        command.Parameters.AddWithValue(
            "$createdAt",
            DateTime.UtcNow.ToString("O")
        );

        var result = await command.ExecuteScalarAsync();

        return Convert.ToInt32(result);
    }

    public async Task<List<ConversationRecord>> GetAllAsync()
    {
        var conversations = new List<ConversationRecord>();

        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Id, Title, CreatedAt
            FROM Conversations
            ORDER BY Id DESC;
            """;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            conversations.Add(new ConversationRecord
            {
                Id = reader.GetInt32(0),
                Title = reader.GetString(1),
                CreatedAt = reader.GetString(2)
            });
        }

        return conversations;
    }

    public async Task DeleteAsync(int id)
{
    await using var connection =
        new SqliteConnection(_connectionString);

    await connection.OpenAsync();

    await using var command = connection.CreateCommand();

    command.CommandText = """
        PRAGMA foreign_keys = ON;

        DELETE FROM Conversations
        WHERE Id = $id;
        """;

    command.Parameters.AddWithValue("$id", id);

    await command.ExecuteNonQueryAsync();
}

    public async Task<ConversationRecord?> GetLastAsync()
{
    await using var connection =
        new SqliteConnection(_connectionString);

    await connection.OpenAsync();

    await using var command = connection.CreateCommand();

    command.CommandText = """
        SELECT Id, Title, CreatedAt
        FROM Conversations
        ORDER BY Id DESC
        LIMIT 1;
        """;

    await using var reader = await command.ExecuteReaderAsync();

    if (!await reader.ReadAsync())
        return null;

    return new ConversationRecord
    {
        Id = reader.GetInt32(0),
        Title = reader.GetString(1),
        CreatedAt = reader.GetString(2)
    };
}



    public async Task UpdateTitleAsync(int id, string newTitle)
{
    await using var connection =
        new SqliteConnection(_connectionString);

    await connection.OpenAsync();

    await using var command = connection.CreateCommand();

    command.CommandText = """
        UPDATE Conversations
        SET Title = $title
        WHERE Id = $id;
        """;

    command.Parameters.AddWithValue("$title", newTitle);
    command.Parameters.AddWithValue("$id", id);

    await command.ExecuteNonQueryAsync();
}

}

public class ConversationRecord
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string CreatedAt { get; set; } = "";
}
