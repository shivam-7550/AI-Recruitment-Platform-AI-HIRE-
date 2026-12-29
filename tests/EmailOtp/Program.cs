using Backend.Services.Auth;
using Microsoft.Extensions.Logging.Abstractions;

var clock = new Clock();
var mail = new Mailbox();
using var otp = new EmailOtp(mail, clock, NullLogger<EmailOtp>.Instance);
var account = new EmailOtp.Account(Guid.NewGuid(), "demo@example.invalid", "hash", "User");
Task<Guid> Send() => otp.SendAsync(account, default);
void Check(bool ok) { if (!ok) throw new Exception("OTP assertion failed"); }
Check(!EmailOtp.ValidAddress("name@local") && EmailOtp.ValidAddress(account.Email));
var first = await Send();
var pending = new EmailOtp.Registration("New company", account.Email, "hash", "Company");
var loginCode = mail.Code;
Check(otp.Consume(first, loginCode, registration: true) == null);
var signup = await otp.SendAsync(pending, default);
Check(otp.Consume(signup, mail.Code) == null);
Check(otp.Consume(signup, mail.Code, registration: true) == pending);
Check(otp.Consume(signup, mail.Code, registration: true) == null);
var candidate = pending with { Role = "User", Email = "candidate@example.invalid" };
var next = await otp.SendAsync(candidate, default);
Check(otp.Consume(next, mail.Code, registration: true) == candidate);
Check(mail.Code.Length == 6);
try { await Send(); throw new Exception("Cooldown missing"); } catch (OtpLimitException) { }
clock.Advance(1);
var old = loginCode;
var second = await Send();
Check(otp.Consume(first, old) == null);
for (int i = 0; i < 5; i++)
    Check(otp.Consume(second, mail.Code == "000000" ? "111111" : "000000") == null);
Check(otp.Consume(second, mail.Code) == null);
clock.Advance(1);
var third = await Send();
clock.Advance(5);
Check(otp.Consume(third, mail.Code) == null);
var fourth = await Send();
Check(Enumerable.Range(0, 10).AsParallel().Count(_ => otp.Consume(fourth, mail.Code) == account) == 1);
clock.Advance(1);
await Send();
clock.Advance(1);
try { await Send(); throw new Exception("Send limit missing"); } catch (OtpLimitException) { }
clock.Advance(16);
mail.Fail = true;
try { await Send(); throw new Exception("Delivery failure ignored"); } catch (OtpDeliveryException) { }
Console.WriteLine("PASS: address, cooldown, resend, attempts, expiry, concurrent reuse, sending limits, delivery failure");

sealed class Clock : TimeProvider
{
    private DateTimeOffset now = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => now;
    public void Advance(int minutes) => now = now.AddMinutes(minutes);
}

sealed class Mailbox : ILoginMailer
{
    public string Code = "";
    public bool Fail;
    public Task SendAsync(string email, string code, bool registration, CancellationToken cancellationToken)
    {
        if (Fail) throw new InvalidOperationException();
        Code = code;
        return Task.CompletedTask;
    }
}
