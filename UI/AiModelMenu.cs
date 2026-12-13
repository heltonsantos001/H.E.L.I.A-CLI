using System.Text;
using HeltonAgent.AI.Repositories;

namespace HeltonAgent.UI;

public static class AiModelMenu
{
    private const string Reset = "\u001b[0m";
    private const string Cyan = "\u001b[38;5;81m";
    private const string Purple = "\u001b[38;5;141m";
    private const string Gray = "\u001b[38;5;245m";
    private const string White = "\u001b[38;5;255m";
    private const string Green = "\u001b[38;5;114m";

    private static readonly string[] MainOptions =
    {
        "Modelos cadastrados",
        "Adicionar modelo",
        "Ativar modelo",
        "Remover modelo",
        "Voltar"
    };

    public static async Task RunAsync(AiProviderRepository repository)
    {
        while (true)
        {
            int selected = SelectOption(
                "GERENCIAMENTO DE IA",
                MainOptions);

            if (selected < 0 || selected == 4)
                return;

            switch (selected)
            {
                case 0:
                    await ListModelsAsync(repository);
                    Pause();
                    break;

                case 1:
                    await AddModelAsync(repository);
                    Pause();
                    break;

                case 2:
                    await SelectModelAsync(repository);
                    Pause();
                    break;

                case 3:
                    await RemoveModelAsync(repository);
                    Pause();
                    break;
            }
        }
    }

    private static int SelectOption(
        string title,
        IReadOnlyList<string> options)
    {
        if (options.Count == 0)
            return -1;

        int selected = 0;
        int height = options.Count + 4;
        bool firstDraw = true;

        while (true)
        {
            if (!firstDraw)
            {
                Console.Write($"\u001b[{height}A");
                Console.Write("\u001b[J");
            }

            firstDraw = false;

            Console.WriteLine($"  {Purple}{title}{Reset}");
            Console.WriteLine();

            for (int i = 0; i < options.Count; i++)
            {
                string marker = i == selected
                    ? $"{Cyan}  ❯ {Reset}"
                    : "    ";

                string color = i == selected ? White : Gray;

                Console.WriteLine(
                    $"{marker}{color}{options[i]}{Reset}");
            }

            Console.WriteLine();
            Console.WriteLine(
                $"  {Cyan}↑/↓{Reset} Navegar   " +
                $"{Cyan}Enter{Reset} Selecionar   " +
                $"{Gray}Esc{Reset} Voltar");

            Console.Out.Flush();

            var key = Console.ReadKey(true).Key;

            if (key == ConsoleKey.Escape)
            {
                Console.Write($"\u001b[{height}A\u001b[J");
                return -1;
            }

            if (key == ConsoleKey.UpArrow)
                selected = (selected - 1 + options.Count) % options.Count;

            else if (key == ConsoleKey.DownArrow)
                selected = (selected + 1) % options.Count;

            else if (key == ConsoleKey.Enter)
            {
                Console.Write($"\u001b[{height}A\u001b[J");
                return selected;
            }
        }
    }

    private static async Task ListModelsAsync(
        AiProviderRepository repository)
    {
        var models = await repository.GetModelsAsync();
        int? activeId = await repository.GetActiveModelIdAsync();

        Console.WriteLine($"  {Purple}MODELOS CADASTRADOS{Reset}\n");

        if (models.Count == 0)
        {
            Console.WriteLine("  Nenhum modelo cadastrado.");
            return;
        }

        foreach (var model in models)
        {
            bool active = model.Id == activeId;

            Console.WriteLine(
                $"  {Cyan}#{model.Id}{Reset} " +
                $"{White}{model.DisplayName}{Reset}" +
                (active ? $" {Green}● ATIVO{Reset}" : ""));

            Console.WriteLine($"      Modelo: {model.ModelName}");
            Console.WriteLine($"      Provedor: {model.ProviderName}");
            Console.WriteLine();
        }
    }

