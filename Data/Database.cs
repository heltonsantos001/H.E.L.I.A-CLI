
using Microsoft.Data.Sqlite;

namespace HeltonAgent.Data;

public class Database
{
    private readonly string _connectionString;

    public Database()
    {
        string folder = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData
            ),
            "Helia"
        );

        Directory.CreateDirectory(folder);

        string databasePath = Path.Combine(folder, "helia.db");

        _connectionString = $"Data Source={databasePath}";
    }

    public async Task InitializeAsync()
    {
        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            PRAGMA foreign_keys = ON;

            CREATE TABLE IF NOT EXISTS Conversations (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Title TEXT NOT NULL,
                CreatedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS Messages (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ConversationId INTEGER NOT NULL,
                Role TEXT NOT NULL,
                Content TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,

                FOREIGN KEY (ConversationId)
                    REFERENCES Conversations(Id)
                    ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS IX_Messages_ConversationId
            ON Messages(ConversationId);

            CREATE TABLE IF NOT EXISTS AiProviders (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                ProviderType TEXT NOT NULL,
                BaseUrl TEXT,
                EncryptedApiKey TEXT,
                CreatedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS AiModels (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ProviderId INTEGER NOT NULL,
                ModelName TEXT NOT NULL,
                DisplayName TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                FOREIGN KEY (ProviderId)
                    REFERENCES AiProviders(Id)
                    ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS AiSettings (
                SettingKey TEXT PRIMARY KEY,
                SettingValue TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS AiModelRoutes (
                ModelId INTEGER PRIMARY KEY,
                Enabled INTEGER NOT NULL DEFAULT 0,
                Priority INTEGER NOT NULL DEFAULT 100,
                IsFree INTEGER NOT NULL DEFAULT 0,

                FOREIGN KEY (ModelId)
                    REFERENCES AiModels(Id)
                    ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS IX_AiModels_ProviderId
            ON AiModels(ProviderId);
            """;

        await command.ExecuteNonQueryAsync();
    }
}
