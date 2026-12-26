using Backend.DTOs.Matching;
using Backend.Models;

namespace Backend.Interfaces.Services;

public interface IMatchIntelligenceAgent
{
    Task<MatchIntelligenceReportDto> ResearchAndCompareAsync(
        JobApplication application,
        Job job,
        CancellationToken cancellationToken = default);
}
