namespace BeamMeUpScotty.Models;

public sealed class AppRegistrationResult
{
    public required string ClientId { get; init; }
    public required string CertificateThumbprint { get; init; }
    public required string AppObjectId { get; init; }
    public required string TenantId { get; init; }
    public required DateTimeOffset CertificateExpiry { get; init; }
}
