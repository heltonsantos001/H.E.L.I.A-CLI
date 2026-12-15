using HeltonAgent.AI.Repositories;

namespace HeltonAgent.UI;

public sealed class PromptReader : IDisposable
{
    private const string Reset = "\u001b[0m";
    private const string Blue = "\u001b[38;5;81m";
    private const string Purple = "\u001b[38;5;141m";
    private const string Gray = "\u001b[38;5;245m";
    private const string White = "\u001b[38;5;255m";

    private const string ClearLine = "\u001b[2K";
    private const string ClearBelow = "\u001b[J";

    private const int VisibleSuggestions = 5;
    private readonly AiProviderRepository _repository;

    public PromptReader(AiProviderRepository repository)
    {
        _repository = repository;
    }

    private async Task<string> GetModelInfoAsync()
    {
        try
        {
            int? id = await _repository.GetLastUsedModelIdAsync();
            id ??= await _repository.GetActiveModelIdAsync();

            if (id is null)
                return "Helia · Nenhum modelo ativo";

            var model = await _repository.GetModelAsync(id.Value);

            if (model is null)
                return "Helia · Modelo não encontrado";

            return $"Helia · {model.DisplayName}";
        }
        catch
        {
            return "Helia · Modelo indisponível";
        }
    }

    private readonly (string Command, string Description)[] commands =
    {
        ("/nova", "Criar uma nova conversa"),
        ("/conversas", "Listar conversas"),
        ("/abrir", "Abrir uma conversa"),
        ("/renomear", "Renomear uma conversa"),
        ("/apagar", "Apagar uma conversa"),
        ("/historico", "Consultar histórico"),
        ("/modelo", "Gerenciar provedores e modelos de IA"),
        ("/arquivos", "Listar arquivos do workspace"),
        ("/sair", "Encerrar a Helia")
    };

    private bool interfaceDrawn;

    public string ReadLine()
    {
        interfaceDrawn = false;

        string input = "";
        int selected = 0;

        string modelInfo = GetModelInfoAsync().GetAwaiter().GetResult();

        DrawInterface(input, selected, modelInfo);

        while (true)
        {
            var key = Console.ReadKey(true);

            if (key.Key == ConsoleKey.Enter)
            {
                var matches = GetMatches(input);

                if (input.StartsWith("/") &&
                    matches.Count > 0 &&
                    !commands.Any(c => c.Command == input.Split(' ')[0]))
                {
                    input = matches[selected].Command;
                    input = AddArgumentSpace(input);
                    selected = 0;
                    DrawInterface(input, selected, modelInfo);
                    continue;
                }

                ClearCurrentInterface();

                Console.Write($"{Blue}>{Reset} {Purple}{input}{Reset}");
                Console.WriteLine();

                return input;
            }

            if (key.Key == ConsoleKey.UpArrow ||
                key.Key == ConsoleKey.DownArrow)
            {
                var matches = GetMatches(input);

                if (matches.Count > 0)
                {
                    selected = key.Key == ConsoleKey.DownArrow
                        ? (selected + 1) % matches.Count
                        : (selected - 1 + matches.Count) % matches.Count;
                }

                DrawInterface(input, selected, modelInfo);
                continue;
            }

            if (key.Key == ConsoleKey.Tab)
            {
                var matches = GetMatches(input);

                if (matches.Count > 0)
                {
                    input = AddArgumentSpace(matches[selected].Command);
                    selected = 0;
                    DrawInterface(input, selected, modelInfo);
                }

                continue;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (input.Length > 0)
                {
                    input = input[..^1];
                    selected = 0;
                    DrawInterface(input, selected, modelInfo);
                }

                continue;
            }

            if (key.Key == ConsoleKey.Escape)
            {
                input = "";
                selected = 0;
                DrawInterface(input, selected, modelInfo);
                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                input += key.KeyChar;
                selected = 0;
                DrawInterface(input, selected, modelInfo);
            }
        }
    }

