using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;

namespace Backend.Services.Auth;

public interface ILoginMailer
{
    Task SendAsync(string email, string code, bool registration, CancellationToken cancellationToken);
}

public sealed class LoginMailer(IConfiguration config) : ILoginMailer
{
    public async Task SendAsync(string email, string code, bool registration, CancellationToken cancellationToken)
    {
        var smtp = config.GetSection("Contact:Smtp");
        var sender = smtp["Username"];
        if (string.IsNullOrWhiteSpace(sender) || string.IsNullOrWhiteSpace(smtp["Host"])
            || string.IsNullOrWhiteSpace(smtp["Password"]))
            throw new InvalidOperationException("SMTP is not configured.");

        var purpose = registration ? "registration" : "sign-in";
        using var message = new MailMessage
        {
            From = new MailAddress(sender, "AIHire"),
            Subject = $"Your AIHire {purpose} code",
            Body = $"Your AIHire {purpose} code is {code}. It expires in 5 minutes.\n\n" +
                "Never share this code. " + (registration
                    ? "If you did not request an account, ignore this email."
                    : "If you did not request it, change your AIHire password.")
        };
        message.To.Add(new MailAddress(email));
        using var client = new SmtpClient(smtp["Host"], smtp.GetValue("Port", 587))
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(sender, smtp["Password"])
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        await client.SendMailAsync(message, timeout.Token);
    }
}

// Single application pool. Restarting the process invalidates pending codes.
public sealed class EmailOtp(ILoginMailer mailer, TimeProvider clock, ILogger<EmailOtp> logger) : IDisposable
{
    public record Account(Guid Id, string Email, string PasswordHash, string Role);
    public sealed record Registration(string Name, string Email, string PasswordHash, string Role)
        : Account(Guid.Empty, Email, PasswordHash, Role);
    private record Challenge(Account Account, byte[] Digest, DateTimeOffset Expires)
    {
        public int Attempts { get; set; }
    }

    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 12000 });
    private readonly object gate = new();
    private readonly byte[] secret = RandomNumberGenerator.GetBytes(32);
    private byte[] Digest(Guid id, string code) =>
        HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes($"{id:N}:{code}"));

    public static bool ValidAddress(string email) =>
        MailAddress.TryCreate(email, out var address) && address.Address == email
        && address.Host.Contains('.') && !address.Host.EndsWith('.');

    public async Task<Guid> SendAsync(Account account, CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        var now = clock.GetUtcNow();
        lock (gate)
        {
            var key = ("sends", account is Registration, account.Email.ToLowerInvariant());
            var sends = cache.Get<DateTimeOffset[]>(key)?
                .Where(time => now - time < TimeSpan.FromMinutes(15)).ToArray() ?? [];
            if (sends.Length >= 5 || (sends.Length > 0 && now - sends[^1] < TimeSpan.FromMinutes(1)))
                throw new OtpLimitException();
            cache.Set(key, sends.Append(now).ToArray(), new MemoryCacheEntryOptions()
                .SetSize(1).SetAbsoluteExpiration(TimeSpan.FromMinutes(15)));
        }
        var code = RandomNumberGenerator.GetInt32(1000000).ToString("D6");
        try
        {
            await mailer.SendAsync(account.Email, code, account is Registration, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Verification email failed ({Type})", ex.GetType().Name);
            throw new OtpDeliveryException();
        }
        lock (gate)
        {
            var key = ("active", account is Registration, account.Email.ToLowerInvariant());
            if (cache.TryGetValue<Guid>(key, out var previous)) cache.Remove(previous);
            cache.Set(id, new Challenge(account, Digest(id, code), clock.GetUtcNow().AddMinutes(5)),
                new MemoryCacheEntryOptions().SetSize(1).SetAbsoluteExpiration(TimeSpan.FromMinutes(5)));
            cache.Set(key, id, new MemoryCacheEntryOptions().SetSize(1).SetAbsoluteExpiration(TimeSpan.FromMinutes(5)));
        }
        return id;
    }

    public Account? Consume(Guid id, string code, bool registration = false)
    {
        lock (gate)
        {
            if (cache.Get<Challenge>(id) is not { } entry || entry.Expires <= clock.GetUtcNow()
                || (entry.Account is Registration) != registration
                || cache.Get<Guid>(("active", registration, entry.Account.Email.ToLowerInvariant())) != id) return null;
            var valid = CryptographicOperations.FixedTimeEquals(entry.Digest, Digest(id, code));
            if (valid || ++entry.Attempts >= 5) cache.Remove(id);
            return valid ? entry.Account : null;
        }
    }
    public void Dispose() => cache.Dispose();
}

public sealed class OtpLimitException : Exception;
public sealed class OtpDeliveryException : Exception;
