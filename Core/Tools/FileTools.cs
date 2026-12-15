using HeltonAgent.Core.Workspace;
using HeltonAgent.Core.Security;

namespace HeltonAgent.Core.Tools;

public class FileTools
{
    private readonly WorkspaceManager _workspace;
    private readonly PermissionManager _permissions;

    private const long MaxFileSize = 1024 * 1024;

    public FileTools(WorkspaceManager workspace, PermissionManager permissions)
    {
        _workspace = workspace;
        _permissions = permissions;
    }

    public bool PermissionWasDenied => _permissions.LastRequestDenied;

    public void ResetPermissionStatus()
    {
        _permissions.ResetLastRequest();
    }

    public bool CreateDirectory(string path)
    {
        string fullPath = _workspace.ResolvePath(path);

        if (Directory.Exists(fullPath))
            return false;

        if (!_permissions.RequestPermission("Criar pasta", new[] { path }))
            return false;

        Directory.CreateDirectory(fullPath);
        Console.WriteLine("Pasta criada.");
        return true;
    }

    public bool CreateFile(string path, string content)
    {
        string fullPath = _workspace.ResolvePath(path);

        if (File.Exists(fullPath))
        {
            Console.WriteLine("O arquivo já existe. Não será sobrescrito.");
            return false;
        }

        string? directory = Path.GetDirectoryName(fullPath);

        if (!string.IsNullOrEmpty(directory) &&
            !Directory.Exists(directory))
        {
            Console.WriteLine("A pasta de destino não existe.");
            return false;
        }

        var preview = new List<string> { "CONTEÚDO QUE SERÁ CRIADO" };
        preview.AddRange(content.Replace("\r", "").Split("\n").Select(line => "+ " + line));

        if (!_permissions.RequestPermission("Criar arquivo", new[] { path }, preview))
            return false;

        File.WriteAllText(fullPath, content);
        if (!File.Exists(fullPath) || File.ReadAllText(fullPath) != content)
            return false;
        Console.WriteLine("Arquivo criado e verificado no disco.");
        return true;
    }

    public string ReadFile(string path)
    {
        string fullPath = _workspace.ResolvePath(path);

        if (!File.Exists(fullPath))
            return "Arquivo não encontrado.";

        if (new FileInfo(fullPath).Length > MaxFileSize)
            return "Arquivo muito grande para leitura.";

        return File.ReadAllText(fullPath);
    }

    public bool EditFile(string path, string content)
    {
        string fullPath = _workspace.ResolvePath(path);

        if (!File.Exists(fullPath))
            return false;

        if (new FileInfo(fullPath).Length > MaxFileSize)
        {
            Console.WriteLine("Arquivo muito grande para edição.");
            return false;
        }

        string oldContent = File.ReadAllText(fullPath);

        if (oldContent == content)
        {
            Console.WriteLine("O conteúdo não mudou.");
            return false;
        }

        var preview = BuildDiffPreview(oldContent, content);

        if (!_permissions.RequestPermission("Editar arquivo", new[] { path }, preview))
            return false;

        File.WriteAllText(fullPath, content);
        if (!File.Exists(fullPath) || File.ReadAllText(fullPath) != content)
            return false;
        Console.WriteLine("Arquivo alterado e verificado no disco.");
        return true;
    }

    public bool DeleteFile(string path)
    {
        string fullPath = _workspace.ResolvePath(path);

        if (!File.Exists(fullPath))
            return false;

        var preview = new List<string> { "CONTEÚDO QUE SERÁ REMOVIDO" };

        if (new FileInfo(fullPath).Length <= MaxFileSize)
            preview.AddRange(File.ReadAllText(fullPath).Replace("\r", "").Split("\n").Select(line => "- " + line));
        else
            preview.Add("Arquivo grande: o conteúdo não será exibido.");

        if (!_permissions.RequestPermission("Excluir arquivo", new[] { path }, preview))
            return false;

        File.Delete(fullPath);
        if (File.Exists(fullPath))
            return false;
        Console.WriteLine("Arquivo excluído e ausência verificada no disco.");
        return true;
    }

