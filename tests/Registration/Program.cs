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
var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
config["Jwt:Key"] = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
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
        var password = Guid.NewGuid().ToString();
        var result = await auth.RegisterAsync(new() {
            Name = "Demo " + role, Email = email, Password = password, Role = role
        }, default);
        var id = result.ChallengeId ?? throw new Exception("Expected OTP");
        Check(inbox.Email == email && result.Token == null);
        Check(!(await auth.VerifyRegistrationAsync(id, inbox.Code == "000000" ? "111111" : "000000", default)).Success);
        Check(!await db.Users.AnyAsync(u => u.Email == email) && !await db.Companies.AnyAsync(c => c.Email == email));
        var verified = await auth.VerifyRegistrationAsync(id, inbox.Code, default);
        Check(verified.Success && verified.Role == role);
        Check(!(await auth.VerifyRegistrationAsync(id, inbox.Code, default)).Success);
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Email == email);
        Check(user.Role == role);
        var sent = inbox.Count;
        Check(!(await auth.LoginAsync(new() { Email = email, Password = "wrong" }, default)).Success);
        var login = new Backend.DTOs.Auth.LoginRequestDto { Email = email, Password = password };
        if (role == "Company")
        {
            var company = await db.Companies.SingleAsync(c => c.UserId == user.Id);
            Check(!company.IsActive && company.ApprovalStatus == "Pending");
            Check(!(await auth.LoginAsync(login, default)).Success);
            company.ApprovalStatus = "Approved";
            company.IsActive = true;
            await db.SaveChangesAsync();
        }
        var session = await auth.LoginAsync(login, default);
        Check(session.Success && session.ChallengeId == null && session.Token != null && session.RefreshToken != null);
        Check(inbox.Count == sent);
        Console.WriteLine($"PASS {role}: registration OTP, wrong password rejected, password login without email");
    }
}
finally
{
    await db.Database.EnsureDeletedAsync();
}

sealed class Inbox : IRegistrationMailer
{
    public int Count;
    public string Email = "", Code = "";
    public Task SendAsync(string email, string code, CancellationToken cancellationToken)
    {
        Count++;
        (Email, Code) = (email, code);
        return Task.CompletedTask;
    }
}
