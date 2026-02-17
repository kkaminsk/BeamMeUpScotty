namespace BeamMeUpScotty.Models;

public enum UploadStep
{
    Submitting,
    Processing,
    Verifying,
    Verified,
    Error
}

public sealed class UploadStatus
{
    public UploadStep CurrentStep { get; init; }
    public string StatusMessage { get; init; } = string.Empty;
    public string? ErrorDetail { get; init; }
    public bool IsComplete => CurrentStep == UploadStep.Verified;
    public bool HasError => ErrorDetail is not null;
}