    public bool RenameFile(string path, string newName)
    {
        string fullPath = _workspace.ResolvePath(path);

        if (!File.Exists(fullPath))
            return false;

        if (string.IsNullOrWhiteSpace(newName) ||
            newName != Path.GetFileName(newName))
        {
            Console.WriteLine("Informe apenas um nome de arquivo válido.");
            return false;
        }

        string destination = _workspace.ResolvePath(
            Path.Combine(Path.GetDirectoryName(path) ?? "", newName)
        );

        if (File.Exists(destination) || Directory.Exists(destination))
        {
            Console.WriteLine("Já existe um item com esse nome.");
            return false;
        }

        Console.WriteLine($"\nRenomear arquivo:");
        Console.WriteLine($"De: {path}");
        Console.WriteLine($"Para: {Path.GetRelativePath(_workspace.RootPath, destination)}");

        if (!_permissions.RequestPermission("Renomear arquivo", new[] { path, Path.GetRelativePath(_workspace.RootPath, destination) }))
            return false;

        File.Move(fullPath, destination);
        if (File.Exists(fullPath) || !File.Exists(destination))
            return false;
        Console.WriteLine("Arquivo renomeado e verificado no disco.");
        return true;
    }

    public bool CopyFile(string sourcePath, string destinationPath)
    {
        string source = _workspace.ResolvePath(sourcePath);
        string destination = _workspace.ResolvePath(destinationPath);

        if (!File.Exists(source))
            return false;

        if (File.Exists(destination) || Directory.Exists(destination))
        {
            Console.WriteLine("O destino já existe. Não será sobrescrito.");
            return false;
        }

        string? directory = Path.GetDirectoryName(destination);

        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Console.WriteLine("A pasta de destino não existe.");
            return false;
        }

        Console.WriteLine("\nCopiar arquivo:");
        Console.WriteLine($"De: {sourcePath}");
        Console.WriteLine($"Para: {destinationPath}");

        if (!_permissions.RequestPermission("Copiar arquivo", new[] { sourcePath, destinationPath }))
            return false;

