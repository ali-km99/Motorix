using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Catalog;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Sharing;
using Motorix.Modules.Marketplace.Dtos;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>
/// مشاركات السيارات: روابط برمز + إحصاءات مشاهدات + نماذج تواصل (docs/01 §3.4).
/// الإدارة على بيانات المستأجر (فلاتر العزل)؛ الصفحة العامة متجاوزةً الفلاتر (docs/04 §3).
/// المسار يُولَّد من ShareLinks فقط (إصلاح B5).
/// </summary>
public sealed class ShareService(
    IAppDbContext db,
    IClock clock,
    ITenantContext tenant,
    ICarReadModel cars,
    IShowroomReadModel showrooms,
    IMemoryCache cache,
    Motorix.BuildingBlocks.Subscriptions.ISubscriptionGuard subscriptions) : IShareService
{
    private const int MaxContactSubmissions = 200;

    public async Task<ShareDto> CreateAsync(long carId, string? contactAddress, DateTime? expiresAt, CancellationToken ct)
    {
        var tenantId = tenant.RequireTenant();

        // ميزة الخطة: QrSharing (docs/01 §3.6 — 403 عند التجاوز)
        subscriptions.EnsureFeature(tenantId, "QrSharing");

        var car = await cars.GetStateByIdAsync(carId, ct);
        if (car is null || car.TenantId != tenantId)
        {
            throw new NotFoundException("car not found");
        }

        var token = GenerateToken();
        var share = new Entities.PublicShares
        {
            TenantId = tenantId,
            CarId = carId,
            Token = token,
            ContactAddress = contactAddress,
            ExpiresAt = expiresAt,
            IsActive = true,
            ViewsCount = 0,
            CreatedAt = clock.UtcNow,
        };
        db.Add(share);
        await db.SaveChangesAsync(ct);
        return Map(share);
    }

    public async Task<IReadOnlyList<ShareDto>> ListByCarAsync(long carId, CancellationToken ct)
    {
        var tenantId = tenant.RequireTenant();
        var car = await cars.GetStateByIdAsync(carId, ct);
        if (car is null || car.TenantId != tenantId)
        {
            throw new NotFoundException("car not found");
        }

        var rows = db.Set<Entities.PublicShares>()
            .Where(s => s.CarId == carId)
            .OrderByDescending(s => s.CreatedAt)
            .ToList();
        return rows.Select(Map).ToList();
    }

    public async Task<bool> DeactivateAsync(long shareId, CancellationToken ct)
    {
        var share = db.Set<Entities.PublicShares>().FirstOrDefault(s => s.Id == shareId);
        if (share is null)
        {
            return false;
        }

        share.IsActive = false;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public Task<IReadOnlyList<ContactSubmission>> GetContactsAsync(long shareId, CancellationToken ct)
    {
        var share = db.Set<Entities.PublicShares>().FirstOrDefault(s => s.Id == shareId);
        return Task.FromResult<IReadOnlyList<ContactSubmission>>(
            share is null ? throw new NotFoundException("share not found") : ParseContacts(share.ContactsJson));
    }

    public async Task<SharePageDto> GetPageAsync(string token, string? ipAddress, string? userAgent, CancellationToken ct)
    {
        var share = FindActive(token);

        // تخزين مؤقت لصفحة المشاركة (docs/04 §6) — التسجيل خارج الكاش
        var cacheKey = "share:" + token;
        if (!cache.TryGetValue<SharePageDto>(cacheKey, out var page) || page is null)
        {
            page = await ComposePageAsync(share, ct);
            cache.Set(cacheKey, page, TimeSpan.FromSeconds(60));
        }

        db.Add(new Entities.ShareViews
        {
            ShareId = share.Id,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            ViewedAt = clock.UtcNow,
        });
        share.ViewsCount += 1;
        await db.SaveChangesAsync(ct);
        return page;
    }

    public async Task SubmitContactAsync(string token, ContactSubmissionRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Phone) || string.IsNullOrWhiteSpace(request.Message))
        {
            throw new AppValidationException("name, phone and message are required");
        }

        var share = FindActive(token);
        var contacts = ParseContacts(share.ContactsJson).ToList();
        if (contacts.Count >= MaxContactSubmissions)
        {
            throw new AppValidationException("contact submissions limit reached");
        }

        contacts.Add(new ContactSubmission(request.Name.Trim(), request.Phone.Trim(), request.Message.Trim(), clock.UtcNow));
        share.ContactsJson = JsonSerializer.Serialize(contacts);
        await db.SaveChangesAsync(ct);
    }

    private Entities.PublicShares FindActive(string token)
    {
        var key = token.Trim();
        var share = db.SetUnfiltered<Entities.PublicShares>().FirstOrDefault(s => s.Token == key && s.IsActive);
        if (share is null || (share.ExpiresAt is not null && share.ExpiresAt <= clock.UtcNow))
        {
            throw new NotFoundException("share not found");
        }

        return share;
    }

    private async Task<SharePageDto> ComposePageAsync(Entities.PublicShares share, CancellationToken ct)
    {
        var state = await cars.GetStateByIdAsync(share.CarId, ct);
        var details = state is null ? null : await cars.GetPublishedBySlugAsync(state.Slug, ct);
        var showroom = state is null ? null : await showrooms.GetActiveByIdAsync(state.TenantId, ct);
        if (details is null || showroom is null)
        {
            throw new NotFoundException("car not found");
        }

        var car = details.Car with
        {
            ShowroomName = showroom.Showroom.Name,
            ShowroomSlug = showroom.Showroom.Slug,
            ShowroomVerified = showroom.Showroom.Verified,
            ShowroomCity = showroom.Showroom.City,
        };
        var filled = details with
        {
            Car = car,
            ShowroomPhone = showroom.Phone,
            ShowroomEmail = showroom.Email,
            ShowroomLogoUrl = showroom.Showroom.LogoUrl,
            ShowroomCoverUrl = showroom.CoverUrl,
            ShowroomWorkingHours = showroom.WorkingHours,
            ShowroomAddress = showroom.Address,
        };
        return new SharePageDto(ShareLinks.Share(share.Token), share.ContactAddress, filled);
    }

    private static IReadOnlyList<ContactSubmission> ParseContacts(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? []
            : JsonSerializer.Deserialize<List<ContactSubmission>>(json) ?? [];

    private string GenerateToken()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            var exists = db.SetUnfiltered<Entities.PublicShares>().Any(s => s.Token == token);
            if (!exists)
            {
                return token;
            }
        }

        throw new AppException(ErrorCodes.Internal, 500, "token generation failed");
    }

    private static ShareDto Map(Entities.PublicShares share) => new(
        share.Id,
        share.CarId,
        share.Token,
        ShareLinks.Share(share.Token),
        share.ContactAddress,
        share.ExpiresAt,
        share.IsActive,
        share.ViewsCount,
        share.CreatedAt);
}
