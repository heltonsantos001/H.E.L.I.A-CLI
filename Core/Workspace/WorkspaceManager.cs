namespace HeltonAgent.Core.Workspace;

public class WorkspaceManager
{
    public string RootPath { get; }

    public bool AccessGranted { get; private set; }

    public WorkspaceManager()
    {
        RootPath = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(Directory.GetCurrentDirectory())
        );
    }

    public void SetAccessGranted(bool granted)
    {
        AccessGranted = granted;
    }

    public string ResolvePath(string relativePath)
    {
        if (!AccessGranted)
            throw new UnauthorizedAccessException(
                "A Helia não recebeu permissão para acessar o workspace."
            );

        string fullPath = Path.GetFullPath(
            Path.Combine(RootPath, relativePath)
        );

        string relative = Path.GetRelativePath(RootPath, fullPath);

        if (relative == ".." ||
            relative.StartsWith(".." + Path.DirectorySeparatorChar) ||
            Path.IsPathRooted(relative))
        {
            throw new UnauthorizedAccessException(
                "Acesso fora do workspace não permitido."
            );
        }

        return fullPath;
    }

    public List<string> ListEntries()
    {
        if (!AccessGranted)
            throw new UnauthorizedAccessException(
                "Acesso ao workspace não autorizado."
            );

        var entries = new List<string>();

        foreach (string directory in Directory.GetDirectories(RootPath))
            entries.Add("[DIR]  " + Path.GetFileName(directory));

        foreach (string file in Directory.GetFiles(RootPath))
            entries.Add("[FILE] " + Path.GetFileName(file));

        return entries;
    }
}
