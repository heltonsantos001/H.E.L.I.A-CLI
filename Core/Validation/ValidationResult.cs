namespace HeltonAgent.Core.Validation;

public sealed class ValidationResult
{
    public string StepName { get; set; } = string.Empty;

    public ValidationStatus Status { get; set; } = ValidationStatus.Pending;

    public string Details { get; set; } = string.Empty;

    public List<string> Errors { get; set; } = new();

    public DateTime StartedAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public bool IsSuccessful =>
        Status == ValidationStatus.Completed;

    public void Complete(string details = "")
    {
        Details = details;
        Status = ValidationStatus.Completed;
        CompletedAt = DateTime.UtcNow;
    }

    public void Fail(string error)
    {
        Errors.Add(error);
        Status = ValidationStatus.Failed;
        CompletedAt = DateTime.UtcNow;
    }
}
