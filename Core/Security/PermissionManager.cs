namespace HeltonAgent.Core.Security;

public sealed class PermissionManager
{
    public bool LastRequestDenied { get; private set; }

    public void ResetLastRequest()
    {
        LastRequestDenied = false;
    }

    public bool RequestPermission(
        string operation,
        IEnumerable<string> affectedItems)
    {
        LastRequestDenied = false;

        Console.WriteLine();
        Console.WriteLine("SOLICITAÇÃO DE AUTORIZAÇÃO");
        Console.WriteLine($"Operação: {operation}");
        Console.WriteLine("Itens afetados:");

        foreach (string item in affectedItems)
            Console.WriteLine($"  - {item}");

        Console.WriteLine();
        Console.WriteLine("Autorizar esta operação?");

        try
        {
            int selected = 1;

            while (true)
            {
                Console.Write(selected == 0
                    ? "\r> Sim       Não "
                    : "\r  Sim     > Não");

                var key = Console.ReadKey(true).Key;

                if (key is ConsoleKey.LeftArrow
                    or ConsoleKey.RightArrow
                    or ConsoleKey.UpArrow
                    or ConsoleKey.DownArrow)
                {
                    selected = 1 - selected;
                }
                else if (key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    LastRequestDenied = selected != 0;
                    return !LastRequestDenied;
                }
                else if (key == ConsoleKey.Escape)
                {
                    Console.WriteLine();
                    LastRequestDenied = true;
                    return false;
                }
            }
        }
        catch
        {
            Console.WriteLine();
            LastRequestDenied = true;
            return false;
        }
    }
}
