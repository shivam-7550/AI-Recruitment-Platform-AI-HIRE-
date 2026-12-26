using System.Text.RegularExpressions;
using Backend.DTOs.Matching;
using Backend.Interfaces.Services;
using Backend.Models;

namespace Backend.Services.Matching;

public sealed class MatchIntelligenceAgent : IMatchIntelligenceAgent
{
    private readonly IResumeAIService _resumeAIService;

    public MatchIntelligenceAgent(IResumeAIService resumeAIService)
    {
        _resumeAIService = resumeAIService;
    }

    public async Task<MatchIntelligenceReportDto> ResearchAndCompareAsync(
        JobApplication application,
        Job job,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(job);

        var resumeText = application.ResumeText ?? string.Empty;
        if (string.IsNullOrWhiteSpace(resumeText))
            throw new ArgumentException("Candidate resume text is not available for match intelligence.");

        var requiredSkills = Split(job.Skills);
        var preferredSkills = Split(job.PreferredSkills);
        var searchableEvidence = Normalize($"{resumeText} {application.Skills} {application.Qualification} {application.Course}");

        var matchedRequired = requiredSkills.Where(skill => HasEvidence(searchableEvidence, skill)).ToList();
        var missingRequired = requiredSkills.Except(matchedRequired, StringComparer.OrdinalIgnoreCase).ToList();
        var matchedPreferred = preferredSkills.Where(skill => HasEvidence(searchableEvidence, skill)).ToList();

        var criteria = new List<MatchCriterionDto>
        {
            Criterion("required-skills", "Required skills", 35,
                Ratio(matchedRequired.Count, requiredSkills.Count, 100),
                matchedRequired.Count == requiredSkills.Count && requiredSkills.Count > 0
                    ? "All stated required skills have resume or application evidence."
                    : $"{matchedRequired.Count} of {requiredSkills.Count} required skills have explicit evidence.",
                matchedRequired),
            Criterion("experience", "Relevant experience", 20,
                job.Experience <= 0 ? 100 : Math.Min(100, (double)application.Experience / job.Experience * 100),
                $"Candidate reports {application.Experience} year(s); the role requests {job.Experience} year(s).",
                new[] { $"Application experience: {application.Experience} year(s)" }),
            Criterion("projects", "Projects and evidence", 15,
                SectionEvidenceScore(resumeText, new[] { "project", "built", "developed", "implemented", "delivered" }),
                "Score reflects project sections and outcome-oriented evidence found in the resume snapshot.",
                FindEvidenceLines(resumeText, new[] { "project", "built", "developed", "implemented" })),
            Criterion("education", "Education", 10,
                RequirementScore($"{application.Qualification} {application.Course} {resumeText}", job.EducationRequirements),
                string.IsNullOrWhiteSpace(job.EducationRequirements)
                    ? "The job has no mandatory education requirement."
                    : "Candidate education was compared with the stated job requirement.",
                new[] { application.Qualification, application.Course, application.CollegeName }.Where(x => !string.IsNullOrWhiteSpace(x))),
            Criterion("preferred-skills", "Preferred skills", 8,
                Ratio(matchedPreferred.Count, preferredSkills.Count, 100),
                preferredSkills.Count == 0
                    ? "The job has no preferred-skill criteria."
                    : $"{matchedPreferred.Count} of {preferredSkills.Count} preferred skills have evidence.",
                matchedPreferred),
            Criterion("certifications", "Certifications", 5,
                RequirementScore(resumeText, job.CertificationRequirements),
                string.IsNullOrWhiteSpace(job.CertificationRequirements)
                    ? "The job has no mandatory certification requirement."
                    : "Resume certifications were compared with the stated requirement.",
                FindEvidenceLines(resumeText, new[] { "certification", "certified", "certificate" })),
            Criterion("resume-structure", "Resume structure", 4,
                SectionEvidenceScore(resumeText, new[] { "skills", "experience", "education", "projects", "summary" }),
                "Checks whether important ATS-readable resume sections are present.",
                FindEvidenceLines(resumeText, new[] { "skills", "experience", "education", "projects", "summary" })),
            Criterion("role-relevance", "Role-description relevance", 3,
                DescriptionOverlap(resumeText, job.Description),
                "Compares meaningful job-description terms with the immutable resume snapshot.",
                FindEvidenceLines(resumeText, SplitSignificantWords(job.Description).Take(6)))
        };

        var overall = Math.Round(criteria.Sum(item => item.Score * item.Weight / 100), 2);
        var semantic = await _resumeAIService.AnalyzeCandidateForCompanyAsync(
            resumeText,
            application.ResumeExtractedSkills ?? application.Skills,
            application.Qualification,
            application.Course,
            application.CollegeName,
            application.Experience,
            job.Title,
            job.Description,
            job.Skills,
            job.PreferredSkills,
            job.EducationRequirements,
            job.CertificationRequirements,
            job.Experience,
            job.RequiresPortfolio,
            cancellationToken);

        return new MatchIntelligenceReportDto
        {
            AnalysisMode = semantic.AnalysisMode,
            JobMatchScore = (int)Math.Round(overall),
            OverallMatchScore = overall,
            SemanticInsightScore = semantic.JobMatchScore,
            RecommendationBand = overall switch
            {
                >= 80 => "Strong evidence alignment",
                >= 60 => "Moderate evidence alignment",
                >= 40 => "Partial evidence alignment",
                _ => "Limited evidence alignment"
            },
            Summary = semantic.Summary,
            Strengths = semantic.Strengths,
            MatchedSkills = matchedRequired.Union(semantic.MatchedSkills, StringComparer.OrdinalIgnoreCase).ToList(),
            MissingSkills = missingRequired.Union(semantic.MissingSkills, StringComparer.OrdinalIgnoreCase).ToList(),
            MissingRequiredRequirements = missingRequired,
            Suggestions = semantic.Suggestions,
            InterviewFocus = semantic.InterviewFocus,
            ScoreBreakdown = criteria,
            HumanReviewChecklist = BuildHumanReviewChecklist(missingRequired, job)
        };
    }

