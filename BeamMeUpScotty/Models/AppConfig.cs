namespace BeamMeUpScotty.Models;

public record AppConfig
{
    public string? Environment { get; init; }
    public string? BootstrapClientId { get; init; }
}
