using HeltonAgent.Core.Workspace;
using HeltonAgent.Core.Security;

namespace HeltonAgent.Core.Tools;

public class DirectoryTools
{
    private readonly WorkspaceManager _workspace;
    private readonly PermissionManager _permissions;

    private const int MaxEntries = 500;

    public DirectoryTools(WorkspaceManager workspace, PermissionManager permissions)
    {
        _workspace = workspace;
        _permissions = permissions;
    }

    public bool CreateDirectory(string path)
    {
        string fullPath = ResolveSafePath(path);

        if (Directory.Exists(fullPath) || File.Exists(fullPath))
        {
            Console.WriteLine("Já existe um item nesse caminho.");
            return false;
        }

        EnsureParentExists(fullPath);

        Console.WriteLine($"\nCriar pasta: {path}");

        if (!_permissions.RequestPermission("Criar pasta", new[] { path }))
            return false;

        Directory.CreateDirectory(fullPath);
        if (!Directory.Exists(fullPath))
            return false;
        Console.WriteLine("Pasta criada e verificada no disco.");
        return true;
    }

    public string ListDirectory(string path = ".")
    {
        string fullPath = ResolveSafePath(path);

        if (!Directory.Exists(fullPath))
            return "Pasta não encontrada.";

        var entries = new List<string>();

        foreach (string directory in Directory.GetDirectories(fullPath))
        {
            EnsureNoReparsePoint(directory);
            entries.Add("[DIR]  " + Path.GetFileName(directory));
        }

        foreach (string file in Directory.GetFiles(fullPath))
        {
            EnsureNoReparsePoint(file);
            entries.Add("[FILE] " + Path.GetFileName(file));
        }

        return entries.Count == 0
            ? "A pasta está vazia."
            : string.Join(Environment.NewLine, entries);
    }

    public bool DeleteDirectory(string path)
    {
        string fullPath = ResolveSafePath(path);

        if (!Directory.Exists(fullPath))
            return false;

        if (Path.TrimEndingDirectorySeparator(fullPath) ==
            Path.TrimEndingDirectorySeparator(_workspace.RootPath))
        {
            Console.WriteLine("A Helia não pode excluir o workspace ativo.");
            return false;
        }

        EnsureNoReparsePoint(fullPath);
        ValidateDirectoryTree(fullPath);

        int itemCount = CountEntries(fullPath);

        Console.WriteLine("\nEXCLUIR PASTA");
        Console.WriteLine($"Pasta: {path}");
        Console.WriteLine($"Itens que serão removidos: {itemCount}");

        foreach (string item in GetPreviewEntries(fullPath, 30))
            Console.WriteLine("- " + item);

        if (itemCount > 30)
            Console.WriteLine("... existem mais itens que não foram exibidos.");

        Console.WriteLine("\nToda a pasta e seu conteúdo serão excluídos.");

        if (!_permissions.RequestPermission("Excluir pasta e todo o seu conteúdo", new[] { path, $"Total de itens: {itemCount}" }))
            return false;

        Directory.Delete(fullPath, true);
        if (Directory.Exists(fullPath) || File.Exists(fullPath))
            return false;
        Console.WriteLine("Pasta excluída e ausência verificada no disco.");
        return true;
    }

