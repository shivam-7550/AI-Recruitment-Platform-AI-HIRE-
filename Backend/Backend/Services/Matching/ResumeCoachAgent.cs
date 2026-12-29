using System.Text.RegularExpressions;
using Backend.DTOs.Resume;
using Backend.Interfaces.Repositories;
using Backend.Interfaces.Services;
using Backend.Models;
using Backend.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Backend.Services.Matching;

public sealed class ResumeCoachAgent : IResumeCoachAgent
{
    private readonly IResumeRepository _resumeRepository;
    private readonly IResumeService _resumeService;
    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _configuration;

    public ResumeCoachAgent(IResumeRepository resumeRepository, IResumeService resumeService, ApplicationDbContext db, IConfiguration configuration)
    {
        _resumeRepository = resumeRepository;
        _resumeService = resumeService;
        _db = db;
        _configuration = configuration;
    }

    public async Task<ResumeCoachReportDto> AnalyzeAndCoachAsync(
        Guid userId,
        Guid resumeId,
        CancellationToken cancellationToken = default)
    {
        var resume = await _resumeRepository.GetResumeByUserIdAsync(userId, cancellationToken);
        if (resume is null || resume.Id != resumeId) throw new KeyNotFoundException("Resume not found.");
        if (string.IsNullOrWhiteSpace(resume.ResumeText)) throw new InvalidOperationException("Resume text is empty.");

        var insights = await _resumeService.AnalyzeResumeAsync(userId, resumeId, cancellationToken);
        var text = resume.ResumeText;
        var sections = new List<ResumeSectionScoreDto>
        {
            Section("contact", "Contact details", 5, ContactScore(text), "Make email and phone details easy for recruiters and parsers to find.", Find(text, new[] { "@", "linkedin", "github" })),
            Section("summary", "Professional summary", 10, MarkerScore(text, new[] { "summary", "profile", "objective" }), "Open with a concise target role, experience level and strongest evidence.", Find(text, new[] { "summary", "profile", "objective" })),
            Section("skills", "Skills", 20, SkillsScore(resume), "Use a focused skills section and support important skills in experience or projects.", Split(resume.ExtractedSkills).Take(8)),
            Section("experience", "Experience", 20, ExperienceScore(text, resume), "Use clear role dates and achievement-oriented bullets for each position.", Find(text, new[] { "experience", "employment", "worked", "developed", "managed" })),
            Section("achievements", "Measurable achievements", 15, AchievementScore(text), "Add truthful numbers, scope or outcomes where you can support them.", FindRegex(text, @"\b\d+\s*(%|percent|users|customers|clients|projects|months|years)\b")),
            Section("education", "Education", 10, MarkerScore(text, new[] { "education", "university", "college", "bachelor", "master", "degree" }), "State degree, institution and completion year consistently.", Find(text, new[] { "education", "university", "college", "bachelor", "master" })),
            Section("projects", "Projects and portfolio", 10, MarkerScore(text, new[] { "project", "portfolio", "github" }), "Show what you built, your contribution, technologies and outcome.", Find(text, new[] { "project", "portfolio", "github" })),
            Section("certifications", "Certifications", 5, OptionalSectionScore(text, new[] { "certification", "certified", "certificate" }), "List relevant certifications with issuer and year; omit this section if none apply.", Find(text, new[] { "certification", "certified", "certificate" })),
            Section("structure", "ATS-readable structure", 5, StructureScore(text), "Prefer standard headings, concise bullets and a simple reading order.", Find(text, new[] { "skills", "experience", "education", "projects", "summary" }))
        };

        var score = Math.Round(sections.Sum(section => section.Score * section.Weight / 100), 2);
        var priorities = sections.Where(section => section.Score < 70).OrderByDescending(section => section.Weight * (100 - section.Score)).Take(4)
            .Select(section => $"Improve {section.Label.ToLowerInvariant()}: {section.Feedback}").ToList();

        var suggestions = insights.Suggestions ?? new List<string>();
        foreach (var priority in priorities.Where(priority => !suggestions.Contains(priority, StringComparer.OrdinalIgnoreCase))) suggestions.Add(priority);

        resume.ATSScore = score;
        await _resumeRepository.UpdateResumeAsync(resume, cancellationToken);
        var report = new ResumeCoachReportDto
        {
            AnalysisMode = insights.AnalysisMode,
            ATSScore = score,
            ReadinessBand = score switch { >= 85 => "Highly ATS-ready", >= 70 => "Good foundation", >= 50 => "Needs targeted improvement", _ => "Needs a stronger structure" },
            Summary = insights.Summary,
            Strengths = insights.Strengths ?? new List<string>(),
            MatchedSkills = insights.MatchedSkills ?? new List<string>(),
            MissingSkills = insights.MissingSkills ?? new List<string>(),
            Suggestions = suggestions,
            SectionBreakdown = sections,
            TopPriorities = priorities
        };
        _db.ResumeAnalysisResults.Add(new ResumeAnalysisResult { ResumeId = resume.Id, RequestedByUserId = userId, AnalysisMode = report.AnalysisMode, AlgorithmVersion = "resume-coach-1.0", ModelName = report.AnalysisMode == "AI" ? _configuration["GeminiSettings:Model"] : null, Score = (decimal)score, ResultJson = JsonSerializer.Serialize(report), InputHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))) });
        await _resumeRepository.SaveChangesAsync(cancellationToken);
        return report;
    }

    private static ResumeSectionScoreDto Section(string key, string label, double weight, double score, string feedback, IEnumerable<string> evidence) =>
        new() { Key = key, Label = label, Weight = weight, Score = Math.Round(Math.Clamp(score, 0, 100), 2), Feedback = feedback,
            Evidence = evidence.Where(item => !string.IsNullOrWhiteSpace(item)).Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToList() };
    private static double ContactScore(string text) { var score = 0d; if (Regex.IsMatch(text, @"[\w.+-]+@[\w.-]+\.[a-z]{2,}", RegexOptions.IgnoreCase)) score += 50; if (Regex.IsMatch(text, @"(?:\+?91[-\s]?)?[6-9]\d{9}")) score += 35; if (Regex.IsMatch(text, @"linkedin|github|portfolio", RegexOptions.IgnoreCase)) score += 15; return score; }
    private static double SkillsScore(Resume resume) => Math.Min(100, Split(resume.ExtractedSkills).Count * 12.5);
    private static double ExperienceScore(string text, Resume resume) { var score = MarkerScore(text, new[] { "experience", "employment", "work history" }) * .45; if (resume.ExperienceYears > 0 || Regex.IsMatch(text, @"\b\d+\+?\s+years?\b", RegexOptions.IgnoreCase)) score += 25; if (Regex.IsMatch(text, @"\b(developed|built|managed|led|designed|implemented|delivered)\b", RegexOptions.IgnoreCase)) score += 30; return Math.Min(100, score); }
    private static double AchievementScore(string text) { var count = Regex.Matches(text, @"\b\d+\s*(%|percent|users|customers|clients|projects|months|years)\b", RegexOptions.IgnoreCase).Count; return Math.Min(100, count * 25); }
    private static double OptionalSectionScore(string text, string[] markers) => markers.Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase)) ? 100 : 70;
    private static double MarkerScore(string text, string[] markers) => Math.Min(100, markers.Count(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase)) * (100d / Math.Min(3, markers.Length)));
    private static double StructureScore(string text) { var sections = new[] { "summary", "skills", "experience", "education", "projects" }; return sections.Count(section => text.Contains(section, StringComparison.OrdinalIgnoreCase)) * 20; }
    private static List<string> Split(string? value) => (value ?? string.Empty).Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    private static List<string> Find(string text, IEnumerable<string> markers) => text.Split(new[] { '\r', '\n', '•' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(line => markers.Any(marker => line.Contains(marker, StringComparison.OrdinalIgnoreCase))).Take(5).ToList();
    private static List<string> FindRegex(string text, string pattern) => text.Split(new[] { '\r', '\n', '•' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(line => Regex.IsMatch(line, pattern, RegexOptions.IgnoreCase)).Take(5).ToList();
}