    private static MatchCriterionDto Criterion(string key, string label, double weight, double score, string rationale, IEnumerable<string> evidence) =>
        new() { Key = key, Label = label, Weight = weight, Score = Math.Round(Math.Clamp(score, 0, 100), 2), Rationale = rationale,
            Evidence = evidence.Where(item => !string.IsNullOrWhiteSpace(item)).Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToList() };

    private static List<string> BuildHumanReviewChecklist(List<string> missingRequired, Job job)
    {
        var items = new List<string>
        {
            "Verify that resume claims reflect the candidate's actual contribution and level of ownership.",
            "Assess communication, problem solving and role context through a structured interview.",
            "Do not use protected personal characteristics or this score as an automatic rejection rule."
        };
        if (missingRequired.Count > 0) items.Insert(0, $"Ask for evidence of: {string.Join(", ", missingRequired)}.");
        if (job.RequiresPortfolio) items.Insert(0, "Review the candidate portfolio with the same rubric used for other applicants.");
        return items;
    }

    private static List<string> Split(string? value) => (value ?? string.Empty)
        .Split(new[] { ',', ';', '|', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(item => item.Length > 1).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private static string Normalize(string value) => Regex.Replace(value.ToLowerInvariant(), @"\s+", " ").Trim();
    private static bool HasEvidence(string text, string requirement) =>
        !string.IsNullOrWhiteSpace(requirement) && Regex.IsMatch(text, $@"(?<![\w+#.]){Regex.Escape(Normalize(requirement))}(?![\w+#.])", RegexOptions.IgnoreCase);
    private static double Ratio(int matched, int total, double emptyScore) => total == 0 ? emptyScore : (double)matched / total * 100;
    private static double RequirementScore(string evidence, string? requirement) =>
        string.IsNullOrWhiteSpace(requirement) ? 100 : Split(requirement).Any(item => HasEvidence(Normalize(evidence), item)) ? 100 : 0;
    private static double SectionEvidenceScore(string text, IEnumerable<string> markers)
    {
        var list = markers.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return Ratio(list.Count(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase)), list.Count, 0);
    }
    private static double DescriptionOverlap(string resume, string description)
    {
        var terms = SplitSignificantWords(description).ToList();
        return Ratio(terms.Count(term => HasEvidence(Normalize(resume), term)), terms.Count, 0);
    }
    private static IEnumerable<string> SplitSignificantWords(string value) => Regex.Matches(value.ToLowerInvariant(), @"[a-z][a-z+#.]{2,}")
        .Select(match => match.Value).Where(word => !StopWords.Contains(word)).Distinct();
    private static List<string> FindEvidenceLines(string text, IEnumerable<string> terms) => text
        .Split(new[] { '\r', '\n', '•' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(line => terms.Any(term => line.Contains(term, StringComparison.OrdinalIgnoreCase))).Take(5).ToList();
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    { "and", "the", "with", "for", "this", "that", "from", "will", "have", "are", "our", "your", "you", "job", "role", "work" };
}
