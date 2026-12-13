using HeltonAgent.Core.Workspace;

namespace HeltonAgent.Core.Project;

public class ProjectDetector
{
    private readonly WorkspaceManager _workspace;

    private static readonly HashSet<string> IgnoredDirectories =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".git",
            ".vs",
            ".idea",
            "bin",
            "obj",
            "node_modules",
            "vendor",
            "dist",
            "build",
            "__pycache__",
            ".venv",
            "venv"
        };

    private const int MaxFiles = 2000;

    public ProjectDetector(WorkspaceManager workspace)
    {
        _workspace = workspace;
    }

    public string AnalyzeProject()
    {
        string root = _workspace.ResolvePath(".");

        if (!Directory.Exists(root))
            return "Diretório do projeto não encontrado.";

        var files = CollectFiles(root);

        var result = new System.Text.StringBuilder();

        result.AppendLine("ESTRUTURA DO PROJETO");
        result.AppendLine($"Diretório: {root}");
        result.AppendLine($"Total de arquivos encontrados: {files.Count}");
        result.AppendLine();

        foreach (string file in files)
        {
            result.AppendLine(
                Path.GetRelativePath(root, file));
        }

        if (files.Count >= MaxFiles)
            result.AppendLine("\nLimite de arquivos atingido.");

        return result.ToString();
    }

    private static List<string> CollectFiles(string root)
    {
        var files = new List<string>();
        var pending = new Stack<string>();

        pending.Push(root);

        while (pending.Count > 0 && files.Count < MaxFiles)
        {
            string current = pending.Pop();

            foreach (string file in Directory.GetFiles(current))
            {
                if (files.Count >= MaxFiles)
                    break;

                files.Add(file);
            }

            foreach (string directory in Directory.GetDirectories(current))
            {
                string name = Path.GetFileName(directory);

                if (IgnoredDirectories.Contains(name))
                    continue;

                var attributes = File.GetAttributes(directory);

                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    continue;

                pending.Push(directory);
            }
        }

        return files;
    }
}
