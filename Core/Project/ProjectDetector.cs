using System.Text;
using System.Text.Json;
using HeltonAgent.Core.Workspace;

namespace HeltonAgent.Core.Project;

public class ProjectDetector
{
    private readonly WorkspaceManager _workspace;

    private static readonly HashSet<string> IgnoredDirectories =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".git", ".vs", ".idea", ".vscode",
            "bin", "obj", "node_modules", "vendor",
            "dist", "build", "__pycache__", ".venv",
            "venv", "target", ".next", ".angular"
        };

    private const int MaxFiles = 5000;
    private const long MaxManifestSize = 512 * 1024;

    public ProjectDetector(WorkspaceManager workspace)
    {
        _workspace = workspace;
    }

    public string AnalyzeProject()
    {
        ProjectAnalysis analysis = AnalyzeProjectDetails();

        var result = new StringBuilder();

        result.AppendLine("ANÁLISE DO AMBIENTE DO PROJETO");
        result.AppendLine($"Diretório: {analysis.RootDirectory}");
        result.AppendLine($"Arquivos encontrados: {analysis.FilesFound}");
        result.AppendLine();

        AppendSection(result, "LINGUAGENS", analysis.Languages);
        AppendSection(result, "FRAMEWORKS E BIBLIOTECAS", analysis.Frameworks);
        AppendSection(result, "GERENCIADORES DE PACOTES", analysis.PackageManagers);
        AppendSection(result, "BANCOS DE DADOS IDENTIFICADOS", analysis.Databases);
        AppendSection(result, "INFRAESTRUTURA", analysis.Infrastructure);
        AppendSection(result, "MANIFESTOS E CONFIGURAÇÕES", analysis.Manifests);
        AppendSection(result, "COMANDOS DE BUILD SUGERIDOS", analysis.SuggestedBuildCommands);
        AppendSection(result, "COMANDOS DE TESTE SUGERIDOS", analysis.SuggestedTestCommands);
        AppendSection(result, "LIMITAÇÕES DA ANÁLISE", analysis.Limitations);

        return result.ToString();
    }

    public ProjectAnalysis AnalyzeProjectDetails()
    {
        string root = _workspace.ResolvePath(".");

        var analysis = new ProjectAnalysis
        {
            RootDirectory = root
        };

        if (!Directory.Exists(root))
        {
            analysis.Limitations.Add("Diretório do projeto não encontrado.");
            return analysis;
        }

        List<string> files = CollectFiles(root);

        var languages = new HashSet<string>();
        var frameworks = new HashSet<string>();
        var packageManagers = new HashSet<string>();
        var buildCommands = new HashSet<string>();
        var testCommands = new HashSet<string>();
        var databases = new HashSet<string>();
        var infrastructure = new HashSet<string>();
        var manifests = new List<string>();

        foreach (string file in files)
        {
            string relative = Path.GetRelativePath(root, file)
                .Replace('\\', '/');

            string name = Path.GetFileName(file).ToLowerInvariant();
            string extension = Path.GetExtension(file).ToLowerInvariant();

            DetectLanguage(extension, languages);

            DetectManifest(
                name,
                relative,
                manifests,
                packageManagers,
                buildCommands,
                testCommands,
                infrastructure);

            if (IsRelevantManifest(name))
            {
                string content = ReadManifest(file);

                if (!string.IsNullOrEmpty(content))
                {
                    DetectTechnologies(
                        name,
                        content,
                        languages,
                        frameworks,
                        databases,
                        infrastructure);
                }
            }
        }

        BuildSuggestedCommands(
            languages,
            manifests,
            buildCommands,
            testCommands);

        analysis.FilesFound = files.Count;
        analysis.Languages = languages.OrderBy(x => x).ToList();
        analysis.Frameworks = frameworks.OrderBy(x => x).ToList();
        analysis.PackageManagers = packageManagers.OrderBy(x => x).ToList();
        analysis.Databases = databases.OrderBy(x => x).ToList();
        analysis.Infrastructure = infrastructure.OrderBy(x => x).ToList();
        analysis.Manifests = manifests.Distinct().OrderBy(x => x).ToList();
        analysis.SuggestedBuildCommands = buildCommands.OrderBy(x => x).ToList();
        analysis.SuggestedTestCommands = testCommands.OrderBy(x => x).ToList();

        analysis.Limitations.Add(
            "A identificação é baseada nos arquivos encontrados.");

        analysis.Limitations.Add(
            "Comandos sugeridos ainda não foram executados.");

        analysis.Limitations.Add(
            "Dependências declaradas não significam que estão instaladas.");

        analysis.Limitations.Add(
            "A disponibilidade de SDKs e ferramentas ainda não foi verificada.");

        if (files.Count >= MaxFiles)
        {
            analysis.Limitations.Add(
                "O limite de arquivos foi atingido.");
        }

        return analysis;
    }

    private static void DetectLanguage(
        string extension,
        HashSet<string> languages)
    {
        string? language = extension switch
        {
            ".cs" => "C#",
            ".js" or ".mjs" or ".cjs" => "JavaScript",
            ".jsx" => "JavaScript / JSX",
            ".ts" => "TypeScript",
            ".tsx" => "TypeScript / TSX",
            ".py" => "Python",
            ".java" => "Java",
            ".kt" => "Kotlin",
            ".go" => "Go",
            ".rs" => "Rust",
            ".php" => "PHP",
            ".rb" => "Ruby",
            ".swift" => "Swift",
            ".cpp" or ".cc" or ".cxx" => "C++",
            ".c" => "C",
            ".h" or ".hpp" => "C/C++",
            ".html" => "HTML",
            ".css" or ".scss" or ".sass" => "CSS",
            ".sql" => "SQL",
            ".dart" => "Dart",
            ".ex" or ".exs" => "Elixir",
            ".scala" => "Scala",
            ".vue" => "Vue",
            ".svelte" => "Svelte",
            _ => null
        };

        if (language != null)
            languages.Add(language);
    }

    private static void DetectManifest(
        string name,
        string relative,
        List<string> manifests,
        HashSet<string> packageManagers,
        HashSet<string> buildCommands,
        HashSet<string> testCommands,
        HashSet<string> infrastructure)
    {
        switch (name)
        {
            case "package.json":
                manifests.Add(relative);
                packageManagers.Add("npm (manifesto encontrado)");
                break;

            case "package-lock.json":
                packageManagers.Add("npm");
                break;

            case "pnpm-lock.yaml":
                packageManagers.Add("pnpm");
                break;

            case "yarn.lock":
                packageManagers.Add("Yarn");
                break;

            case "bun.lock":
            case "bun.lockb":
                packageManagers.Add("Bun");
                break;

            case "requirements.txt":
            case "pyproject.toml":
            case "setup.py":
            case "pipfile":
                manifests.Add(relative);
                packageManagers.Add("Python / pip");
                break;

            case "poetry.lock":
                packageManagers.Add("Poetry");
                break;

            case "uv.lock":
                packageManagers.Add("uv");
                break;

            case "pom.xml":
                manifests.Add(relative);
                packageManagers.Add("Maven");
                buildCommands.Add("mvn package");
                testCommands.Add("mvn test");
                break;

            case "build.gradle":
            case "build.gradle.kts":
                manifests.Add(relative);
                packageManagers.Add("Gradle");
                buildCommands.Add("./gradlew build");
                testCommands.Add("./gradlew test");
                break;

            case "go.mod":
                manifests.Add(relative);
                packageManagers.Add("Go Modules");
                buildCommands.Add("go build ./...");
                testCommands.Add("go test ./...");
                break;

            case "cargo.toml":
                manifests.Add(relative);
                packageManagers.Add("Cargo");
                buildCommands.Add("cargo build");
                testCommands.Add("cargo test");
                break;

            case "composer.json":
                manifests.Add(relative);
                packageManagers.Add("Composer");
                buildCommands.Add("composer install");
                testCommands.Add("composer test");
                break;

            case "gemfile":
                manifests.Add(relative);
                packageManagers.Add("Bundler");
                buildCommands.Add("bundle install");
                testCommands.Add("bundle exec rake");
                break;

            case "dockerfile":
                manifests.Add(relative);
                infrastructure.Add("Dockerfile");
                break;

            case "docker-compose.yml":
            case "docker-compose.yaml":
            case "compose.yml":
            case "compose.yaml":
                manifests.Add(relative);
                infrastructure.Add("Docker Compose");
                break;

            case ".gitmodules":
                manifests.Add(relative);
                infrastructure.Add("Git submodules");
                break;

            case "makefile":
                manifests.Add(relative);
                buildCommands.Add("make");
                break;
        }

        if (name.EndsWith(".csproj") ||
            name.EndsWith(".sln") ||
            name.EndsWith(".slnx"))
        {
            manifests.Add(relative);
            packageManagers.Add(".NET / NuGet");
            buildCommands.Add("dotnet build");
            testCommands.Add("dotnet test");
        }

        if (name == "global.json")
            manifests.Add(relative);
    }

    private static bool IsRelevantManifest(string name)
    {
        return name is
            "package.json" or
            "pyproject.toml" or
            "requirements.txt" or
            "pipfile" or
            "pom.xml" or
            "build.gradle" or
            "build.gradle.kts" or
            "cargo.toml" or
            "composer.json" or
            "gemfile" ||
            name.EndsWith(".csproj");
    }

    private static string ReadManifest(string file)
    {
        try
        {
            var info = new FileInfo(file);

            if (info.Length > MaxManifestSize)
                return "";

            return File.ReadAllText(file);
        }
        catch (IOException)
        {
            return "";
        }
        catch (UnauthorizedAccessException)
        {
            return "";
        }
    }

    private static void DetectTechnologies(
        string name,
        string content,
        HashSet<string> languages,
        HashSet<string> frameworks,
        HashSet<string> databases,
        HashSet<string> infrastructure)
    {
        string lower = content.ToLowerInvariant();

        if (name == "package.json")
        {
            languages.Add("JavaScript / Node.js");

            DetectDependency(lower, "react", "React", frameworks);
            DetectDependency(lower, "next", "Next.js", frameworks);
            DetectDependency(lower, "angular", "Angular", frameworks);
            DetectDependency(lower, "vue", "Vue.js", frameworks);
            DetectDependency(lower, "express", "Express", frameworks);
            DetectDependency(lower, "nestjs", "NestJS", frameworks);
            DetectDependency(lower, "vite", "Vite", frameworks);
            DetectDependency(lower, "electron", "Electron", frameworks);
            DetectDependency(lower, "prisma", "Prisma", frameworks);
            DetectDependency(lower, "sequelize", "Sequelize", frameworks);
            DetectDependency(lower, "typeorm", "TypeORM", frameworks);
            DetectDependency(lower, "mongoose", "Mongoose", frameworks);
            DetectDependency(lower, "jest", "Jest", frameworks);
            DetectDependency(lower, "vitest", "Vitest", frameworks);

            DetectDependency(lower, "pg", "PostgreSQL", databases);
            DetectDependency(lower, "mysql2", "MySQL", databases);
            DetectDependency(lower, "sqlite3", "SQLite", databases);
            DetectDependency(lower, "better-sqlite3", "SQLite", databases);
            DetectDependency(lower, "mongodb", "MongoDB", databases);
            DetectDependency(lower, "redis", "Redis", databases);
        }

        if (name == "pyproject.toml" ||
            name == "requirements.txt" ||
            name == "pipfile")
        {
            languages.Add("Python");

            DetectDependency(lower, "django", "Django", frameworks);
            DetectDependency(lower, "fastapi", "FastAPI", frameworks);
            DetectDependency(lower, "flask", "Flask", frameworks);
            DetectDependency(lower, "pytest", "Pytest", frameworks);
            DetectDependency(lower, "sqlalchemy", "SQLAlchemy", frameworks);
            DetectDependency(lower, "psycopg", "PostgreSQL", databases);
            DetectDependency(lower, "pymysql", "MySQL", databases);
            DetectDependency(lower, "pymongo", "MongoDB", databases);
            DetectDependency(lower, "redis", "Redis", databases);
        }

        if (name == "pom.xml" ||
            name == "build.gradle" ||
            name == "build.gradle.kts")
        {
            languages.Add("Java / JVM");

            if (lower.Contains("spring-boot"))
                frameworks.Add("Spring Boot");

            if (lower.Contains("junit"))
                frameworks.Add("JUnit");

            if (lower.Contains("quarkus"))
                frameworks.Add("Quarkus");

            if (lower.Contains("hibernate"))
                frameworks.Add("Hibernate");

            if (lower.Contains("postgresql"))
                databases.Add("PostgreSQL");

            if (lower.Contains("mysql"))
                databases.Add("MySQL");
        }

        if (name.EndsWith(".csproj"))
        {
            languages.Add("C# / .NET");

            if (lower.Contains("microsoft.aspnetcore"))
                frameworks.Add("ASP.NET Core");

            if (lower.Contains("microsoft.net.test.sdk") ||
                lower.Contains("xunit") ||
                lower.Contains("nunit"))
                frameworks.Add("Framework de testes .NET");

            if (lower.Contains("entityframeworkcore"))
                frameworks.Add("Entity Framework Core");

            if (lower.Contains("npgsql"))
                databases.Add("PostgreSQL");

            if (lower.Contains("mysql"))
                databases.Add("MySQL");

            if (lower.Contains("sqlite"))
                databases.Add("SQLite");

            if (lower.Contains("mongodb"))
                databases.Add("MongoDB");
        }

        if (lower.Contains("postgres"))
            databases.Add("PostgreSQL");

        if (lower.Contains("mongodb"))
            databases.Add("MongoDB");

        if (lower.Contains("redis"))
            databases.Add("Redis");

        if (lower.Contains("mariadb"))
            databases.Add("MariaDB");

        if (lower.Contains("mssql") || lower.Contains("sqlserver"))
            databases.Add("SQL Server");

        if (lower.Contains("mysql"))
            databases.Add("MySQL");

        if (lower.Contains("sqlite"))
            databases.Add("SQLite");

        if (lower.Contains("docker"))
            infrastructure.Add("Configuração relacionada ao Docker");
    }

    private static void DetectDependency(
        string content,
        string dependency,
        string detectedName,
        HashSet<string> destination)
    {
        if (content.Contains(dependency, StringComparison.OrdinalIgnoreCase))
            destination.Add(detectedName);
    }

    private static void BuildSuggestedCommands(
        HashSet<string> languages,
        List<string> manifests,
        HashSet<string> buildCommands,
        HashSet<string> testCommands)
    {
        if (languages.Contains("Python"))
        {
            buildCommands.Add("Verificar o ambiente e as dependências Python");
            testCommands.Add("pytest");
        }

        if (languages.Contains("JavaScript") ||
            languages.Contains("JavaScript / JSX") ||
            languages.Contains("TypeScript") ||
            languages.Contains("TypeScript / TSX"))
        {
            if (manifests.Any(m =>
                m.EndsWith("package.json", StringComparison.OrdinalIgnoreCase)))
            {
                buildCommands.Add("Consultar scripts disponíveis em package.json");
                testCommands.Add("Consultar script de teste em package.json");
            }
        }

        if (languages.Contains("C#") ||
            languages.Contains("C# / .NET"))
        {
            buildCommands.Add("dotnet build");
            testCommands.Add("dotnet test");
        }
    }

    private static void AppendSection(
        StringBuilder result,
        string title,
        IEnumerable<string> items)
    {
        result.AppendLine(title);

        string[] values = items
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(value => value)
            .ToArray();

        if (values.Length == 0)
        {
            result.AppendLine("- Não identificado.");
        }
        else
        {
            foreach (string value in values)
                result.AppendLine($"- {value}");
        }

        result.AppendLine();
    }

    private static List<string> CollectFiles(string root)
    {
        var files = new List<string>();
        var pending = new Stack<string>();

        pending.Push(root);

        while (pending.Count > 0 && files.Count < MaxFiles)
        {
            string current = pending.Pop();

            try
            {
                foreach (string file in Directory.GetFiles(current))
                {
                    if (files.Count >= MaxFiles)
                        break;

                    files.Add(file);
                }

                foreach (string directory in Directory.GetDirectories(current))
                {
                    if (files.Count >= MaxFiles)
                        break;

                    string name = Path.GetFileName(directory);

                    if (IgnoredDirectories.Contains(name))
                        continue;

                    try
                    {
                        var attributes = File.GetAttributes(directory);

                        if ((attributes & FileAttributes.ReparsePoint) != 0)
                            continue;

                        pending.Push(directory);
                    }
                    catch (IOException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return files;
    }
}