    private static async Task AddModelAsync(
        AiProviderRepository repository)
    {
        int selected = SelectOption(
            "ADICIONAR MODELO — ESCOLHA O PROVEDOR",
            new[]
            {
                "Cloudflare Workers AI",
                "Ollama"
            });

        if (selected < 0)
            return;

        string providerType;
        string providerName;
        string baseUrl;
        string apiKey = "";
        string defaultModel;

        if (selected == 0)
        {
            providerType = "cloudflare";
            providerName = "Cloudflare Workers AI";

            Console.Write("  Account ID: ");
            baseUrl = Console.ReadLine()?.Trim() ?? "";

            Console.Write("  API Token: ");
            apiKey = ReadSecret();

            defaultModel = "@cf/zai-org/glm-4.7-flash";
        }
        else
        {
            providerType = "ollama";
            providerName = "Ollama";

            Console.Write("  Endereço [http://127.0.0.1:11434]: ");
            baseUrl = Console.ReadLine()?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(baseUrl))
                baseUrl = "http://127.0.0.1:11434";

            defaultModel = "qwen2.5-coder:3b";
        }

        Console.Write($"  Identificador do modelo [{defaultModel}]: ");
        string modelName = Console.ReadLine()?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(modelName))
            modelName = defaultModel;

        Console.Write("  Nome para exibição: ");
        string displayName = Console.ReadLine()?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(displayName))
            displayName = modelName;

        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            Console.WriteLine("  Cadastro cancelado: endereço ou Account ID vazio.");
            return;
        }

        if (providerType == "ollama" &&
            (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var endpoint) ||
             (endpoint.Scheme != Uri.UriSchemeHttp &&
              endpoint.Scheme != Uri.UriSchemeHttps)))
        {
            Console.WriteLine("  Endereço do Ollama inválido.");
            return;
        }

        if (providerType == "cloudflare" &&
            string.IsNullOrWhiteSpace(apiKey))
        {
            Console.WriteLine("  API Token obrigatório.");
            return;
        }

        int providerId = await repository.AddProviderAsync(
            providerName,
            providerType,
            baseUrl,
            apiKey);

        int modelId = await repository.AddModelAsync(
            providerId,
            modelName,
            displayName);

        Console.WriteLine(
            $"\n  {Green}Modelo cadastrado: #{modelId}{Reset}");
    }

    private static async Task SelectModelAsync(
        AiProviderRepository repository)
    {
        var models = await repository.GetModelsAsync();

        if (models.Count == 0)
        {
            Console.WriteLine("  Nenhum modelo cadastrado.");
            return;
        }

        var options = models.Select(m =>
            $"{m.DisplayName} — {m.ProviderName}").ToArray();

        int selected = SelectOption(
            "SELECIONE O MODELO ATIVO",
            options);

        if (selected < 0)
            return;

        await repository.SetActiveModelAsync(models[selected].Id);

        Console.WriteLine(
            $"  {Green}Modelo {models[selected].DisplayName} ativado.{Reset}");
    }

    private static async Task RemoveModelAsync(
        AiProviderRepository repository)
    {
        var models = await repository.GetModelsAsync();

        if (models.Count == 0)
        {
            Console.WriteLine("  Nenhum modelo cadastrado.");
            return;
        }

        var options = models.Select(m =>
            $"{m.DisplayName} — {m.ProviderName}").ToArray();

        int selected = SelectOption(
            "SELECIONE O MODELO PARA REMOVER",
            options);

        if (selected < 0)
            return;

        var model = models[selected];

        int confirm = SelectOption(
            $"REMOVER {model.DisplayName}?",
            new[]
            {
                "Sim, remover",
                "Não, voltar"
            });

        if (confirm != 0)
            return;

        await repository.DeleteModelAsync(model.Id);

        Console.WriteLine(
            $"  {Green}Modelo {model.DisplayName} removido.{Reset}");
    }

    private static string ReadSecret()
    {
        var secret = new StringBuilder();

        while (true)
        {
            var key = Console.ReadKey(true);

            if (key.Key == ConsoleKey.Enter)
                break;

            if (key.Key == ConsoleKey.Backspace)
            {
                if (secret.Length > 0)
                    secret.Length--;

                continue;
            }

            if (!char.IsControl(key.KeyChar))
                secret.Append(key.KeyChar);
        }

        Console.WriteLine();
        return secret.ToString();
    }

    private static void Pause()
    {
        Console.WriteLine();
        Console.Write($"  {Gray}Pressione qualquer tecla para continuar...{Reset}");
        Console.ReadKey(true);
        Console.WriteLine("\n");
    }
}
