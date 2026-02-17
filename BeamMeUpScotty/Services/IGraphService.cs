using BeamMeUpScotty.Models;

namespace BeamMeUpScotty.Services;

public interface IGraphService
{
    Task InitializeAsync(StoredCredentials credentials);
    Task<bool> ValidateConnectionAsync(CancellationToken ct = default);
    Task<string> UploadDeviceIdentityAsync(DeviceInfo device, string? groupTag = null, CancellationToken ct = default);
    Task<UploadStatus> CheckImportStatusAsync(string importId, CancellationToken ct = default);
    Task<string?> GetTenantDisplayNameAsync(CancellationToken ct = default);
}
