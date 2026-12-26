using Backend.DTOs.Resume;

namespace Backend.DTOs.Matching;

public sealed class MatchIntelligenceReportDto : CompanyCandidateAIAnalysisDto
{
    public string AgentName { get; set; } = "AI-Hire Match Intelligence";
    public string AgentVersion { get; set; } = "1.0";
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public double OverallMatchScore { get; set; }
    public int SemanticInsightScore { get; set; }
    public string RecommendationBand { get; set; } = string.Empty;
    public List<MatchCriterionDto> ScoreBreakdown { get; set; } = new();
    public List<string> MissingRequiredRequirements { get; set; } = new();
    public List<string> HumanReviewChecklist { get; set; } = new();
    public bool AutoShortlistingPerformed { get; set; } = false;
    public bool FinalDecisionRequiresHuman { get; set; } = true;
    public string DecisionNotice { get; set; } =
        "AI-Hire provides decision support only. A recruiter or HR professional must make every shortlist and hiring decision.";
}
