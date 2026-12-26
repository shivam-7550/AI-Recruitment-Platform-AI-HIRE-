namespace Backend.DTOs.Resume;

public sealed class ResumeSectionScoreDto
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public double Weight { get; set; }
    public double Score { get; set; }
    public string Feedback { get; set; } = string.Empty;
    public List<string> Evidence { get; set; } = new();
}
