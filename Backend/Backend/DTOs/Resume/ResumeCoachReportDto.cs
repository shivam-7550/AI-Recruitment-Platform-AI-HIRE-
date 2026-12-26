namespace Backend.DTOs.Resume;

public sealed class ResumeCoachReportDto : ResumeAIAnalysisDto
{
    public string AgentName { get; set; } = "AI-Hire Resume Coach";
    public string AgentVersion { get; set; } = "1.0";
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public string ReadinessBand { get; set; } = string.Empty;
    public List<ResumeSectionScoreDto> SectionBreakdown { get; set; } = new();
    public List<string> TopPriorities { get; set; } = new();
    public string AccuracyNotice { get; set; } =
        "Use suggestions only when they truthfully reflect your experience. AI-Hire never recommends inventing skills, qualifications, projects, or achievements.";
}
