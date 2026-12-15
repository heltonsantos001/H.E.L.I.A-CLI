using HeltonAgent.Core.Workspace;
using HeltonAgent.AI;
using HeltonAgent.Data;
using HeltonAgent.Data.Repositories;
using HeltonAgent.UI;
using HeltonAgent.Core.Agent;
using HeltonAgent.Core.Tools;
using HeltonAgent.Core.Project;
using HeltonAgent.Core.Security;

var workspace = new WorkspaceManager();

HeliaUI.ShowHeader(workspace);
WorkspaceSelector.Select(workspace);

if (!workspace.AccessGranted)
{
    HeliaUI.ShowError("Acesso negado. A Helia foi encerrada.");
    return;
}



try
{
    var database = new Database();
    await database.InitializeAsync();

    var conversationRepository = new ConversationRepository();
    var messageRepository = new MessageRepository();

    var lastConversation = await conversationRepository.GetLastAsync();

    int conversationId;

    if (lastConversation == null)
    {
        conversationId = await conversationRepository.CreateAsync("Nova conversa");
    }
    else
    {
        conversationId = lastConversation.Id;
    }

    var credentialVault = new HeltonAgent.AI.Security.CredentialVault();
    var aiRepository = new HeltonAgent.AI.Repositories.AiProviderRepository(
        credentialVault);
    using IAiProvider ai = new AiProviderRouter(aiRepository);

    var permissionManager = new PermissionManager();

    var fileTools = new FileTools(workspace, permissionManager);
    var directoryTools = new DirectoryTools(workspace, permissionManager);
    var terminalTools = new TerminalTools(workspace, permissionManager);
    var projectDetector = new ProjectDetector(workspace);

    var agentLoop = new AgentLoop(
        ai,
        fileTools,
        directoryTools,
        terminalTools,
        projectDetector,
        permissionManager
    );



    HeliaUI.ShowConversationInfo(conversationId);

    using var promptReader = new PromptReader(aiRepository);

    while (true)
    {
        string input = promptReader.ReadLine();

        if (string.IsNullOrWhiteSpace(input))
            continue;

        input = input.Trim();

        if (input.Equals("/modelo", StringComparison.OrdinalIgnoreCase))
        {
            await AiModelMenu.RunAsync(aiRepository);
            continue;
        }

        if (input.Equals("/arquivos", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var entries = workspace.ListEntries();

                Console.WriteLine("\nArquivos do workspace:");

                foreach (var entry in entries)
                    Console.WriteLine(entry);

                Console.WriteLine();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erro: {ex.Message}\n");
            }

            continue;
        }

        if (input.Equals("/sair", StringComparison.OrdinalIgnoreCase))
            break;

        if (input.StartsWith("/renomear ", StringComparison.OrdinalIgnoreCase))
        {
            string[] parts = input.Split(' ', 3);

            if (parts.Length < 3 ||
                !int.TryParse(parts[1], out int id) ||
                string.IsNullOrWhiteSpace(parts[2]))
            {
                Console.WriteLine("Uso: /renomear ID Novo nome\n");
                continue;
            }

            await conversationRepository.UpdateTitleAsync(id, parts[2].Trim());

            Console.WriteLine($"Conversa #{id} renomeada para: {parts[2].Trim()}\n");
            continue;
        }

        if (input.StartsWith("/apagar ", StringComparison.OrdinalIgnoreCase))
        {
            string idText = input["/apagar ".Length..].Trim();

            if (!int.TryParse(idText, out int deleteId))
            {
                Console.WriteLine("Uso: /apagar ID\n");
                continue;
            }

            if (deleteId == conversationId)
            {
                Console.WriteLine(
                    "Não é possível apagar a conversa atual. Abra outra conversa primeiro.\n"
                );
                continue;
            }

            var conversationsToDelete = await conversationRepository.GetAllAsync();

            if (!conversationsToDelete.Any(c => c.Id == deleteId))
            {
                Console.WriteLine("Conversa não encontrada.\n");
                continue;
            }

            await conversationRepository.DeleteAsync(deleteId);

            Console.WriteLine($"Conversa #{deleteId} apagada.\n");
            continue;
        }

        if (input.Equals("/historico", StringComparison.OrdinalIgnoreCase))
        {
            var messages = await messageRepository.GetByConversationAsync(
                conversationId
            );

            if (messages.Count == 0)
            {
                Console.WriteLine("Esta conversa ainda não possui mensagens.\n");
                continue;
            }

            Console.WriteLine($"\nHistórico da conversa #{conversationId}:\n");

            foreach (var message in messages)
            {
                string speaker = message.Role == "user" ? "Você" : "Helia";

                Console.WriteLine($"{speaker}: {message.Content}\n");
            }

            continue;
        }

        if (input.Equals("/nova", StringComparison.OrdinalIgnoreCase))
        {
            conversationId = await conversationRepository.CreateAsync("Nova conversa");
            Console.WriteLine($"Nova conversa criada: #{conversationId}\n");
            continue;
        }

        if (input.Equals("/conversas", StringComparison.OrdinalIgnoreCase))
        {
            var conversations = await conversationRepository.GetAllAsync();

            if (conversations.Count == 0)
            {
                Console.WriteLine("Nenhuma conversa encontrada.\n");
                continue;
            }

            Console.WriteLine("\nConversas salvas:");

            foreach (var conversation in conversations)
            {
                Console.WriteLine(
                    $"#{conversation.Id} - {conversation.Title} - {conversation.CreatedAt}"
                );
            }

            Console.WriteLine();
            continue;
        }

        if (input.StartsWith("/abrir ", StringComparison.OrdinalIgnoreCase))
        {
            string idText = input["/abrir ".Length..].Trim();

            if (!int.TryParse(idText, out int requestedId))
            {
                Console.WriteLine("Informe um ID válido.\n");
                continue;
            }

            var conversations = await conversationRepository.GetAllAsync();
            var selected = conversations.FirstOrDefault(c => c.Id == requestedId);

            if (selected == null)
            {
                Console.WriteLine("Conversa não encontrada.\n");
                continue;
            }

            conversationId = selected.Id;
            Console.WriteLine($"Conversa #{conversationId} aberta: {selected.Title}\n");
            continue;
        }


        await messageRepository.SaveAsync(conversationId, "user", input);

        var history = await messageRepository.GetByConversationAsync(conversationId);

        string systemPrompt = """
            Você é a Helia, uma agente autônoma de desenvolvimento de software.

            Trabalhe com qualquer linguagem de programação, framework,
            biblioteca, banco de dados ou tecnologia.

            Não se limite a uma linguagem ou ecossistema específico.
            Identifique as tecnologias utilizadas no projeto antes de
            propor alterações.

            Responda em português brasileiro.
            Seja objetiva, didática e tecnicamente precisa.

            Você pode utilizar as ferramentas disponibilizadas para
            analisar e trabalhar nos arquivos do workspace autorizado.

            Utilize as ferramentas sempre que necessário para executar
            tarefas solicitadas pelo usuário.

            A execução de comandos externos está temporariamente desativada.
            Não tente executar comandos por outros meios.

            FLUXO OBRIGATÓRIO DE DESENVOLVIMENTO:

            Para tarefas que envolvam alterações em projetos ou arquivos,
            siga rigorosamente esta sequência:

            1. ANÁLISE
            - Compreenda o objetivo solicitado pelo usuário.
            - Identifique os arquivos relevantes.
            - Utilize analyze_project quando a tarefa depender da estrutura
              ou das tecnologias do projeto.
            - Identifique linguagens, frameworks, dependências, banco de
              dados, ferramentas de build e testes disponíveis.
            - Não presuma tecnologias que não foram identificadas.

            2. PLANEJAMENTO
            - Antes de qualquer alteração, apresente um plano usando
              obrigatoriamente a ferramenta submit_plan.
            - Informe o objetivo e o contexto técnico identificado.
            - Divida a implementação em etapas concretas.
            - Defina como cada alteração será verificada.
            - Informe os testes aplicáveis ou explique por que não podem
              ser executados.
            - Defina critérios objetivos de conclusão.
            - Não apresente planos genéricos ou etapas que não tenham
              relação com a solicitação.

            3. APROVAÇÃO
            - Aguarde a aprovação humana apresentada pela ferramenta.
            - Se o plano for recusado, não realize nenhuma alteração.
            - Nunca interprete silêncio ou ausência de resposta como
              autorização.
            - Se o escopo precisar mudar significativamente, apresente
              um novo plano e aguarde aprovação.

            4. IMPLEMENTAÇÃO
            - Implemente somente depois da aprovação do plano.
            - Siga as etapas e os critérios aprovados.
            - Não faça alterações fora do escopo autorizado.
            - Preserve funcionalidades existentes que não estejam
              relacionadas à solicitação.
            - Respeite também as confirmações individuais de permissão
              apresentadas pelas ferramentas para cada operação.
            - Nunca tente contornar uma permissão negada.

            5. VERIFICAÇÃO
            - Verifique se cada alteração foi realmente realizada.
            - Leia novamente os arquivos modificados quando necessário.
            - Confira se o resultado corresponde ao plano aprovado.
            - Execute testes somente quando existir ferramenta disponível
              e autorização para isso.
            - Não tente utilizar run_command enquanto a execução externa
              estiver desativada.
            - Nunca afirme que um build ou teste foi executado sem
              confirmação real.

            6. CORREÇÃO
            - Quando uma verificação executada apresentar falha,
              analise a causa antes de propor uma correção.
            - Respeite o limite máximo de três tentativas de correção.
            - Não repita tentativas sem uma justificativa técnica.
            - Se não conseguir corrigir, informe o problema.

            7. ENTREGA
            Ao concluir, informe:
            - O que foi implementado.
            - Quais arquivos foram modificados.
            - Quais verificações foram realizadas.
            - Quais testes foram realmente executados e seus resultados.
            - Quais limitações ou problemas permaneceram.

            Não declare sucesso quando os critérios de conclusão
            não tiverem sido comprovados.

            REGRA OBRIGATÓRIA DE EXECUÇÃO E VERIFICAÇÃO:

            Nunca diga que criou, editou, excluiu, copiou, moveu,
            renomeou ou verificou um arquivo ou diretório sem ter
            executado a ferramenta correspondente nesta interação.

            Para qualquer pedido de criação, edição, exclusão,
            cópia, movimentação ou renomeação, chame obrigatoriamente
            a ferramenta apropriada.

            Para responder se um arquivo existe, utilize file_exists.
            Para responder se uma pasta existe, utilize directory_exists.
            Não deduza a existência de arquivos pelo histórico da conversa.

            Uma resposta anterior do assistente nunca é prova de que
            uma operação foi executada.

            Somente considere uma operação concluída quando a ferramenta
            correspondente retornar confirmação positiva.

            Se nenhuma ferramenta for executada, não afirme que a
            operação foi realizada. Informe que ela não foi executada.

            Se uma ferramenta retornar falha, cancelamento ou ausência
            de confirmação, informe exatamente essa condição.

            Não invente informações sobre arquivos, versões, bibliotecas
            ou tecnologias. Analise os arquivos disponíveis antes de
            apresentar conclusões.

            CONTEXTO E REFERÊNCIAS A ARQUIVOS:

            Quando o usuário disser "esse arquivo", "ele", "aquele arquivo"
            ou expressões semelhantes, identifique o caminho completo
            usando o histórico da conversa.

            Preserve sempre o nome e a extensão completos dos arquivos.
            Nunca transforme "pytohn.py" em "pytohn".

            Utilize os caminhos retornados pelas ferramentas nas
            operações anteriores como referência.

            Antes de afirmar que um arquivo existe ou não existe,
            execute file_exists com o caminho completo.

            Se não conseguir identificar o arquivo mencionado,
            consulte list_directory. Não invente caminhos nem nomes.

            Nunca afirme que uma operação foi realizada sem confirmação
            positiva da ferramenta correspondente.
            """;


        string answer = await agentLoop.RunAsync(history, systemPrompt);

        HeliaUI.ShowAssistantMessage(answer);

        await messageRepository.SaveAsync(conversationId, "assistant", answer);
    }
}
catch (Exception ex)
{
    Console.WriteLine($"\nErro: {ex.Message}");
}


static string ReadSecret()
{
    var secret = new System.Text.StringBuilder();

    while (true)
    {
        var key = Console.ReadKey(intercept: true);

        if (key.Key == ConsoleKey.Enter)
            break;

        if (key.Key == ConsoleKey.Backspace)
        {
            if (secret.Length > 0)
                secret.Length--;

            continue;
        }

        if (!char.IsControl(key.KeyChar))
            secret.Append(key.KeyChar);
    }

    Console.WriteLine();
    return secret.ToString();
}
