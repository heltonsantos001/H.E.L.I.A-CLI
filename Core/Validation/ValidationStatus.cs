namespace HeltonAgent.Core.Validation;

public enum ValidationStatus
{
    Pending,
    InProgress,
    WaitingForAuthorization,
    Completed,
    Failed,
    Skipped,
    Cancelled
}
