using HeltonAgent.Core.Workspace;
using HeltonAgent.Core.Security;

namespace HeltonAgent.Core.Tools;

public class CommandRunner
{
    private readonly WorkspaceManager _workspace;
    private readonly PermissionManager _permissions;

    public CommandRunner(
        WorkspaceManager workspace,
        PermissionManager permissions)
    {
        _workspace = workspace;
        _permissions = permissions;
    }

    public Task<string> RunAsync(
        string executable,
        List<string> arguments)
    {
        _workspace.ResolvePath(".");

        return Task.FromResult(
            "Execução de comandos externos temporariamente desativada. " +
            "A proteção contra alterações indiretas ainda está sendo implementada."
        );
    }
}
