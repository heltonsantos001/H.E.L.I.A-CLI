namespace HeltonAgent.Core.Project;

public sealed class ProjectAnalysis
{
    public string RootDirectory { get; set; } = string.Empty;

    public int FilesFound { get; set; }

    public List<string> Languages { get; set; } = new();

    public List<string> Frameworks { get; set; } = new();

    public List<string> PackageManagers { get; set; } = new();

    public List<string> Databases { get; set; } = new();

    public List<string> Infrastructure { get; set; } = new();

    public List<string> Manifests { get; set; } = new();

    public List<string> SuggestedBuildCommands { get; set; } = new();

    public List<string> SuggestedTestCommands { get; set; } = new();

    public List<string> Limitations { get; set; } = new();
}
