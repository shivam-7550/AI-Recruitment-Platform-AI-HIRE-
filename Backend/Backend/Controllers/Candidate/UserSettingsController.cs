using Backend.DTOs.UserSettings;
using Backend.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Backend.Data;
using Backend.Interfaces.Auth;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace Backend.Controllers.Candidate;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UserSettingsController : ControllerBase
{
    private readonly IUserSettingsService _service;

    public sealed record ChangePasswordRequest(
        [Required] string CurrentPassword,
        [Required, MinLength(8)] string NewPassword);

    public sealed record DeleteAccountRequest([Required] string Password);

    [Authorize(Roles = "User")]
    [HttpDelete("account")]
    public async Task<IActionResult> DeleteAccount(
        DeleteAccountRequest request,
        [FromServices] ApplicationDbContext db,
        [FromServices] IPasswordHasher hasher,
        [FromServices] IWebHostEnvironment environment,
        [FromServices] ILogger<UserSettingsController> logger,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user == null) return Unauthorized();
        if (!hasher.VerifyPassword(request.Password, user.PasswordHash))
            return BadRequest(new { message = "Password is incorrect." });

        var artifacts = new List<string>();
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var applications = db.JobApplications.Where(a => a.UserId == userId);
            var conversations = db.Conversations.Where(c => c.CandidateId == userId);
            artifacts.AddRange(await applications.Select(a => a.ResumeFilePath!).Where(p => p != null).ToListAsync(cancellationToken));
            artifacts.AddRange(await db.Resumes.Where(r => r.UserId == userId).Select(r => r.FilePath).ToListAsync(cancellationToken));
            await db.Messages.Where(m => m.SenderId == userId || conversations.Any(c => c.Id == m.ConversationId)).ExecuteDeleteAsync(cancellationToken);
            await conversations.ExecuteDeleteAsync(cancellationToken);
            await db.Interviews.Where(i => applications.Any(a => a.Id == i.ApplicationId)).ExecuteDeleteAsync(cancellationToken);
            await applications.ExecuteDeleteAsync(cancellationToken);
            await db.AIAnalysisResults.Where(x => x.RequestedByUserId == userId).ExecuteUpdateAsync(s => s.SetProperty(x => x.RequestedByUserId, (Guid?)null), cancellationToken);
            await db.ResumeAnalysisResults.Where(x => x.RequestedByUserId == userId).ExecuteUpdateAsync(s => s.SetProperty(x => x.RequestedByUserId, (Guid?)null), cancellationToken);
            await db.ApplicationStatusHistory.Where(x => x.ChangedByUserId == userId).ExecuteUpdateAsync(s => s.SetProperty(x => x.ChangedByUserId, (Guid?)null), cancellationToken);
            await db.Users.Where(u => u.Id == userId && u.Role == "User").ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
        foreach (var artifact in artifacts.Distinct())
        {
            var normalized = artifact.Replace('\\', '/');
            var parts = normalized.Split('/');
            if (parts.Length != 2 || parts[0] is not ("resumes" or "application-resumes") || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(parts[1]), "N", out _)) continue;
            try { System.IO.File.Delete(Path.Combine(environment.WebRootPath, parts[0], parts[1])); }
            catch (IOException ex) { logger.LogWarning(ex, "Could not remove deleted account resume artifact."); }
            catch (UnauthorizedAccessException ex) { logger.LogWarning(ex, "Could not remove deleted account resume artifact."); }
        }
        Response.Cookies.Delete("refreshToken", new CookieOptions { Path = "/" });
        return NoContent();
    }

    [HttpPut("password")]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordRequest request,
        [FromServices] ApplicationDbContext db,
        [FromServices] IPasswordHasher hasher,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();
        var user = await db.Users.FindAsync(new object[] { userId.Value }, cancellationToken);
        if (user == null) return Unauthorized();
        if (!hasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            return BadRequest(new { message = "Current password is incorrect." });

        user.PasswordHash = hasher.HashPassword(request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        var tokens = await db.RefreshTokens.Where(t => t.UserId == user.Id && t.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in tokens) token.RevokedAt = DateTime.UtcNow;
        db.AuditLogs.Add(new Backend.Models.AuditLog { ActorUserId = user.Id, EntityId = user.Id, EntityType = "User", Action = "PasswordChanged", Outcome = "Success" });
        await db.SaveChangesAsync(cancellationToken);
        return Ok(new { message = "Password changed successfully." });
    }

    public UserSettingsController(
        IUserSettingsService service)
    {
        _service = service;
    }

    // =========================================================
    // GET: api/UserSettings
    // =========================================================

    [HttpGet]
    public async Task<IActionResult> GetSettings(
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();

        if (userId == null)
        {
            return Unauthorized();
        }

        var settings =
            await _service.GetSettingsAsync(
                userId.Value,
                cancellationToken);

        if (settings == null)
        {
            return NotFound(
                new
                {
                    message = "User settings not found."
                });
        }

        return Ok(settings);
    }

    // =========================================================
    // PUT: api/UserSettings
    // =========================================================

    [HttpPut]
    public async Task<IActionResult> UpdateSettings(
        [FromBody] UpdateUserSettingsDto dto,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();

        if (userId == null)
        {
            return Unauthorized();
        }

        var settings =
            await _service.UpdateSettingsAsync(
                userId.Value,
                dto,
                cancellationToken);

        if (settings == null)
        {
            return NotFound(
                new
                {
                    message = "User not found."
                });
        }

        return Ok(settings);
    }

    // =========================================================
    // GET USER ID FROM JWT
    // =========================================================

    private Guid? GetUserId()
    {
        var claim =
            User.FindFirstValue(
                ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(claim))
        {
            return null;
        }

        return Guid.TryParse(
            claim,
            out var userId)
            ? userId
            : null;
    }
}