        File.Copy(source, destination);
        if (!File.Exists(destination) ||
            new FileInfo(source).Length != new FileInfo(destination).Length)
            return false;
        Console.WriteLine("Arquivo copiado e verificado no disco.");
        return true;
    }

    public bool MoveFile(string sourcePath, string destinationPath)
    {
        string source = _workspace.ResolvePath(sourcePath);
        string destination = _workspace.ResolvePath(destinationPath);

        if (!File.Exists(source))
            return false;

        if (File.Exists(destination) || Directory.Exists(destination))
        {
            Console.WriteLine("O destino já existe. Não será sobrescrito.");
            return false;
        }

        string? directory = Path.GetDirectoryName(destination);

        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Console.WriteLine("A pasta de destino não existe.");
            return false;
        }

        Console.WriteLine("\nMover arquivo:");
        Console.WriteLine($"De: {sourcePath}");
        Console.WriteLine($"Para: {destinationPath}");

        if (!_permissions.RequestPermission("Mover arquivo", new[] { sourcePath, destinationPath }))
            return false;

        File.Move(source, destination);
        if (File.Exists(source) || !File.Exists(destination))
            return false;
        Console.WriteLine("Arquivo movido e verificado no disco.");
        return true;
    }

    public bool FileExists(string path)
    {
        string fullPath = _workspace.ResolvePath(path);
        return File.Exists(fullPath);
    }

    public string SearchInFiles(string searchText, string directory = ".")
    {
        if (string.IsNullOrWhiteSpace(searchText))
            return "Texto de pesquisa vazio.";

        string fullPath = _workspace.ResolvePath(directory);

        if (!Directory.Exists(fullPath))
            return "Pasta não encontrada.";

        var results = new List<string>();

        var ignoredDirectories = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase)
        {
            ".git", "bin", "obj", "node_modules", ".vs"
        };

        SearchDirectory(fullPath, searchText, ignoredDirectories, results);

        return results.Count == 0
            ? "Nenhuma ocorrência encontrada."
            : string.Join(Environment.NewLine, results.Take(200));
    }

    private void SearchDirectory(
        string directory,
        string searchText,
        HashSet<string> ignoredDirectories,
        List<string> results)
    {
        if (results.Count >= 200)
            return;

        foreach (string file in Directory.GetFiles(directory))
        {
            try
            {
                var info = new FileInfo(file);

                if (info.Length > MaxFileSize)
                    continue;

                string content = File.ReadAllText(file);
                string[] lines = content.Split('\n');

                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        string relative = Path.GetRelativePath(
                            _workspace.RootPath, file);

                        results.Add($"{relative}:{i + 1}: {lines[i].Trim()}");

                        if (results.Count >= 200)
                            return;
                    }
                }
            }
            catch
            {
                // Ignora arquivos que não podem ser lidos como texto.
            }
        }

        foreach (string subdirectory in Directory.GetDirectories(directory))
        {
            if (ignoredDirectories.Contains(
                Path.GetFileName(subdirectory)))
                continue;

            SearchDirectory(
                subdirectory,
                searchText,
                ignoredDirectories,
                results);

            if (results.Count >= 200)
                return;
        }
    }

    public string GetFileInfo(string path)
    {
        string fullPath = _workspace.ResolvePath(path);

        if (!File.Exists(fullPath))
            return "Arquivo não encontrado.";

        var info = new FileInfo(fullPath);

        return
            $"Nome: {info.Name}\n" +
            $"Caminho: {Path.GetRelativePath(_workspace.RootPath, fullPath)}\n" +
            $"Tamanho: {info.Length} bytes\n" +
            $"Criado em: {info.CreationTime}\n" +
            $"Modificado em: {info.LastWriteTime}\n" +
            $"Extensão: {info.Extension}";
    }

    private static List<string> BuildDiffPreview(string oldContent, string newContent)
    {
        var preview = new List<string> { "ALTERAÇÕES PROPOSTAS" };

        string[] oldLines = oldContent.Replace("\r", "").Split('\n');
        string[] newLines = newContent.Replace("\r", "").Split('\n');

        int common = Math.Min(oldLines.Length, newLines.Length);

        for (int i = 0; i < common; i++)
        {
            if (oldLines[i] != newLines[i])
            {
                preview.Add("- " + oldLines[i]);
                preview.Add("+ " + newLines[i]);
            }
        }

        for (int i = common; i < oldLines.Length; i++)
            preview.Add("- " + oldLines[i]);

        for (int i = common; i < newLines.Length; i++)
            preview.Add("+ " + newLines[i]);

        return preview;
    }

    private static void ShowDiff(string oldContent, string newContent)
    {
        Console.WriteLine("\nAlterações propostas:");

        string[] oldLines = oldContent.Split('\n');
        string[] newLines = newContent.Split('\n');

        int common = Math.Min(oldLines.Length, newLines.Length);

        for (int i = 0; i < common; i++)
        {
            if (oldLines[i] == newLines[i])
            {
                Console.WriteLine("  " + oldLines[i].TrimEnd('\r'));
            }
            else
            {
                WriteColored("- " + oldLines[i].TrimEnd('\r'), ConsoleColor.Red);
                WriteColored("+ " + newLines[i].TrimEnd('\r'), ConsoleColor.Green);
            }
        }

        for (int i = common; i < oldLines.Length; i++)
            WriteColored("- " + oldLines[i].TrimEnd('\r'), ConsoleColor.Red);

        for (int i = common; i < newLines.Length; i++)
            WriteColored("+ " + newLines[i].TrimEnd('\r'), ConsoleColor.Green);
    }

    private static void WriteColored(string text, ConsoleColor color)
    {
        ConsoleColor previous = Console.ForegroundColor;
        Console.ForegroundColor = color;
        Console.WriteLine(text);
        Console.ForegroundColor = previous;
    }
}
