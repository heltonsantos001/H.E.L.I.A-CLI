using System.Text.RegularExpressions;
using HeltonAgent.Core.Workspace;

namespace HeltonAgent.UI;

public static class WorkspaceSelector
{
    private const string Reset = "\u001b[0m";
    private const string Cyan = "\u001b[38;5;81m";
    private const string Purple = "\u001b[38;5;141m";
    private const string Gray = "\u001b[38;5;245m";
    private const string White = "\u001b[38;5;255m";
    private const string Green = "\u001b[38;5;114m";
    private const string Red = "\u001b[38;5;203m";
    private const string Yellow = "\u001b[38;5;221m";

    private const int Width = 60;
    private const int InnerWidth = Width - 2;

    private static readonly Regex AnsiRegex =
        new(@"\u001b\[[0-9;]*m");

    private static void WriteRow(string content = "")
    {
        int visibleLength = AnsiRegex.Replace(content, "").Length;

        if (visibleLength > InnerWidth)
        {
            content = AnsiRegex.Replace(content, "");
            content = content[..InnerWidth];
            visibleLength = InnerWidth;
        }

        string padding = new(' ', InnerWidth - visibleLength);

        Console.WriteLine(
            $"  {Cyan}│{Reset}{content}{padding}{Cyan}│{Reset}"
        );
    }

    private static void WriteBorder(char left, char middle, char right)
    {
        Console.WriteLine(
            $"  {Cyan}{left}{new string(middle, InnerWidth)}{right}{Reset}"
        );
    }

    public static void Select(WorkspaceManager workspace)
    {
        int selected = 0;

        void Draw()
        {

            WriteBorder('╭', '─', '╮');
            WriteRow($"  {White}AUTORIZAÇÃO DE WORKSPACE{Reset}");
            WriteRow($"  {Gray}A Helia solicita permissão para acessar:{Reset}");
            WriteRow();

            string path = workspace.RootPath;
            int maxPathLength = InnerWidth - 6;

            if (path.Length > maxPathLength)
                path = "..." + path[^(maxPathLength - 3)..];

            WriteRow($"  {Cyan}DIRETÓRIO{Reset}");
            WriteRow($"  {White}{path}{Reset}");
            WriteRow();

            WriteBorder('├', '─', '┤');
            WriteRow($"  {Yellow}PERMISSÕES SOLICITADAS{Reset}");
            WriteRow();
            WriteRow($"  {Green}●{Reset}  Ler arquivos e diretórios");
            WriteRow($"  {Green}●{Reset}  Criar arquivos e diretórios");
            WriteRow($"  {Green}●{Reset}  Editar arquivos existentes");
            WriteRow($"  {Green}●{Reset}  Mover arquivos e diretórios");
            WriteRow($"  {Red}●{Reset}  Excluir arquivos e diretórios");
            WriteRow();

            WriteBorder('├', '─', '┤');
            WriteRow($"  {Yellow}SEGURANÇA{Reset}");
            WriteRow($"  {Gray}A Helia poderá realizar operações neste diretório.{Reset}");
            WriteRow($"  {Gray}Conceda acesso somente se confiar no workspace.{Reset}");
            WriteRow();

            WriteRow($"  {White}AUTORIZAR ACESSO?{Reset}");
            WriteRow();

            string yes = selected == 0
                ? $"{Green}  ❯ [ SIM, AUTORIZAR ]{Reset}"
                : $"{Gray}    [ SIM, AUTORIZAR ]{Reset}";

            string no = selected == 1
                ? $"{Red}  ❯ [ NÃO, RECUSAR ]{Reset}"
                : $"{Gray}    [ NÃO, RECUSAR ]{Reset}";

            WriteRow($"{yes}   {no}");
            WriteRow();
            WriteRow($"  {Gray}← → Navegar   Enter Confirmar   Esc Recusar{Reset}");
            WriteBorder('╰', '─', '╯');
        }

        Draw();

        void UpdateSelection()
        {
            string yes = selected == 0
                ? $"{Green}  ❯ [ SIM, AUTORIZAR ]{Reset}"
                : $"{Gray}    [ SIM, AUTORIZAR ]{Reset}";

            string no = selected == 1
                ? $"{Red}  ❯ [ NÃO, RECUSAR ]{Reset}"
                : $"{Gray}    [ NÃO, RECUSAR ]{Reset}";

            Console.Write("\u001b[4A\r\u001b[2K");
            WriteRow($"{yes}   {no}");
            Console.Write("\u001b[4B");
        }

        while (true)
        {
            var key = Console.ReadKey(true).Key;

            if (key is ConsoleKey.LeftArrow
                or ConsoleKey.RightArrow
                or ConsoleKey.UpArrow
                or ConsoleKey.DownArrow)
            {
                selected = 1 - selected;
                UpdateSelection();
            }
            else if (key == ConsoleKey.Enter)
            {
                break;
            }
            else if (key == ConsoleKey.Escape)
            {
                selected = 1;
                break;
            }
        }

        bool granted = selected == 0;
        workspace.SetAccessGranted(granted);

        Console.WriteLine();

        if (granted)
        {
            Console.WriteLine($"  {Green}✓ ACESSO AUTORIZADO{Reset}");
            Console.WriteLine($"  {Gray}Workspace liberado para a Helia.{Reset}");
        }
        else
        {
            Console.WriteLine($"  {Red}✕ ACESSO RECUSADO{Reset}");
            Console.WriteLine($"  {Gray}Workspace não autorizado.{Reset}");
        }

        Console.WriteLine();
    }
}
