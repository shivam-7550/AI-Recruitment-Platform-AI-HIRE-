using Backend.Data;
using Backend.Helpers;
using Backend.Repositories;
using Backend.Services.Auth;
using Backend.Services.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

var database = $"AIHireRegistrationTest_{Guid.NewGuid():N}";
var options = new DbContextOptionsBuilder<ApplicationDbContext>()
    .UseSqlServer($"Server=.;Database={database};Integrated Security=True;TrustServerCertificate=True").Options;
await using var db = new ApplicationDbContext(options);
var config = new ConfigurationBuilder().Build();
var inbox = new Inbox();
using var otp = new EmailOtp(inbox, TimeProvider.System, NullLogger<EmailOtp>.Instance);
var auth = new AuthService(otp, new UserRepository(db), new JwtTokenGenerator(config),
    new CompanyRepository(db), new NotificationService(db, new NotificationRepository(db)), db, config, new PasswordHasher());
void Check(bool condition) { if (!condition) throw new Exception("Registration assertion failed"); }
if (!await db.Database.EnsureCreatedAsync()) throw new Exception("Expected a fresh database");
try
{
    foreach (var role in new[] { "User", "Company" })
    {
        var email = $"{role.ToLowerInvariant()}@example.invalid";
        var result = await auth.RegisterAsync(new() {
            Name = "Demo " + role, Email = email, Password = Guid.NewGuid().ToString(), Role = role
        }, default);
        var id = result.ChallengeId ?? throw new Exception("Expected OTP");
        Check(inbox.Email == email && result.Token == null);
        Check(!(await auth.VerifyLoginAsync(id, inbox.Code, default)).Success);
        Check(!(await auth.VerifyRegistrationAsync(id, inbox.Code == "000000" ? "111111" : "000000", default)).Success);
        Check(!await db.Users.AnyAsync(u => u.Email == email) && !await db.Companies.AnyAsync(c => c.Email == email));
        var verified = await auth.VerifyRegistrationAsync(id, inbox.Code, default);
        Check(verified.Success && verified.Role == role);
        Check(!(await auth.VerifyRegistrationAsync(id, inbox.Code, default)).Success);
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Email == email);
        Check(user.Role == role);
        if (role == "Company")
            Check(await db.Companies.AnyAsync(c => c.UserId == user.Id && !c.IsActive && c.ApprovalStatus == "Pending"));
        Console.WriteLine($"PASS {role}: no early account, verification, role and replay protection");
    }
}
finally
{
    await db.Database.EnsureDeletedAsync();
}

sealed class Inbox : ILoginMailer
{
    public string Email = "", Code = "";
    public Task SendAsync(string email, string code, bool registration, CancellationToken cancellationToken)
    {
        if (!registration) throw new Exception("Incorrect code purpose");
        (Email, Code) = (email, code);
        return Task.CompletedTask;
    }
}
