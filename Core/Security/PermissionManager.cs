namespace HeltonAgent.Core.Security;

public sealed class PermissionManager
{
    private const string Reset = "\u001b[0m";
    private const string AccentBright = "\u001b[38;5;183m";
    private const string Muted = "\u001b[38;5;255m";
    private const string Green = "\u001b[38;5;114m";
    private const string Red = "\u001b[38;5;203m";

    public bool LastRequestDenied { get; private set; }

    public void ResetLastRequest()
    {
        LastRequestDenied = false;
    }

    public bool RequestPermission(
        string operation,
        IEnumerable<string> affectedItems,
        IEnumerable<string>? preview = null)
    {
        LastRequestDenied = false;

        var rows = new List<string>
        {
            "OPERAÇÃO",
            operation,
            "",
            "ITENS AFETADOS"
        };

        rows.AddRange(affectedItems.Select(item => "§RED§• " + item));

        if (preview is not null)
        {
            rows.Add("");
            rows.AddRange(preview);
        }

        bool completed = RequestChoice(
            "SOLICITAÇÃO DE AUTORIZAÇÃO",
            rows,
            "Deseja autorizar esta operação?",
            out bool approved);

        LastRequestDenied = !completed || !approved;
        return completed && approved;
    }

    public bool RequestPlanApproval(
        string objective,
        IEnumerable<string> steps,
        IEnumerable<string> verificationSteps,
        IEnumerable<string> testSteps)
    {
        var rows = new List<string>
        {
            "OBJETIVO",
            objective,
            "",
            "ETAPAS"
        };

        int index = 1;
        foreach (string step in steps)
            rows.Add($"{index++}. {step}");

        rows.Add("");
        rows.Add("VERIFICAÇÃO");
        rows.AddRange(verificationSteps.Select(step => "• " + step));

        rows.Add("");
        rows.Add("TESTES");
        rows.AddRange(testSteps.Select(step => "• " + step));

        return RequestChoice(
            "PLANO DE IMPLEMENTAÇÃO",
            rows,
            "Deseja aprovar este plano?",
            out bool approved) && approved;
    }

    private static bool RequestChoice(
        string title,
        IEnumerable<string> content,
        string question,
        out bool approved)
    {
        approved = false;
        int selected = 1;
        int renderedLines = 0;

        try
        {
            int width = Math.Max(12, Math.Min(Console.WindowWidth - 2, 76));
            var lines = new List<string>();

            foreach (string row in content)
                AddWrappedLines(lines, row, width);

            while (true)
            {
                renderedLines = DrawPanel(
                    title, lines, question, selected);

                ConsoleKey key = Console.ReadKey(true).Key;

                if (key is ConsoleKey.LeftArrow
                    or ConsoleKey.RightArrow
                    or ConsoleKey.UpArrow
                    or ConsoleKey.DownArrow)
                {
                    selected = 1 - selected;
                    ClearPanel(renderedLines);
                    continue;
                }

                if (key == ConsoleKey.Enter)
                {
                    approved = selected == 0;
                    ClearPanel(renderedLines);
                    return true;
                }

                if (key == ConsoleKey.Escape)
                {
                    ClearPanel(renderedLines);
                    return true;
                }
            }
        }
        catch
        {
            if (renderedLines > 0)
                ClearPanel(renderedLines);

            return false;
        }
    }

    private static void AddWrappedLines(
        List<string> lines,
        string text,
        int maxWidth)
    {
        if (string.IsNullOrEmpty(text))
        {
            lines.Add("");
            return;
        }

        foreach (string originalLine in text.Replace("\r", "").Split('\n'))
        {
            if (originalLine.Length == 0)
            {
                lines.Add("");
                continue;
            }

            string remaining = originalLine;

            while (remaining.Length > maxWidth)
            {
                int split = remaining.LastIndexOf(' ', maxWidth);

                if (split <= 0)
                    split = maxWidth;

                lines.Add(remaining[..split]);
                remaining = remaining[split..].TrimStart();
            }

            lines.Add(remaining);
        }
    }

    private static int DrawPanel(
        string title,
        List<string> content,
        string question,
        int selected)
    {
        int count = 0;

        WriteLine($"{AccentBright}{title}{Reset}");
        WriteLine("");

        foreach (string row in content)
            WriteLine(FormatContent(row));

        WriteLine("");
        WriteLine($"{AccentBright}{question}{Reset}");

        Console.WriteLine(selected == 0
            ? $"{AccentBright}> 1. Sim — Autorizar operação{Reset}"
            : $"{Muted}  1. Sim — Autorizar operação{Reset}");
        count++;

        Console.WriteLine(selected == 1
            ? $"{AccentBright}> 2. Não — Recusar operação{Reset}"
            : $"{Muted}  2. Não — Recusar operação{Reset}");
        count++;

        return count;

        void WriteLine(string line)
        {
            Console.WriteLine(line);
            count++;
        }
    }

    private static string FormatContent(string text)
    {
        if (text.StartsWith("§RED§"))
            return $"{Red}{text[5..]}{Reset}";

        if (text.StartsWith("+ "))
            return $"{Green}{text}{Reset}";

        if (text.StartsWith("- "))
            return $"{Red}{text}{Reset}";

        return $"{Muted}{text}{Reset}";
    }

    private static void ClearPanel(int renderedLines)
    {
        Console.Write("\r");

        if (renderedLines > 0)
            Console.Write($"\u001b[{renderedLines}A");

        Console.Write("\u001b[0J");
    }
}
