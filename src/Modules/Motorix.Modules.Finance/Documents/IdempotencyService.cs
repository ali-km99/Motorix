using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Documents;

/// <summary>
/// تنفيذ ذري بمفتاح Idempotency-Key: أول طلب ينفّذ ويخزّن ملخص النتيجة؛
/// إعادة الإرسال بنفس المفتاح والطلب ترجع نفس النتيجة؛ تغيّر الطلب بنفس المفتاح = 409.
/// </summary>
public sealed class IdempotencyService : IIdempotencyService
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;

    public IdempotencyService(IAppDbContext db, IClock clock, ITenantContext tenantContext)
    {
        _db = db;
        _clock = clock;
        _tenantContext = tenantContext;
    }

    public async Task<T> ExecuteAsync<T>(
        string key,
        string endpoint,
        string requestHash,
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new AppValidationException("Idempotency-Key header is required");
        }

        var tenantId = _tenantContext.RequireTenant();
        var existing = _db.Set<IdempotencyKeys>()
            .FirstOrDefault(k => k.TenantId == tenantId && k.Key == key);

        if (existing is not null)
        {
            if (existing.RequestHash != requestHash)
            {
                throw new AppException(ErrorCodes.IdempotencyConflict, HttpStatus.Conflict, "idempotency key reused with different payload");
            }

            return existing.ResponseSnapshot is null
                ? throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "original request still in flight")
                : JsonSerializer.Deserialize<T>(existing.ResponseSnapshot)!;
        }

        var result = await action(cancellationToken);

        _db.Add(new IdempotencyKeys
        {
            TenantId = tenantId,
            Key = key,
            Endpoint = endpoint,
            RequestHash = requestHash,
            ResponseSnapshot = JsonSerializer.Serialize(result),
            CreatedAt = _clock.UtcNow,
            ExpiresAt = _clock.UtcNow.AddHours(24),
        });
        await _db.SaveChangesAsync(cancellationToken);
        return result;
    }

    public string HashRequest(object request)
    {
        var json = JsonSerializer.Serialize(request);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
    }
}
