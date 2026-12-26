using Backend.DTOs.Resume;

namespace Backend.Interfaces.Services;

public interface IResumeCoachAgent
{
    Task<ResumeCoachReportDto> AnalyzeAndCoachAsync(
        Guid userId,
        Guid resumeId,
        CancellationToken cancellationToken = default);
}
