namespace BeamMeUpScotty.Models;

public sealed record StoredCredentials(
    string TenantId,
    string ClientId,
    string ClientSecret,
    string AppObjectId,
    string ConfiguredBy,
    DateTimeOffset ConfiguredAt,
    DateTimeOffset SecretExpiry);
