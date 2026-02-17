namespace BeamMeUpScotty.Models;

public sealed record DeviceInfo(
    string SerialNumber,
    string HardwareHash,
    string ProductKeyID,
    string Manufacturer,
    string Model);
