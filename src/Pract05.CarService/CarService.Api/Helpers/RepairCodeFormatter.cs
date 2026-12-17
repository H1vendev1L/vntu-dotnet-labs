namespace CarService.Api.Helpers;

public sealed class RepairCodeFormatter : IRepairCodeFormatter
{
    public string Normalize(string code) => code.Trim().ToUpperInvariant();
}