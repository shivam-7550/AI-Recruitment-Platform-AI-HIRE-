using Backend.Data;
using Backend.Interfaces.Repositories;
using Backend.DTOs.Messages;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
namespace Backend.Repositories;
public class MessageRepository : IMessageRepository
{
    private readonly ApplicationDbContext _context;
    public MessageRepository(ApplicationDbContext context)
    {
        _context = context;
    }
    public async Task<List<ConversationSummaryDto>> GetCompanyConversationsAsync(
        Guid companyId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var summaries = await _context.Conversations
            .AsNoTracking()
            .Where(x => x.CompanyId == companyId)
            .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt)
            .Select(x => new ConversationSummaryDto
            {
                ConversationId = x.Id,
                CandidateId = x.CandidateId,
                CandidateName = x.Candidate.Name,
                CandidateProfileImage = x.Candidate.Profile == null ? null : x.Candidate.Profile.PhotoUrl,
                CompanyName = x.Company.CompanyName,
                CompanyLogoUrl = x.Company.LogoUrl,
                ApplicationId = x.ApplicationId,
                JobTitle = x.Application.Job.Title,
                ApplicationStatus = x.Application.Status,
                IsArchived = x.IsArchived
            })
            .ToListAsync(cancellationToken);
        if (summaries.Count == 0) return summaries;
        var ids = summaries.Select(x => x.ConversationId).ToArray();
        var messages = await _context.Messages.AsNoTracking()
            .Where(m => ids.Contains(m.ConversationId))
            .Select(m => new { m.ConversationId, m.Content, m.CreatedAt, m.SenderId, m.IsRead })
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync(cancellationToken);
        var grouped = messages.ToLookup(m => m.ConversationId);
        foreach (var summary in summaries)
        {
            var thread = grouped[summary.ConversationId];
            var latest = thread.FirstOrDefault();
            summary.LastMessage = latest?.Content;
            summary.LastMessageAt = latest?.CreatedAt;
            summary.UnreadCount = thread.Count(m => m.SenderId != userId && !m.IsRead);
        }
        return summaries;
    }
    public async Task<List<Conversation>> GetCandidateConversationsAsync(
    Guid userId,
    CancellationToken cancellationToken = default)
    {
        return await _context.Conversations
            .AsNoTracking()
            .AsSplitQuery()
            .Where(x => x.CandidateId == userId)
            .Include(x => x.Company)
            .Include(x => x.Candidate).ThenInclude(x => x.Profile)
            .Include(x => x.Application)
                .ThenInclude(x => x.Job)
            .Include(x => x.Messages)
            .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt)
            .ToListAsync(cancellationToken);
    }
    public async Task<Conversation?> GetConversationByIdAsync(
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        return await _context.Conversations
            .Include(x => x.Company)
            .Include(x => x.Candidate).ThenInclude(x => x.Profile)
            .Include(x => x.Application)
                .ThenInclude(x => x.Job)
            .FirstOrDefaultAsync(
                x => x.Id == conversationId,
                cancellationToken);
    }
    public async Task<List<Message>> GetMessagesAsync(
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        return await _context.Messages
            .AsNoTracking()
            .Where(x => x.ConversationId == conversationId)
            .Include(x => x.Sender)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(cancellationToken);
    }
    public async Task<Conversation?> FindExistingConversationAsync(
        Guid companyId,
        Guid candidateId,
        Guid applicationId,
        CancellationToken cancellationToken)
    {
        return await _context.Conversations
            .Include(x => x.Company)
            .Include(x => x.Candidate).ThenInclude(x => x.Profile)
            .Include(x => x.Application)
                .ThenInclude(x => x.Job)
            .FirstOrDefaultAsync(
                x =>
                    x.CompanyId == companyId &&
                    x.CandidateId == candidateId &&
                    x.ApplicationId == applicationId,
                cancellationToken);
    }
    public async Task AddConversationAsync(
        Conversation conversation,
        CancellationToken cancellationToken)
    {
        await _context.Conversations.AddAsync(
            conversation,
            cancellationToken);
    }
    public async Task AddMessageAsync(
        Message message,
        CancellationToken cancellationToken)
    {
        await _context.Messages.AddAsync(
            message,
            cancellationToken);
    }
    public async Task<int> MarkMessagesAsReadAsync(
        Guid conversationId,
        Guid readerUserId,
        CancellationToken cancellationToken)
    {
        var messages = await _context.Messages
            .Where(x =>
                x.ConversationId == conversationId &&
                x.SenderId != readerUserId &&
                !x.IsRead)
            .ToListAsync(cancellationToken);
        foreach (var message in messages)
        {
            message.IsRead = true;
            message.UpdatedAt = DateTime.UtcNow;
        }
        return messages.Count;
    }
    public async Task<int> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await _context.Conversations
            .Where(x =>
                x.CandidateId == userId ||
                x.Company.UserId == userId)
            .SelectMany(x => x.Messages)
            .CountAsync(
                x =>
                    x.SenderId != userId &&
                    !x.IsRead,
                cancellationToken);
    }
    public async Task SaveChangesAsync(
        CancellationToken cancellationToken)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }
}
