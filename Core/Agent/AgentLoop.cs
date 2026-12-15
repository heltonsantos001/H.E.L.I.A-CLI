using System.Text.Json;
using HeltonAgent.AI;
using HeltonAgent.Core.Tools;
using HeltonAgent.Core.Project;
using HeltonAgent.Core.Security;
using HeltonAgent.Core.Validation;
using HeltonAgent.Data.Repositories;
using HeltonAgent.UI;

namespace HeltonAgent.Core.Agent;

public class AgentLoop
{
    private readonly IAiProvider _ai;
    private readonly FileTools _fileTools;
    private readonly DirectoryTools _directoryTools;
    private readonly TerminalTools _terminalTools;
    private readonly ProjectDetector _projectDetector;
    private readonly PermissionManager _permissionManager;


    public AgentLoop(
        IAiProvider ai,
        FileTools fileTools,
        DirectoryTools directoryTools,
        TerminalTools terminalTools,
        ProjectDetector projectDetector,
        PermissionManager permissionManager)
    {
        _ai = ai;
        _fileTools = fileTools;
        _directoryTools = directoryTools;
        _terminalTools = terminalTools;
        _projectDetector = projectDetector;
        _permissionManager = permissionManager;
    }

    public async Task<string> RunAsync(
        List<MessageRecord> history,
        string systemPrompt)
    {
        var messages = new List<ChatMessage>
        {
            new()
            {
                Role = "system",
                Content = systemPrompt
            }
        };

        messages.AddRange(history.Select(message => new ChatMessage
        {
            Role = message.Role,
            Content = message.Content
        }));

        var tools = new List<ToolDefinition>
        {
            DefineTool("create_file",
                "Cria um arquivo novo. Mostra o conteúdo e pede autorização.",
                new { path = StringProperty("Caminho relativo do arquivo."),
                      content = StringProperty("Conteúdo completo do arquivo.") },
                "path", "content"),

            DefineTool("read_file",
                "Lê o conteúdo de um arquivo.",
                new { path = StringProperty("Caminho relativo do arquivo.") },
                "path"),

            DefineTool("edit_file",
                "Modifica um arquivo existente. Mostra as diferenças em vermelho e verde e pede autorização.",
                new { path = StringProperty("Caminho relativo do arquivo."),
                      content = StringProperty("Novo conteúdo completo do arquivo.") },
                "path", "content"),

            DefineTool("delete_file",
                "Exclui um arquivo. Mostra o conteúdo que será removido e pede autorização.",
                new { path = StringProperty("Caminho relativo do arquivo.") },
                "path"),

            DefineTool("rename_file",
                "Renomeia um arquivo e pede autorização.",
                new { path = StringProperty("Caminho atual do arquivo."),
                      new_name = StringProperty("Novo nome do arquivo.") },
                "path", "new_name"),

            DefineTool("copy_file",
                "Copia um arquivo para outro caminho e pede autorização.",
                new { source_path = StringProperty("Caminho do arquivo original."),
                      destination_path = StringProperty("Caminho da cópia.") },
                "source_path", "destination_path"),

            DefineTool("move_file",
                "Move um arquivo para outro caminho e pede autorização.",
                new { source_path = StringProperty("Caminho atual do arquivo."),
                      destination_path = StringProperty("Caminho de destino.") },
                "source_path", "destination_path"),

            DefineTool("file_exists",
                "Verifica se um arquivo existe.",
                new { path = StringProperty("Caminho relativo do arquivo.") },
                "path"),

            DefineTool("search_in_files",
                "Pesquisa um texto dentro dos arquivos do workspace.",
                new { search_text = StringProperty("Texto que será pesquisado."),
                      directory = StringProperty("Pasta onde pesquisar. Opcional, padrão: .") },
                "search_text"),

            DefineTool("get_file_info",
                "Obtém informações de um arquivo.",
                new { path = StringProperty("Caminho relativo do arquivo.") },
                "path"),

            DefineTool("create_directory",
                "Cria uma pasta dentro do workspace autorizado. Pede confirmação.",
                new { path = StringProperty("Caminho relativo da pasta.") },
                "path"),

            DefineTool("list_directory",
                "Lista arquivos e subpastas de uma pasta. O caminho é opcional e o padrão é a raiz.",
                new { path = StringProperty("Caminho relativo da pasta. Opcional, padrão: .") }),

            DefineTool("delete_directory",
                "Exclui uma pasta e todo o seu conteúdo. Mostra uma prévia e pede autorização.",
                new { path = StringProperty("Caminho relativo da pasta.") },
                "path"),

            DefineTool("rename_directory",
                "Renomeia uma pasta e pede autorização.",
                new { path = StringProperty("Caminho atual da pasta."),
                      new_name = StringProperty("Novo nome da pasta.") },
                "path", "new_name"),

            DefineTool("move_directory",
                "Move uma pasta para outro caminho e pede autorização.",
                new { source_path = StringProperty("Caminho atual da pasta."),
                      destination_path = StringProperty("Caminho de destino.") },
                "source_path", "destination_path"),

            DefineTool("directory_exists",
                "Verifica se uma pasta existe.",
                new { path = StringProperty("Caminho relativo da pasta.") },
                "path"),

            DefineTool("get_directory_tree",
                "Mostra a estrutura de pastas e arquivos em árvore. O caminho é opcional.",
                new { path = StringProperty("Caminho relativo da pasta. Opcional, padrão: .") }),

            DefineTool("run_command",
                "Execução de comandos externos está temporariamente desativada por segurança.",
                new
                {
                    executable = StringProperty("Nome do executável."),
                    arguments = new
                    {
                        type = "array",
                        items = new { type = "string" },
                        description = "Argumentos separados."
                    }
                },
                "executable", "arguments"),

            DefineTool("analyze_project",
                "Analisa a estrutura do projeto autorizado e lista seus arquivos. Não modifica nada.",
                new { }),

            DefineTool("submit_plan",
                "Apresenta um plano estruturado para aprovação humana. Deve ser chamada antes de qualquer alteração.",
                new
                {
                    objective = StringProperty("Objetivo da tarefa."),
                    project_context = StringProperty("Contexto técnico identificado no projeto."),
                    implementation_steps = new
                    {
                        type = "array",
                        items = new { type = "string" }
                    },
                    verification_steps = new
                    {
                        type = "array",
                        items = new { type = "string" }
                    },
                    test_steps = new
                    {
                        type = "array",
                        items = new { type = "string" }
                    },
                    completion_criteria = new
                    {
                        type = "array",
                        items = new { type = "string" }
                    },
                    test_strategy = StringProperty("Estratégia de testes ou justificativa para não executar testes.")
                },
                "objective", "project_context", "implementation_steps",
                "verification_steps", "test_steps", "completion_criteria",
                "test_strategy")
        };

        bool planApproved = false;

        while (true)
        {
            ChatResponse response;

            using (new ThinkingIndicator(
                "Analisando solicitação"))
            {
                response = await _ai.ChatWithToolsAsync(
                    messages,
                    tools
                );
            }

            if (response.ToolCalls.Count == 0)
                return response.Content;

            messages.Add(new ChatMessage
            {
                Role = "assistant",
                Content = response.Content,
                ProviderData = response.ProviderData,
                ToolCalls = response.ToolCalls.Select(call =>
                    new AssistantToolCall
                    {
                        Id = call.Id,
                        Type = "function",
                        Function = new FunctionCall
                        {
                            Name = call.Name,
                            Arguments = call.Arguments.GetRawText()
                        }
                    }).ToList()
            });

            for (int callIndex = 0; callIndex < response.ToolCalls.Count; callIndex++)
            {
                ToolCall call = response.ToolCalls[callIndex];

                if (call.Name == "submit_plan")
                {
                    if (planApproved)
                        return "Um plano já foi aprovado nesta solicitação. Não é necessário submetê-lo novamente.";

                    ProjectPlan? plan;

                    try
                    {
                        plan = JsonSerializer.Deserialize<ProjectPlan>(
                            call.Arguments.GetRawText(),
                            new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true,
                                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
                            });
                    }
                    catch (JsonException)
                    {
                        return "Plano inválido: não foi possível interpretar os dados enviados.";
                    }

                    if (plan is null || !plan.IsValid())
                        return "Plano inválido ou incompleto. Nenhuma alteração foi realizada.";

                    var displayedTests = plan.TestSteps.ToList();
                    displayedTests.Insert(0, $"Estratégia: {plan.TestStrategy}");

                    bool approved = _permissionManager.RequestPlanApproval(
                        $"{plan.Objective}\nContexto: {plan.ProjectContext}",
                        plan.ImplementationSteps,
                        plan.VerificationSteps.Concat(plan.CompletionCriteria),
                        displayedTests);

                    if (!approved)
                        return "Plano rejeitado ou cancelado. Nenhuma alteração foi realizada.";

                    planApproved = true;

                    messages.Add(new ChatMessage
                    {
                        Role = "tool",
                        ToolCallId = call.Id,
                        Content = "Plano aprovado pelo usuário. Siga as etapas e os critérios aprovados."
                    });

                    for (int remaining = callIndex + 1;
                         remaining < response.ToolCalls.Count;
                         remaining++)
                    {
                        messages.Add(new ChatMessage
                        {
                            Role = "tool",
                            ToolCallId = response.ToolCalls[remaining].Id,
                            Content = "Não executada. O modelo deverá reavaliar a solicitação após a aprovação do plano."
                        });
                    }

                    break;
                }

                bool isMutation = IsMutationTool(call.Name);

                if (isMutation && !planApproved)
                {
                    messages.Add(new ChatMessage
                    {
                        Role = "tool",
                        ToolCallId = call.Id,
                        Content = "ALTERAÇÃO BLOQUEADA: apresente primeiro um plano usando submit_plan e aguarde a aprovação humana."
                    });

                    for (int remaining = callIndex + 1;
                         remaining < response.ToolCalls.Count;
                         remaining++)
                    {
                        messages.Add(new ChatMessage
                        {
                            Role = "tool",
                            ToolCallId = response.ToolCalls[remaining].Id,
                            Content = "Não executada. O modelo deverá reavaliar a solicitação."
                        });
                    }

                    break;
                }

                if (isMutation)
                    _fileTools.ResetPermissionStatus();

                string result;
                string progressMessage = GetToolProgressMessage(call);


                try
                {
                    if (isMutation)
                    {
                        // Não anima durante operações que solicitam autorização.
                        result = await ExecuteToolAsync(call);
                    }
                    else
                    {
                        using (new ThinkingIndicator(progressMessage))
                        {
                            result = await ExecuteToolAsync(call);
                        }
                    }
                }
                catch (Exception ex)
                {
                    result = $"Erro ao executar ferramenta: {ex.Message}";
                }

                if (isMutation && _fileTools.PermissionWasDenied)
                    return "Operação cancelada: autorização negada. Nenhuma alteração foi realizada.";

                messages.Add(new ChatMessage
                {
                    Role = "tool",
                    ToolCallId = call.Id,
                    Content = result
                });

                // Após uma mutação, devolve o resultado ao modelo antes
                // de permitir que ele decida a próxima operação.
                if (isMutation)
                {
                    // Informa ao modelo que as demais chamadas deste lote
                    // não foram executadas.
                    for (int remaining = callIndex + 1;
                         remaining < response.ToolCalls.Count;
                         remaining++)
                    {
                        messages.Add(new ChatMessage
                        {
                            Role = "tool",
                            ToolCallId = response.ToolCalls[remaining].Id,
                            Content = "Operação não executada. O agente deverá reavaliar e solicitar novamente se necessário."
                        });
                    }

                    break;
                }
            }
        }

    }

    private static string GetToolProgressMessage(ToolCall call)
    {
        JsonElement args = call.Arguments;

        string path = args.TryGetProperty("path", out JsonElement pathValue) &&
                      pathValue.ValueKind == JsonValueKind.String
            ? pathValue.GetString() ?? ""
            : "";

        return call.Name switch
        {
            "create_file" => $"Criando arquivo: {path}",
            "read_file" => $"Lendo arquivo: {path}",
            "edit_file" => $"Analisando alteração do arquivo: {path}",
            "delete_file" => $"Preparando exclusão do arquivo: {path}",
            "rename_file" => $"Renomeando arquivo: {path}",
            "copy_file" => "Copiando arquivo",
            "move_file" => "Movendo arquivo",
            "file_exists" => $"Verificando arquivo: {path}",
            "search_in_files" => "Pesquisando nos arquivos do projeto",
            "get_file_info" => $"Obtendo informações: {path}",
            "create_directory" => $"Criando pasta: {path}",
            "list_directory" => $"Listando pasta: {path}",
            "delete_directory" => $"Preparando exclusão da pasta: {path}",
            "rename_directory" => $"Renomeando pasta: {path}",
            "move_directory" => "Movendo pasta",
            "directory_exists" => $"Verificando pasta: {path}",
            "get_directory_tree" => "Analisando estrutura de diretórios",
            "run_command" => "Processando comando solicitado",
            "analyze_project" => "Analisando estrutura do projeto",
            _ => $"Executando ferramenta: {call.Name}"
        };
    }

    private static bool IsMutationTool(string name)
    {
        return name is
            "create_file" or "edit_file" or "delete_file" or
            "rename_file" or "copy_file" or "move_file" or
            "create_directory" or "delete_directory" or
            "rename_directory" or "move_directory";
    }

    private static object StringProperty(string description)
    {
        return new
        {
            type = "string",
            description
        };
    }

    private static ToolDefinition DefineTool(
        string name,
        string description,
        object properties,
        params string[] required)
    {
        return new ToolDefinition
        {
            Name = name,
            Description = description,
            Parameters = new
            {
                type = "object",
                properties,
                required,
                additionalProperties = false
            }
        };
    }

    private static string GetString(
        JsonElement arguments,
        string name)
    {
        if (!arguments.TryGetProperty(name, out JsonElement value) ||
            value.ValueKind != JsonValueKind.String)
            throw new ArgumentException($"Parâmetro '{name}' não informado.");

        string? result = value.GetString();

        if (string.IsNullOrWhiteSpace(result))
            throw new ArgumentException($"Parâmetro '{name}' está vazio.");

        return result;
    }

    private static string GetOptionalString(
        JsonElement arguments,
        string name,
        string defaultValue = ".")
    {
        if (!arguments.TryGetProperty(name, out JsonElement value) ||
            value.ValueKind == JsonValueKind.Null)
            return defaultValue;

        if (value.ValueKind != JsonValueKind.String)
            throw new ArgumentException($"Parâmetro '{name}' inválido.");

        return string.IsNullOrWhiteSpace(value.GetString())
            ? defaultValue
            : value.GetString()!;
    }

    private async Task<string> ExecuteToolAsync(ToolCall call)
    {
        JsonElement args = call.Arguments;

        switch (call.Name)
        {
            case "create_file":
                return _fileTools.CreateFile(
                    GetString(args, "path"),
                    GetString(args, "content"))
                    ? $"Arquivo '{GetString(args, "path")}' criado e verificado no disco."
                    : $"Criação do arquivo '{GetString(args, "path")}' não realizada.";

            case "read_file":
                return _fileTools.ReadFile(
                    GetString(args, "path"));

            case "edit_file":
                return _fileTools.EditFile(
                    GetString(args, "path"),
                    GetString(args, "content"))
                    ? $"Arquivo '{GetString(args, "path")}' modificado e verificado no disco."
                    : $"Modificação do arquivo '{GetString(args, "path")}' não realizada.";

            case "delete_file":
                return _fileTools.DeleteFile(
                    GetString(args, "path"))
                    ? $"Arquivo '{GetString(args, "path")}' excluído e ausência verificada no disco."
                    : $"Exclusão do arquivo '{GetString(args, "path")}' não realizada.";

            case "rename_file":
                return _fileTools.RenameFile(
                    GetString(args, "path"),
                    GetString(args, "new_name"))
                    ? $"Arquivo renomeado de '{GetString(args, "path")}' para '{GetString(args, "new_name")}'."
                    : $"Renomeação do arquivo '{GetString(args, "path")}' não realizada.";

            case "copy_file":
                return _fileTools.CopyFile(
                    GetString(args, "source_path"),
                    GetString(args, "destination_path"))
                    ? $"Arquivo copiado de '{GetString(args, "source_path")}' para '{GetString(args, "destination_path")}'."
                    : $"Cópia de '{GetString(args, "source_path")}' não realizada.";

            case "move_file":
                return _fileTools.MoveFile(
                    GetString(args, "source_path"),
                    GetString(args, "destination_path"))
                    ? $"Arquivo movido de '{GetString(args, "source_path")}' para '{GetString(args, "destination_path")}'."
                    : $"Movimentação de '{GetString(args, "source_path")}' não realizada.";

            case "file_exists":
                return _fileTools.FileExists(
                    GetString(args, "path"))
                    ? "O arquivo existe."
                    : "O arquivo não existe.";

            case "search_in_files":
                return _fileTools.SearchInFiles(
                    GetString(args, "search_text"),
                    GetOptionalString(args, "directory"));

            case "get_file_info":
                return _fileTools.GetFileInfo(
                    GetString(args, "path"));

            case "create_directory":
                return _directoryTools.CreateDirectory(
                    GetString(args, "path"))
                    ? "Pasta criada com sucesso."
                    : "Criação da pasta não realizada.";

            case "list_directory":
                return _directoryTools.ListDirectory(
                    GetOptionalString(args, "path"));

            case "delete_directory":
                return _directoryTools.DeleteDirectory(
                    GetString(args, "path"))
                    ? "Pasta excluída com sucesso."
                    : "Exclusão da pasta não realizada.";

            case "rename_directory":
                return _directoryTools.RenameDirectory(
                    GetString(args, "path"),
                    GetString(args, "new_name"))
                    ? "Pasta renomeada com sucesso."
                    : "Renomeação da pasta não realizada.";

            case "move_directory":
                return _directoryTools.MoveDirectory(
                    GetString(args, "source_path"),
                    GetString(args, "destination_path"))
                    ? "Pasta movida com sucesso."
                    : "Movimentação da pasta não realizada.";

            case "directory_exists":
                return _directoryTools.DirectoryExists(
                    GetString(args, "path"))
                    ? "A pasta existe."
                    : "A pasta não existe.";

            case "get_directory_tree":
                return _directoryTools.GetDirectoryTree(
                    GetOptionalString(args, "path"));

            case "run_command":
                return "Execução de comandos externos desativada. Nenhum comando foi executado.";

            case "analyze_project":
                return JsonSerializer.Serialize(
                    _projectDetector.AnalyzeProjectDetails(),
                    new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });

            default:
                return $"Ferramenta desconhecida: {call.Name}";
        }
    }
}
