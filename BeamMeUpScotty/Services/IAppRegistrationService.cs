using BeamMeUpScotty.Models;

namespace BeamMeUpScotty.Services;

public interface IAppRegistrationService
{
    Task<AppRegistrationResult> CreateAppRegistrationAsync(string accessToken, string? tenantId = null, CancellationToken ct = default);
}
