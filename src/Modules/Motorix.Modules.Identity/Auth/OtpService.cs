using System.Security.Cryptography;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Identity.Entities;

namespace Motorix.Modules.Identity.Auth;

/// <summary>
/// OTP (01 §4): 6 أرقام، صلاحية 10 دقائق، الرمز يستهلك مرة واحدة (IsUsed)،
/// قفل بعد 5 محاولات فاشلة (Attempts). مربوط بالمستخدم الحالي (VerificationCodes.UserId).
/// </summary>
public sealed class OtpService : IOtpService
{
    private const int ExpiryMinutes = 10;
    private const int MaxFailedAttempts = 5;
    private const int CodeTypeEmail = 0;

    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ICurrentUser _currentUser;
    private readonly IMessageSender _messageSender;

    public OtpService(IAppDbContext db, IClock clock, ICurrentUser currentUser, IMessageSender messageSender)
    {
        _db = db;
        _clock = clock;
        _currentUser = currentUser;
        _messageSender = messageSender;
    }

    public async Task RequestAsync(string target, int type, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            throw new AppValidationException("target required");
        }

        var userId = _currentUser.RequireUserId();

        // منع الإغراق: رمز غير مستهلك سارٍ واحد لكل مستخدم/هدف/نوع
        var now = _clock.UtcNow;
        var hasActive = _db.Set<VerificationCodes>()
            .Any(v => v.UserId == userId && v.Target == target && v.Type == type && !v.IsUsed && v.ExpiresAt > now);
        if (hasActive)
        {
            throw new AppException(ErrorCodes.RateLimited, HttpStatus.TooManyRequests, "active code already exists");
        }

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        _db.Add(new VerificationCodes
        {
            UserId = userId,
            Target = target,
            Type = type,
            Code = code,
            ExpiresAt = now.AddMinutes(ExpiryMinutes),
            Attempts = 0,
            IsUsed = false,
            CreatedAt = now,
        });
        await _db.SaveChangesAsync(cancellationToken);

        var channel = type == CodeTypeEmail ? "email" : "sms";
        await _messageSender.SendAsync(target, $"Motorix verification code ({channel}): {code}", cancellationToken);
    }

    public async Task<bool> VerifyAsync(string target, int type, string code, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.RequireUserId();
        var now = _clock.UtcNow;
        var record = _db.Set<VerificationCodes>()
            .Where(v => v.UserId == userId && v.Target == target && v.Type == type && !v.IsUsed)
            .OrderByDescending(v => v.Id)
            .FirstOrDefault();

        if (record is null || record.ExpiresAt <= now)
        {
            throw new AppValidationException("invalid or expired code");
        }

        if (record.Attempts >= MaxFailedAttempts)
        {
            throw new AppException(ErrorCodes.RateLimited, HttpStatus.TooManyRequests, "too many failed attempts");
        }

        if (record.Code != code)
        {
            record.Attempts += 1;
            await _db.SaveChangesAsync(cancellationToken);
            throw new AppValidationException("invalid code");
        }

        // الرمز يُستهلك مرة واحدة (IsUsed) — لا يُستخدم مجدداً
        record.IsUsed = true;
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
