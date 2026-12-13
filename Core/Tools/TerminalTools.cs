using HeltonAgent.Core.Workspace;
using HeltonAgent.Core.Security;

namespace HeltonAgent.Core.Tools;

public class TerminalTools
{
    private readonly CommandRunner _runner;

    public TerminalTools(
        WorkspaceManager workspace,
        PermissionManager permissions)
    {
        _runner = new CommandRunner(workspace, permissions);
    }

    public Task<string> RunAsync(
        string executable,
        List<string> arguments)
    {
        return _runner.RunAsync(executable, arguments);
    }
}
