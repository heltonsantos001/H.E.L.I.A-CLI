namespace HeltonAgent.Core.Validation;

public sealed class ProjectPlan
{
    public string Objective { get; set; } = string.Empty;

    public string ProjectContext { get; set; } = string.Empty;

    public List<string> ImplementationSteps { get; set; } = new();

    public List<string> VerificationSteps { get; set; } = new();

    public List<string> TestSteps { get; set; } = new();

    public List<string> CompletionCriteria { get; set; } = new();

    public string TestStrategy { get; set; } = string.Empty;

    public bool RequiresProjectAnalysis { get; set; } = true;

    public int MaxCorrectionAttempts { get; set; } = 3;

    public bool IsValid()
    {
        return !string.IsNullOrWhiteSpace(Objective)
            && ImplementationSteps.Count > 0
            && VerificationSteps.Count > 0
            && CompletionCriteria.Count > 0
            && !string.IsNullOrWhiteSpace(TestStrategy)
            && MaxCorrectionAttempts >= 0
            && MaxCorrectionAttempts <= 3;
    }
}
