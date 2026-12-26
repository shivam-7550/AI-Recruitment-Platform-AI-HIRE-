namespace Backend.DTOs.Matching;

public sealed class MatchCriterionDto
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public double Weight { get; set; }
    public double Score { get; set; }
    public string Rationale { get; set; } = string.Empty;
    public List<string> Evidence { get; set; } = new();
}
