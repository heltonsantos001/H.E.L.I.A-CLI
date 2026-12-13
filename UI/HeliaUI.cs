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

    public static void ShowHeader(
        WorkspaceManager workspace,
        int? conversationId = null)
    {
        Console.Clear();

        Console.WriteLine();

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("  ██╗  ██╗███████╗██╗     ██╗ █████╗ ");
        Console.WriteLine("  ██║  ██║██╔════╝██║     ██║██╔══██╗");
        Console.WriteLine("  ███████║█████╗  ██║     ██║███████║");
        Console.WriteLine("  ██╔══██║██╔══╝  ██║     ██║██╔══██║");
        Console.WriteLine("  ██║  ██║███████╗███████╗██║██║  ██║");
        Console.WriteLine("  ╚═╝  ╚═╝╚══════╝╚══════╝╚═╝╚═╝  ╚═╝");
        Console.ResetColor();

        Console.WriteLine();
        Console.WriteLine($"  {Purple}H.E.L.I.A.{Reset}  {Gray}AI CODING AGENT  •  v0.2.0{Reset}");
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
        Console.WriteLine($"  {Cyan}VOCÊ{Reset}");
        Console.WriteLine($"  {White}{message}{Reset}");
        Console.WriteLine();
    }

    public static void ShowAssistantMessage(string message)
    {
        Console.WriteLine();
        Console.WriteLine($"  {Purple}H.E.L.I.A.{Reset}");
        Console.WriteLine();

        Console.WriteLine($"{Purple}{message}{Reset}");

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
