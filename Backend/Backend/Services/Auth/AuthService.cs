using Backend.Constants;
using Backend.Data;
using Backend.DTOs.Auth;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using Backend.Helpers;
using Backend.Interfaces.Auth;
using Backend.Interfaces.Repositories;
using Backend.Interfaces.Services;
namespace Backend.Services.Auth;
public sealed class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly ICompanyRepository _companyRepository;
    private readonly INotificationService _notificationService;
    private readonly ApplicationDbContext _dbContext;
    private readonly IConfiguration _configuration;
    private readonly IPasswordHasher _passwordHasher;
    private readonly EmailOtp _otp;
    public AuthService(
        EmailOtp otp,
        IUserRepository userRepository,
        IJwtTokenGenerator jwtTokenGenerator,
        ICompanyRepository companyRepository,
        INotificationService notificationService,
        ApplicationDbContext dbContext,
        IConfiguration configuration,
        IPasswordHasher passwordHasher)
    {
        _userRepository = userRepository;
        _jwtTokenGenerator = jwtTokenGenerator;
        _companyRepository = companyRepository;
        _notificationService = notificationService;
        _dbContext = dbContext;
        _configuration = configuration;
        _passwordHasher = passwordHasher;
        _otp = otp;
        
    }
    // ==========================================
    // REGISTER
    // ==========================================
    public Task<AuthResponseDto> RegisterAsync(RegisterRequestDto request, CancellationToken cancellationToken) => RegisterCoreAsync(request, null, cancellationToken);

    private async Task<AuthResponseDto> RegisterCoreAsync(
    RegisterRequestDto request,
        string? googleSubject,
    CancellationToken cancellationToken)
    {
        // ==========================================
        // Validate Request
        // ==========================================
        if (string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return Failure(
                "Email and password are required.");
        }
        if (!EmailOtp.ValidAddress(request.Email.Trim()))
            return Failure("Enter a valid email address.");
        if (request.Password.Length < 8)
        {
            return Failure(
                "Password must contain minimum 8 characters.");
        }
        // ==========================================
        // Normalize Email
        // ==========================================
        var email =
            request.Email
                .Trim()
                .ToLowerInvariant();
        // ==========================================
        // Validate Role
        // ==========================================
        var role =
            Roles.All.FirstOrDefault(
                r =>
                    r.Equals(
                        request.Role.Trim(),
                        StringComparison.OrdinalIgnoreCase));
        if (role is not (Roles.User or Roles.Company))
        {
            return Failure(
                "Registration allowed only for Candidate or Company.");
        }
        // ==========================================
        // Check Existing User
        // ==========================================
        var existingUser =
            await _userRepository.GetByEmailAsync(
                email,
                cancellationToken);
        if (existingUser != null)
        {
            return Failure(
                "Email already exists.");
        }
        // ==========================================
        var name = request.Name.Trim();
        if (name.Length is < 2 or > 150) return Failure("Enter a name between 2 and 150 characters.");
        var hash = _passwordHasher.HashPassword(request.Password);
        // GoogleIdentityVerifier already requires a verified email from Google.
        if (googleSubject != null)
            return await CreateAccountAsync(name, email, hash, role, googleSubject, cancellationToken);

        var id = await _otp.SendAsync(new EmailOtp.Registration(name, email, hash, role), cancellationToken);
        return new AuthResponseDto { Success = true, ChallengeId = id };
    }

    public async Task<AuthResponseDto> VerifyRegistrationAsync(Guid challengeId, string code, CancellationToken cancellationToken)
    {
        if (_otp.Consume(challengeId, code, registration: true) is not EmailOtp.Registration signup)
            return Failure("Invalid or expired code. Try the latest code or request another.");
        if (await _dbContext.Users.AnyAsync(u => u.Email == signup.Email, cancellationToken))
            return Failure("Email already registered. Please sign in.");
        return await CreateAccountAsync(signup.Name, signup.Email, signup.PasswordHash, signup.Role, null, cancellationToken);
    }

    private async Task<AuthResponseDto> CreateAccountAsync(string name, string email, string passwordHash,
        string role, string? googleSubject, CancellationToken cancellationToken)
    {
        // SQL Server Execution Strategy
        // ==========================================
        var strategy =
            _dbContext.Database.CreateExecutionStrategy();
        AuthResponseDto? result = null;
        await strategy.ExecuteAsync(async () =>
        {
            // ======================================
            // Transaction
            // ======================================
            await using var transaction =
                await _dbContext.Database
                    .BeginTransactionAsync(
                        cancellationToken);
            try
            {
                // ==================================
                // Create User
                // ==================================
                var user = new User
                {
                    Id = Guid.NewGuid(),

                    Name = name,

                    Email = email,

                    PasswordHash = passwordHash,
                    Role = role,
                    GoogleSubject = googleSubject
                };
                await _userRepository.AddAsync(
                    user,
                    cancellationToken);
                await _userRepository.SaveChangesAsync(
                    cancellationToken);
                // ==================================
                // Create Company
                // ==================================
                if (role == Roles.Company)
                {
                    var company = new Company
                    {
                        Id = Guid.NewGuid(),
                        UserId = user.Id,
                        CompanyName = user.Name,
                        Email = user.Email,
                        IsActive = false,
                        ApprovalStatus = "Pending",
                        CreatedAt = DateTime.UtcNow
                    };
                    await _companyRepository.AddCompanyAsync(
                        company,
                        cancellationToken);
                    await _companyRepository.SaveChangesAsync(
                        cancellationToken);
                    // ==================================
                    // Notify Admins
                    // ==================================
                    await _notificationService
                        .NotifyAdminsCompanyRegisteredAsync(
                            user.Id,
                            company.CompanyName,
                            cancellationToken);
                }
                // ==================================
                // Commit Transaction
                // ==================================
                await transaction.CommitAsync(
                    cancellationToken);
                // ==================================
                // Response
                // ==================================
                result = new AuthResponseDto
                {
                    Success = true,
                    Message =
                        "Registration successful.",
                    Role = user.Role
                };
            }
            catch
            {
                await transaction.RollbackAsync(
                    cancellationToken);
                throw;
            }
        });
        return result!;
    }
    // ==========================================
    // LOGIN
    // ==========================================
    public async Task<AuthResponseDto> GoogleLoginAsync(GoogleIdentity identity, string? registrationRole, string? companyName, string? existingPassword, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users.Include(u => u.Company).SingleOrDefaultAsync(u => u.GoogleSubject == identity.Subject, cancellationToken);
        if (user == null)
        {
            user = await _userRepository.GetUserWithCompanyAsync(identity.Email, cancellationToken);
            if (user != null)
            {
                if (user.Role == Roles.Admin) return Failure("Administrator accounts use password sign-in.");
                if (user.GoogleSubject != null) return Failure("This email is already linked to another Google account.");
                if (string.IsNullOrEmpty(existingPassword) || !_passwordHasher.VerifyPassword(existingPassword, user.PasswordHash))
                    return Failure("An account already exists. Enter its current password on the login page, then choose Google to link it securely.");
                user.GoogleSubject = identity.Subject;
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            else
            {
                if (registrationRole is not (Roles.User or Roles.Company)) return Failure("Please create a candidate or company account first.");
                var name = registrationRole == Roles.Company ? companyName?.Trim() : identity.Name;
                if (string.IsNullOrWhiteSpace(name) || name.Length > 150) return Failure("Please enter a valid account name.");
                var result = await RegisterCoreAsync(new RegisterRequestDto { Name = name, Email = identity.Email, Role = registrationRole, Password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)) }, identity.Subject, cancellationToken);
                if (!result.Success) return result;
                if (registrationRole == Roles.Company) { result.Message = "Company account created. Please wait for administrator approval before signing in."; return result; }
                user = await _dbContext.Users.Include(u => u.Company).SingleAsync(u => u.GoogleSubject == identity.Subject, cancellationToken);
            }
        }
        if (user.Role == Roles.Admin) return Failure("Administrator accounts use password sign-in.");
        return await IssueSessionAsync(user, cancellationToken);
    }

    public async Task<AuthResponseDto> LoginAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var email =
            request.Email
            .Trim()
            .ToLowerInvariant();
        var user =
            await _userRepository
            .GetUserWithCompanyAsync(email, cancellationToken);
        if (user == null || !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
            return Failure("Invalid email or password.");
        if (user.Role == Roles.Company && user.Company?.ApprovalStatus != "Approved")
            return Failure("Company account is not approved yet.");
        if (!EmailOtp.ValidAddress(user.Email)) return Failure("Invalid account email.");
        var id = await _otp.SendAsync(new(user.Id, user.Email, user.PasswordHash, user.Role), cancellationToken);
        return new AuthResponseDto { Success = true, ChallengeId = id };
    }

    public async Task<AuthResponseDto> VerifyLoginAsync(Guid challengeId, string code, CancellationToken cancellationToken)
    {
        const string invalid = "Invalid or expired code. Try the latest code or request another.";
        var account = _otp.Consume(challengeId, code);
        if (account == null) return Failure(invalid);
        var user = await _dbContext.Users.Include(u => u.Company)
            .SingleOrDefaultAsync(u => u.Id == account.Id, cancellationToken);
        if (user == null || user.PasswordHash != account.PasswordHash || user.Email != account.Email
            || user.Role != account.Role) return Failure(invalid);
        return await IssueSessionAsync(user, cancellationToken);
    }

    private async Task<AuthResponseDto> IssueSessionAsync(User user, CancellationToken cancellationToken)
    {
        // Company approval check
        if (user.Role == Roles.Company)
        {
            if (user.Company == null ||
               user.Company.ApprovalStatus != "Approved")
            {
                return Failure(
                    "Company account is not approved yet.");
            }
        }
        var accessToken =
            _jwtTokenGenerator
            .GenerateToken(user);
        var refresh =
            CreateRefreshToken(user.Id);
        _dbContext.RefreshTokens
            .Add(refresh.StoredToken);
        await _dbContext.SaveChangesAsync(
            cancellationToken);
        return new AuthResponseDto
        {
            Success = true,
            Message =
            "Login successful.",
            Token = accessToken,
            RefreshToken =
                refresh.RawToken,
            RefreshTokenExpiresAt =
                refresh.StoredToken.ExpiresAt,
            TokenExpiresAt =
                _jwtTokenGenerator
                .GetAccessTokenExpiration(),
            UserId = user.Id,
            Name = user.Name,
            Email = user.Email,
            Role = user.Role
        };
    }
    // ==========================================
    // REFRESH TOKEN
    // ==========================================
    public async Task<AuthResponseDto> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken)
    {
        // ==========================================
        // Validate Input
        // ==========================================
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return InvalidRefreshToken();
        }
        cancellationToken.ThrowIfCancellationRequested();
        // ==========================================
        // Hash Refresh Token
        // ==========================================
        var hash = HashToken(refreshToken);
        // ==========================================
        // Find Stored Refresh Token
        // ==========================================
        var storedToken =
            await _dbContext.RefreshTokens
                .Include(x => x.User)
                .ThenInclude(x => x.Company)
                .FirstOrDefaultAsync(
                    x => x.TokenHash == hash,
                    cancellationToken);
        // ==========================================
        // Validate Stored Token
        // ==========================================
        if (storedToken is null || !storedToken.IsActive)
        {
            return InvalidRefreshToken();
        }
        // ==========================================
        // Revoke Current Refresh Token
        // ==========================================
        storedToken.RevokedAt = DateTime.UtcNow;
        // ==========================================
        // Create New Refresh Token
        // ==========================================
        var newToken = CreateRefreshToken(
            storedToken.UserId);
        // ==========================================
        // Link Old Token -> New Token
        // ==========================================
        storedToken.ReplacedByTokenHash =
            newToken.StoredToken.TokenHash;
        // ==========================================
        // Store New Refresh Token
        // ==========================================
        _dbContext.RefreshTokens.Add(
            newToken.StoredToken);
        // ==========================================
        // Save Changes
        // ==========================================
        await _dbContext.SaveChangesAsync(
            cancellationToken);
        // ==========================================
        // Generate New Access Token
        // ==========================================
        var user = storedToken.User;
        var accessToken =
            _jwtTokenGenerator.GenerateToken(user);
        // ==========================================
        // Return Authentication Response
        // ==========================================
        return new AuthResponseDto
        {
            Success = true,
            Message = "Token refreshed.",
            Token = accessToken,
            RefreshToken = newToken.RawToken,
            RefreshTokenExpiresAt =
                newToken.StoredToken.ExpiresAt,
            TokenExpiresAt =
                _jwtTokenGenerator
                    .GetAccessTokenExpiration(),
            UserId = user.Id,
            Name = user.Name,
            Email = user.Email,
            Role = user.Role
        };
    }
    // ==========================================
    // LOGOUT
    // ==========================================
    public async Task RevokeRefreshTokenAsync(
        string refreshToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return;
        var hash =
            HashToken(refreshToken);
        var token =
            await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(
                x =>
                x.TokenHash == hash,
                cancellationToken);
        if (token != null &&
           token.RevokedAt == null)
        {
            token.RevokedAt =
                DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(
                cancellationToken);
        }
    }
    // ==========================================
    // HELPERS
    // ==========================================
    private (string RawToken, RefreshToken StoredToken)
        CreateRefreshToken(Guid userId)
    {
        var rawToken =
            Convert.ToBase64String(
                RandomNumberGenerator
                .GetBytes(64));
        var days =
            Convert.ToDouble(
                _configuration
                ["Jwt:RefreshTokenDurationInDays"]
                ?? "7");
        return
        (
            rawToken,
            new RefreshToken
            {
                UserId = userId,
                TokenHash =
                    HashToken(rawToken),
                ExpiresAt =
                    DateTime.UtcNow
                    .AddDays(days)
            }
        );
    }
    private static string HashToken(
        string token)
    {
        return Convert.ToHexString(
            SHA256.HashData(
                Encoding.UTF8
                .GetBytes(token)));
    }
    private static AuthResponseDto Failure(
        string message)
    {
        return new AuthResponseDto
        {
            Success = false,
            Message = message
        };
    }
    private static AuthResponseDto InvalidRefreshToken()
    {
        return Failure(
            "Refresh token is invalid or expired.");
    }
}
