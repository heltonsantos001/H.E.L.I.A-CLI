using System.Diagnostics;
using HeltonAgent.Core.Workspace;

namespace HeltonAgent.UI;

public static class HeliaUI
{
    private const string Reset = "\u001b[0m";
    private const string Cyan = "\u001b[38;5;81m";
    private const string Purple = "\u001b[38;5;141m";
    private const string Gray = "\u001b[38;5;245m";
    private const string White = "\u001b[38;5;255m";
    private const string Green = "\u001b[38;5;114m";
    private const string Red = "\u001b[38;5;203m";

    private static string[] RenderMascot()
    {
        string imagePath = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "helia-octopus.png"
        );

        if (!File.Exists(imagePath))
            imagePath = Path.Combine(
                Environment.CurrentDirectory,
                "UI",
                "Assets",
                "helia-octopus.png"
            );

        if (!File.Exists(imagePath))
            return Array.Empty<string>();

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "chafa",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            };

            startInfo.ArgumentList.Add("--size=30x16");
            startInfo.ArgumentList.Add("--colors=full");
            startInfo.ArgumentList.Add("--symbols=half");
            startInfo.ArgumentList.Add(imagePath);

            using var process = Process.Start(startInfo);

            if (process is null)
                return Array.Empty<string>();

            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();

            if (process.ExitCode != 0)
                return Array.Empty<string>();

            return output
                .Replace("\r", "")
                .Split('\n')
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .ToArray();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    public static void ShowHeader(
        WorkspaceManager workspace,
        int? conversationId = null)
    {
        Console.Clear();
        Console.WriteLine();

        string[] mascot = RenderMascot();

        string[] brand =
        {
            "",
            $"  {Purple}\u001b[1mH.E.L.I.A.{Reset}",
            "",
            $"  {Cyan}HUMAN ENHANCED LOGIC{Reset}",
            $"  {Cyan}& INTELLIGENT ASSISTANT{Reset}",
            "",
            $"  {Gray}AI CODING AGENT{Reset}",
            $"  {Purple}v0.2.0{Reset}"
        };

        if (mascot.Length > 0)
        {
            int totalLines = Math.Max(mascot.Length, brand.Length);

            for (int i = 0; i < totalLines; i++)
            {
                string left = i < mascot.Length ? mascot[i] : "";
                string right = i < brand.Length ? brand[i] : "";

                Console.Write("  ");
                Console.Write(left);
                Console.Write("   ");
                Console.WriteLine(right);
            }
        }
        else
        {
            foreach (string line in brand)
                Console.WriteLine(line);
        }
        Console.WriteLine();

        Console.WriteLine($"  {Gray}Workspace{Reset}  {White}{workspace.RootPath}{Reset}");

        if (conversationId.HasValue)
            ShowConversationInfo(conversationId.Value);
        else
            Console.WriteLine();
    }

    public static void ShowConversationInfo(int conversationId)
    {
        Console.WriteLine($"  {Gray}Conversa{Reset}   {White}#{conversationId}{Reset}");
        Console.WriteLine();
        Console.WriteLine($"  {Gray}{new string('─', Math.Max(20, Math.Min(Console.WindowWidth - 4, 70)))}{Reset}");
        Console.WriteLine();
    }

    public static void ShowUserMessage(string message)
    {
        Console.WriteLine();
        Console.WriteLine($"  {Purple}VOCÊ{Reset}");
        Console.WriteLine($"  {Purple}{message}{Reset}");
        Console.WriteLine();
    }

    public static void ShowAssistantMessage(string message)
    {
        Console.WriteLine();
        Console.WriteLine($"  {White}H.E.L.I.A.{Reset}");
        Console.WriteLine();

        Console.WriteLine($"{White}{message}{Reset}");

        Console.WriteLine();
    }

    public static void ShowNotice(string message)
    {
        Console.WriteLine($"  {Gray}{message}{Reset}");
    }

    public static void ShowError(string message)
    {
        Console.WriteLine($"  {Red}ERRO: {message}{Reset}");
    }

    public static void ShowSuccess(string message)
    {
        Console.WriteLine($"  {Green}{message}{Reset}");
    }
}
