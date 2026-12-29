using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

public sealed class Skill : BaseEntity
{
    [MaxLength(150)] public string Name { get; set; } = string.Empty;
    [MaxLength(150)] public string NormalizedName { get; set; } = string.Empty;
}

public sealed class JobSkill
{
    public Guid JobId { get; set; }
    public Guid SkillId { get; set; }
    public bool IsRequired { get; set; }
}

public sealed class CandidateSkill
{
    public Guid UserId { get; set; }
    public Guid SkillId { get; set; }
    [MaxLength(30)] public string Source { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class AIAnalysisResult : BaseEntity
{
    public Guid ApplicationId { get; set; }
    public Guid? RequestedByUserId { get; set; }
    [MaxLength(20)] public string AnalysisMode { get; set; } = string.Empty;
    [MaxLength(50)] public string AlgorithmVersion { get; set; } = string.Empty;
    [MaxLength(100)] public string? ModelName { get; set; }
    public decimal Score { get; set; }
    public string ResultJson { get; set; } = "{}";
    [MaxLength(64)] public string InputHash { get; set; } = string.Empty;
}

public sealed class ResumeAnalysisResult : BaseEntity
{
    public Guid ResumeId { get; set; }
    public Guid? RequestedByUserId { get; set; }
    [MaxLength(20)] public string AnalysisMode { get; set; } = string.Empty;
    [MaxLength(50)] public string AlgorithmVersion { get; set; } = string.Empty;
    [MaxLength(100)] public string? ModelName { get; set; }
    public decimal Score { get; set; }
    public string ResultJson { get; set; } = "{}";
    [MaxLength(64)] public string InputHash { get; set; } = string.Empty;
}

public sealed class ApplicationStatusHistory : BaseEntity
{
    public Guid ApplicationId { get; set; }
    [MaxLength(50)] public string? PreviousStatus { get; set; }
    [MaxLength(50)] public string NewStatus { get; set; } = string.Empty;
    public Guid? ChangedByUserId { get; set; }
    [MaxLength(500)] public string? Reason { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

public sealed class AuditLog : BaseEntity
{
    public Guid? ActorUserId { get; set; }
    [MaxLength(100)] public string Action { get; set; } = string.Empty;
    [MaxLength(80)] public string EntityType { get; set; } = string.Empty;
    public Guid? EntityId { get; set; }
    [MaxLength(30)] public string Outcome { get; set; } = string.Empty;
    public string? DetailsJson { get; set; }
}
