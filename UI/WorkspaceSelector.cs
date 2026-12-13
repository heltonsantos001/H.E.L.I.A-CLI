using HeltonAgent.Core.Workspace;

namespace HeltonAgent.UI;

public static class WorkspaceSelector
{
    public static void Select(WorkspaceManager workspace)
    {
        Console.WriteLine("  A Helia solicita sua autorização para:");
        Console.WriteLine();
        Console.WriteLine("  • Acessar arquivos e pastas desta pasta.");
        Console.WriteLine("  • Criar, editar, mover e excluir arquivos e pastas.");
        Console.WriteLine();
        Console.WriteLine("  Nenhuma alteração será feita sem sua confirmação.");
        Console.WriteLine();
        Console.Write("  Autorizar acesso ao workspace?");
        Console.WriteLine();

        int selected = 1;

        while (true)
        {
            Console.Write("\r" + new string(' ', 50) + "\r");

            Console.Write(selected == 0
                ? "  > Sim       Não"
                : "    Sim     > Não");

            var key = Console.ReadKey(true).Key;

            if (key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow
                or ConsoleKey.UpArrow or ConsoleKey.DownArrow)
            {
                selected = 1 - selected;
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
            HeliaUI.ShowSuccess("Acesso ao workspace autorizado.");
        else
            HeliaUI.ShowError("Acesso negado. Inicialização cancelada.");

        Console.WriteLine();
    }
}