    public string? ReadModelMenu()
    {
        (string Action, string Label)[] options =
        {
            ("listar", "Listar modelos cadastrados"),
            ("adicionar", "Adicionar modelo"),
            ("usar", "Ativar um modelo"),
            ("remover", "Remover um modelo")
        };

        int selected = 0;
        int menuLines = options.Length + 3;

        void DrawMenu(bool firstDraw = false)
        {
            if (!firstDraw)
                Console.Write($"\u001b[{menuLines}A");

            Console.Write("\u001b[0J");
            Console.WriteLine("  MODELOS DE IA");
            Console.WriteLine();

            for (int i = 0; i < options.Length; i++)
            {
                string marker = i == selected ? "> " : "  ";
                Console.WriteLine($"{marker}{options[i].Label}");
            }

            Console.WriteLine();
            Console.WriteLine("↑/↓ Navegar · Enter Selecionar · Esc Voltar");
        }

        DrawMenu(true);

        while (true)
        {
            var key = Console.ReadKey(true).Key;

            if (key == ConsoleKey.Escape)
            {
                Console.WriteLine();
                return null;
            }

            if (key == ConsoleKey.UpArrow || key == ConsoleKey.DownArrow)
            {
                selected = key == ConsoleKey.DownArrow
                    ? (selected + 1) % options.Length
                    : (selected - 1 + options.Length) % options.Length;

                DrawMenu();
            }
            else if (key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return options[selected].Action;
            }
        }
    }

    private static string AddArgumentSpace(string command)
    {
        return command is "/abrir" or "/renomear" or "/apagar"
            ? command + " "
            : command;
    }

    private List<(string Command, string Description)> GetMatches(string input)
    {
        if (!input.StartsWith("/") || input.Contains(' '))
            return new();

        return commands
            .Where(c => c.Command.StartsWith(
                input,
                StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private void DrawInterface(string input, int selected, string modelInfo)
    {
        if (interfaceDrawn)
        {
            Console.Write("\r");
            Console.Write(ClearLine);
            Console.Write(ClearBelow);
        }

        Console.Write($"{Blue}>{Reset} {Purple}{input}{Reset}");

        var matches = GetMatches(input);
        int renderedLines = 0;

        if (matches.Count > 0)
        {
            int visibleCount = Math.Min(VisibleSuggestions, matches.Count);

            int startIndex = Math.Clamp(
                selected - visibleCount + 1,
                0,
                matches.Count - visibleCount
            );

            Console.WriteLine();
            Console.WriteLine();
            renderedLines += 2;

            int moreAbove = startIndex;

            if (moreAbove > 0)
            {
                Console.Write($"{Gray}↑ {moreAbove} mais{Reset}");
                Console.WriteLine();
                renderedLines++;
            }

            for (int i = 0; i < visibleCount; i++)
            {
                int itemIndex = startIndex + i;
                var item = matches[itemIndex];

                string marker = itemIndex == selected
                    ? Blue + "> " + Reset
                    : "  ";

                string commandColor = itemIndex == selected
                    ? Purple
                    : White;

                Console.Write(
                    $"{marker}{commandColor}{item.Command.PadRight(18)}{Reset}{Gray}{item.Description}{Reset}"
                );

                Console.WriteLine();
                renderedLines++;
            }

            int moreBelow = matches.Count - startIndex - visibleCount;

            if (moreBelow > 0)
            {
                Console.Write($"{Gray}↓ {moreBelow} mais{Reset}");
                Console.WriteLine();
                renderedLines++;
            }

            Console.WriteLine();
            renderedLines++;

            Console.Write(
                $"{Blue}↑/↓{Reset} Navegar  ·  " +
                $"{Purple}Enter{Reset} Selecionar  ·  " +
                $"{Purple}Tab{Reset} Autocompletar  ·  " +
                $"{Gray}Esc{Reset} Voltar"
            );

            Console.WriteLine();
            renderedLines++;
        }

        Console.WriteLine();
        renderedLines++;

        Console.Write($"{Gray}{new string('─', Math.Max(20, Console.WindowWidth - 1))}{Reset}");
        Console.WriteLine();
        Console.Write($"{Gray}{modelInfo}{Reset}");

        Console.Write($"\u001b[{renderedLines + 1}A");
        Console.Write("\r");
        Console.Write($"\u001b[{input.Length + 2}C");

        interfaceDrawn = true;
    }

    private static void ClearCurrentInterface()
    {
        Console.Write("\r");
        Console.Write(ClearLine);
        Console.Write(ClearBelow);
    }

    public void Dispose()
    {
    }
}