    public bool RenameDirectory(string path, string newName)
    {
        string fullPath = ResolveSafePath(path);

        if (!Directory.Exists(fullPath))
            return false;

        if (Path.TrimEndingDirectorySeparator(fullPath) ==
            Path.TrimEndingDirectorySeparator(_workspace.RootPath))
        {
            Console.WriteLine("Não é permitido renomear o workspace ativo.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(newName) ||
            newName != Path.GetFileName(newName) ||
            newName == "." || newName == "..")
        {
            Console.WriteLine("Nome de pasta inválido.");
            return false;
        }

        EnsureNoReparsePoint(fullPath);

        string parent = Path.GetDirectoryName(fullPath)!;
        string destination = Path.Combine(parent, newName);

        destination = ResolveSafeFullPath(destination);

        if (Directory.Exists(destination) || File.Exists(destination))
        {
            Console.WriteLine("Já existe um item com esse nome.");
            return false;
        }

        Console.WriteLine("\nRENOMEAR PASTA");
        Console.WriteLine($"De: {path}");
        Console.WriteLine($"Para: {Path.GetRelativePath(_workspace.RootPath, destination)}");

        if (!_permissions.RequestPermission("Renomear pasta", new[] { path, Path.GetRelativePath(_workspace.RootPath, destination) }))
            return false;

        Directory.Move(fullPath, destination);
        if (Directory.Exists(fullPath) || !Directory.Exists(destination))
            return false;
        Console.WriteLine("Pasta renomeada e verificada no disco.");
        return true;
    }

    public bool MoveDirectory(string sourcePath, string destinationPath)
    {
        string source = ResolveSafePath(sourcePath);
        string destination = ResolveSafePath(destinationPath);

        if (!Directory.Exists(source))
            return false;

        if (Path.TrimEndingDirectorySeparator(source) ==
            Path.TrimEndingDirectorySeparator(_workspace.RootPath))
        {
            Console.WriteLine("Não é permitido mover o workspace ativo.");
            return false;
        }

        if (Directory.Exists(destination) || File.Exists(destination))
        {
            Console.WriteLine("O destino já existe. Não será sobrescrito.");
            return false;
        }

        EnsureNoReparsePoint(source);
        EnsureParentExists(destination);

        string relative = Path.GetRelativePath(source, destination);

        if (relative == "." ||
            (!Path.IsPathRooted(relative) &&
             relative != ".." &&
             !relative.StartsWith(".." + Path.DirectorySeparatorChar)))
        {
            Console.WriteLine("Não é permitido mover uma pasta para dentro dela mesma.");
            return false;
        }

        ValidateDirectoryTree(source);

        Console.WriteLine("\nMOVER PASTA");
        Console.WriteLine($"De: {sourcePath}");
        Console.WriteLine($"Para: {destinationPath}");

        if (!_permissions.RequestPermission("Mover pasta", new[] { sourcePath, destinationPath }))
            return false;

        Directory.Move(source, destination);
        if (Directory.Exists(source) || !Directory.Exists(destination))
            return false;
        Console.WriteLine("Pasta movida e verificada no disco.");
        return true;
    }

    public bool DirectoryExists(string path)
    {
        string fullPath = ResolveSafePath(path);
        return Directory.Exists(fullPath);
    }

    public string GetDirectoryTree(string path = ".")
    {
        string fullPath = ResolveSafePath(path);

        if (!Directory.Exists(fullPath))
            return "Pasta não encontrada.";

        var lines = new List<string>();
        int count = 0;

        AddTreeEntries(fullPath, "", lines, ref count);

        if (count >= MaxEntries)
            lines.Add("... limite de exibição atingido.");

        return string.Join(Environment.NewLine, lines);
    }

    private string ResolveSafePath(string path)
    {
        string fullPath = _workspace.ResolvePath(path);
        EnsureNoReparsePoint(fullPath);
        return fullPath;
    }

    private string ResolveSafeFullPath(string fullPath)
    {
        string relative = Path.GetRelativePath(
            _workspace.RootPath,
            Path.GetFullPath(fullPath));

        return _workspace.ResolvePath(relative);
    }

    private void EnsureNoReparsePoint(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string relative = Path.GetRelativePath(
            _workspace.RootPath, fullPath);

        if (relative == ".." ||
            relative.StartsWith(".." + Path.DirectorySeparatorChar) ||
            Path.IsPathRooted(relative))
        {
            throw new UnauthorizedAccessException(
                "Caminho fora do workspace.");
        }

        string current = _workspace.RootPath;

        if (Directory.Exists(current) &&
            IsReparsePoint(current))
        {
            throw new UnauthorizedAccessException(
                "O workspace não pode ser um link simbólico.");
        }

        if (relative == ".")
            return;

        foreach (string part in relative.Split(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar))
        {
            current = Path.Combine(current, part);

            if ((File.Exists(current) || Directory.Exists(current)) &&
                IsReparsePoint(current))
            {
                throw new UnauthorizedAccessException(
                    "Links simbólicos não são permitidos no caminho.");
            }
        }
    }

    private static bool IsReparsePoint(string path)
    {
        return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
    }

    private static void EnsureParentExists(string fullPath)
    {
        string? parent = Path.GetDirectoryName(fullPath);

        if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent))
            throw new DirectoryNotFoundException(
                "A pasta de destino não existe.");
    }

    private void ValidateDirectoryTree(string directory)
    {
        EnsureNoReparsePoint(directory);

        foreach (string entry in Directory.GetFileSystemEntries(directory))
        {
            EnsureNoReparsePoint(entry);

            if (Directory.Exists(entry))
                ValidateDirectoryTree(entry);
        }
    }

    private static int CountEntries(string directory)
    {
        int count = 0;

        foreach (string entry in Directory.GetFileSystemEntries(directory))
        {
            count++;

            if (Directory.Exists(entry))
                count += CountEntries(entry);
        }

        return count;
    }

    private static List<string> GetPreviewEntries(
        string directory, int limit)
    {
        var result = new List<string>();

        foreach (string entry in Directory.GetFileSystemEntries(directory))
        {
            if (result.Count >= limit)
                break;

            string name = Path.GetFileName(entry);
            result.Add(name + (Directory.Exists(entry) ? "/" : ""));
        }

        return result;
    }

    private void AddTreeEntries(
        string directory,
        string prefix,
        List<string> lines,
        ref int count)
    {
        if (count >= MaxEntries)
            return;

        var entries = Directory.GetFileSystemEntries(directory)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        for (int i = 0; i < entries.Length; i++)
        {
            if (count >= MaxEntries)
                return;

            string entry = entries[i];
            EnsureNoReparsePoint(entry);

            bool isLast = i == entries.Length - 1;
            bool isDirectory = Directory.Exists(entry);

            lines.Add(prefix +
                (isLast ? "└── " : "├── ") +
                Path.GetFileName(entry) +
                (isDirectory ? "/" : ""));

            count++;

            if (isDirectory)
            {
                AddTreeEntries(
                    entry,
                    prefix + (isLast ? "    " : "│   "),
                    lines,
                    ref count);
            }
        }
    }
}
