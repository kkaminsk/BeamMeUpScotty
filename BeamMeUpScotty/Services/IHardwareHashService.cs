using BeamMeUpScotty.Models;

namespace BeamMeUpScotty.Services;

public interface IHardwareHashService
{
    Task<DeviceInfo> GetHardwareHashAsync(CancellationToken ct = default);
}
