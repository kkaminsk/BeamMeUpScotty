namespace BeamMeUpScotty.Models;

public sealed record StoredCredentials(
    string TenantId,
    string ClientId,
    string CertificateThumbprint,
    string AppObjectId,
    string ConfiguredBy,
    DateTimeOffset ConfiguredAt,
    DateTimeOffset CertificateExpiry);
