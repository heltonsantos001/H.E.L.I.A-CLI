using Microsoft.Data.Sqlite;
using HeltonAgent.AI.Models;
using HeltonAgent.AI.Security;

namespace HeltonAgent.AI.Repositories;

public sealed class AiProviderRepository
{
    private readonly string _connectionString;
    private readonly CredentialVault _vault;

    public AiProviderRepository(CredentialVault vault)
    {
        _vault = vault;

        string folder = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "Helia");

        _connectionString =
            $"Data Source={Path.Combine(folder, "helia.db")}";
    }

    public async Task<int> AddProviderAsync(
        string name,
        string providerType,
        string baseUrl,
        string apiKey)
    {
        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO AiProviders
                (Name, ProviderType, BaseUrl, EncryptedApiKey, CreatedAt)
            VALUES
                ($name, $type, $url, $key, $created);

            SELECT last_insert_rowid();
            """;

        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$type", providerType);
        command.Parameters.AddWithValue("$url", baseUrl);
        command.Parameters.AddWithValue(
            "$key",
            string.IsNullOrEmpty(apiKey) ? "" : _vault.Encrypt(apiKey));
        command.Parameters.AddWithValue("$created", DateTime.UtcNow.ToString("O"));

        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task<int> AddModelAsync(
        int providerId,
        string modelName,
        string displayName)
    {
        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO AiModels
                (ProviderId, ModelName, DisplayName, CreatedAt)
            VALUES
                ($provider, $model, $display, $created);

            SELECT last_insert_rowid();
            """;

        command.Parameters.AddWithValue("$provider", providerId);
        command.Parameters.AddWithValue("$model", modelName);
        command.Parameters.AddWithValue("$display", displayName);
        command.Parameters.AddWithValue("$created", DateTime.UtcNow.ToString("O"));

        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task<List<AiModelRecord>> GetModelsAsync()
    {
        var models = new List<AiModelRecord>();

        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT
                m.Id, m.ProviderId, m.ModelName, m.DisplayName,
                p.Name, p.ProviderType, p.BaseUrl
            FROM AiModels m
            INNER JOIN AiProviders p ON p.Id = m.ProviderId
            ORDER BY m.Id;
            """;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            models.Add(new AiModelRecord
            {
                Id = reader.GetInt32(0),
                ProviderId = reader.GetInt32(1),
                ModelName = reader.GetString(2),
                DisplayName = reader.GetString(3),
                ProviderName = reader.GetString(4),
                ProviderType = reader.GetString(5),
                BaseUrl = reader.GetString(6)
            });
        }

        return models;
    }

    public async Task<AiModelRecord?> GetModelAsync(int modelId)
    {
        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT
                m.Id, m.ProviderId, m.ModelName, m.DisplayName,
                p.Name, p.ProviderType, p.BaseUrl
            FROM AiModels m
            INNER JOIN AiProviders p ON p.Id = m.ProviderId
            WHERE m.Id = $id;
            """;

        command.Parameters.AddWithValue("$id", modelId);

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return null;

        return new AiModelRecord
        {
            Id = reader.GetInt32(0),
            ProviderId = reader.GetInt32(1),
            ModelName = reader.GetString(2),
            DisplayName = reader.GetString(3),
            ProviderName = reader.GetString(4),
            ProviderType = reader.GetString(5),
            BaseUrl = reader.GetString(6)
        };
    }

    public async Task<AiProviderRecord?> GetProviderAsync(int providerId)
    {
        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Id, Name, ProviderType, BaseUrl, EncryptedApiKey
            FROM AiProviders
            WHERE Id = $id;
            """;

        command.Parameters.AddWithValue("$id", providerId);

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return null;

        string encryptedKey = reader.GetString(4);

        return new AiProviderRecord
        {
            Id = reader.GetInt32(0),
            Name = reader.GetString(1),
            ProviderType = reader.GetString(2),
            BaseUrl = reader.GetString(3),
            ApiKey = string.IsNullOrEmpty(encryptedKey)
                ? ""
                : _vault.Decrypt(encryptedKey)
        };
    }

    public async Task SetActiveModelAsync(int modelId)
    {
        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO AiSettings (SettingKey, SettingValue)
            SELECT 'ActiveModelId', CAST(Id AS TEXT)
            FROM AiModels
            WHERE Id = $id
            ON CONFLICT(SettingKey)
            DO UPDATE SET SettingValue = excluded.SettingValue;
            """;

        command.Parameters.AddWithValue("$id", modelId);

        int affected = await command.ExecuteNonQueryAsync();

        if (affected == 0)
            throw new InvalidOperationException("Modelo não encontrado.");
    }

    public async Task<int?> GetActiveModelIdAsync()
    {
        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT SettingValue
            FROM AiSettings
            WHERE SettingKey = 'ActiveModelId';
            """;

        var result = await command.ExecuteScalarAsync();

        if (result is null || result == DBNull.Value)
            return null;

        return int.TryParse(result.ToString(), out int id)
            ? id
            : null;
    }

    public async Task DeleteModelAsync(int modelId)
    {
        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var transaction = await connection.BeginTransactionAsync();

        await using (var settings = connection.CreateCommand())
        {
            settings.Transaction = (SqliteTransaction)transaction;
            settings.CommandText = """
                DELETE FROM AiSettings
                WHERE SettingKey = 'ActiveModelId'
                  AND SettingValue = $id;
                """;
            settings.Parameters.AddWithValue("$id", modelId);
            await settings.ExecuteNonQueryAsync();
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = (SqliteTransaction)transaction;
            command.CommandText = "DELETE FROM AiModels WHERE Id = $id;";
            command.Parameters.AddWithValue("$id", modelId);
            await command.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
    }

    public async Task DeleteProviderAsync(int providerId)
    {
        await using var connection =
            new SqliteConnection(_connectionString);

        await connection.OpenAsync();

        await using var transaction = await connection.BeginTransactionAsync();

        await using (var settings = connection.CreateCommand())
        {
            settings.Transaction = (SqliteTransaction)transaction;
            settings.CommandText = """
                DELETE FROM AiSettings
                WHERE SettingKey = 'ActiveModelId'
                  AND SettingValue IN (
                      SELECT CAST(Id AS TEXT)
                      FROM AiModels
                      WHERE ProviderId = $id
                  );
                """;
            settings.Parameters.AddWithValue("$id", providerId);
            await settings.ExecuteNonQueryAsync();
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = (SqliteTransaction)transaction;
            command.CommandText = "DELETE FROM AiProviders WHERE Id = $id;";
            command.Parameters.AddWithValue("$id", providerId);
            await command.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
    }

    public async Task<List<AiModelRecord>> GetRoutableModelsAsync()
    {
        var models = await GetModelsAsync();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        foreach (var model in models)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT OR IGNORE INTO AiModelRoutes
                    (ModelId, Enabled, Priority, IsFree)
                VALUES ($id, 0, 100, 0);
                """;
            command.Parameters.AddWithValue("$id", model.Id);
            await command.ExecuteNonQueryAsync();
        }

        return models;
    }

    public async Task SetModelRouteAsync(
        int modelId,
        bool enabled,
        int priority,
        bool isFree)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO AiModelRoutes
                (ModelId, Enabled, Priority, IsFree)
            SELECT Id, $enabled, $priority, $free
            FROM AiModels
            WHERE Id = $id
            ON CONFLICT(ModelId) DO UPDATE SET
                Enabled = excluded.Enabled,
                Priority = excluded.Priority,
                IsFree = excluded.IsFree;
            """;

        command.Parameters.AddWithValue("$id", modelId);
        command.Parameters.AddWithValue("$enabled", enabled ? 1 : 0);
        command.Parameters.AddWithValue("$priority", priority);
        command.Parameters.AddWithValue("$free", isFree ? 1 : 0);

        if (await command.ExecuteNonQueryAsync() == 0)
            throw new InvalidOperationException("Modelo não encontrado.");
    }

    public async Task<List<AiModelRecord>> GetEnabledRoutesAsync()
    {
        var models = new List<AiModelRecord>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                m.Id, m.ProviderId, m.ModelName, m.DisplayName,
                p.Name, p.ProviderType, p.BaseUrl
            FROM AiModelRoutes r
            INNER JOIN AiModels m ON m.Id = r.ModelId
            INNER JOIN AiProviders p ON p.Id = m.ProviderId
            WHERE r.Enabled = 1
            ORDER BY r.IsFree DESC, r.Priority ASC, m.Id ASC;
            """;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            models.Add(new AiModelRecord
            {
                Id = reader.GetInt32(0),
                ProviderId = reader.GetInt32(1),
                ModelName = reader.GetString(2),
                DisplayName = reader.GetString(3),
                ProviderName = reader.GetString(4),
                ProviderType = reader.GetString(5),
                BaseUrl = reader.GetString(6)
            });
        }

        return models;
    }

    public async Task<List<(AiModelRecord Model, bool Enabled, int Priority, bool IsFree)>> GetModelRoutesAsync()
    {
        await GetRoutableModelsAsync();

        var routes = new List<(AiModelRecord, bool, int, bool)>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                m.Id, m.ProviderId, m.ModelName, m.DisplayName,
                p.Name, p.ProviderType, p.BaseUrl,
                r.Enabled, r.Priority, r.IsFree
            FROM AiModelRoutes r
            INNER JOIN AiModels m ON m.Id = r.ModelId
            INNER JOIN AiProviders p ON p.Id = m.ProviderId
            ORDER BY r.Priority ASC, m.Id ASC;
            """;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var model = new AiModelRecord
            {
                Id = reader.GetInt32(0),
                ProviderId = reader.GetInt32(1),
                ModelName = reader.GetString(2),
                DisplayName = reader.GetString(3),
                ProviderName = reader.GetString(4),
                ProviderType = reader.GetString(5),
                BaseUrl = reader.GetString(6)
            };

            routes.Add((
                model,
                reader.GetInt32(7) == 1,
                reader.GetInt32(8),
                reader.GetInt32(9) == 1
            ));
        }

        return routes;
    }

    public async Task<string> GetRoutingStrategyAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT SettingValue
            FROM AiSettings
            WHERE SettingKey = 'RoutingStrategy';
            """;

        var result = await command.ExecuteScalarAsync();

        return result?.ToString() ?? "active";
    }

    public async Task SetRoutingStrategyAsync(string strategy)
    {
        if (strategy is not ("active" or "free" or "priority"))
            throw new ArgumentException("Estratégia de roteamento inválida.");

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO AiSettings (SettingKey, SettingValue)
            VALUES ('RoutingStrategy', $strategy)
            ON CONFLICT(SettingKey)
            DO UPDATE SET SettingValue = excluded.SettingValue;
            """;

        command.Parameters.AddWithValue("$strategy", strategy);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<bool> IsModelFreeAsync(int modelId)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT IsFree
            FROM AiModelRoutes
            WHERE ModelId = $id;
            """;
        command.Parameters.AddWithValue("$id", modelId);

        var result = await command.ExecuteScalarAsync();
        return result != null && Convert.ToInt32(result) == 1;
    }


    public async Task SetLastUsedModelAsync(int modelId)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO AiSettings (SettingKey, SettingValue)
            VALUES ('LastUsedModelId', $id)
            ON CONFLICT(SettingKey)
            DO UPDATE SET SettingValue = excluded.SettingValue;
            """;

        command.Parameters.AddWithValue("$id", modelId);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<int?> GetLastUsedModelIdAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT SettingValue
            FROM AiSettings
            WHERE SettingKey = 'LastUsedModelId';
            """;

        var result = await command.ExecuteScalarAsync();

        if (result is null || result == DBNull.Value)
            return null;

        return int.TryParse(result.ToString(), out int id) ? id : null;
    }

}
