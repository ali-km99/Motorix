using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Catalog;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Marketplace.Dtos;

namespace Motorix.Modules.Marketplace.Services;

/// <summary>
/// توثيق المعارض: طلب بمستندات → مراجعة مشرف → شارة (Tenants.VerificationStatus).
/// الطلب من المالك لمستأجره (فلاتر العزل)؛ المراجعة من مراجع المنصة عبر IShowroomReadModel.
/// </summary>
public sealed class VerificationService(
    IAppDbContext db,
    IClock clock,
    ITenantContext tenant,
    ICurrentUser currentUser,
    IShowroomReadModel showrooms) : IVerificationService
{
    public async Task<VerificationRequestDto> SubmitAsync(SubmitVerificationRequest request, CancellationToken ct)
    {
        var tenantId = tenant.RequireTenant();
        if (request.Documents is null || request.Documents.Count == 0)
        {
            throw new AppValidationException("at least one document is required");
        }

        foreach (var document in request.Documents)
        {
            if (string.IsNullOrWhiteSpace(document.DocumentType) || string.IsNullOrWhiteSpace(document.FileUrl))
            {
                throw new AppValidationException("document type and file url are required");
            }
        }

        var pending = db.Set<Entities.DealerVerifications>()
            .Any(v => v.TenantId == tenantId && v.Status == VerificationRequestStatus.Pending);
        if (pending)
        {
            throw new ConflictException("a pending verification request already exists");
        }

        var current = await showrooms.GetVerificationStatusAsync(tenantId, ct);
        if (current == VerificationRequestStatus.Approved)
        {
            throw new ConflictException("showroom is already verified");
        }

        var verification = new Entities.DealerVerifications
        {
            TenantId = tenantId,
            Status = VerificationRequestStatus.Pending,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            SubmittedAt = clock.UtcNow,
        };
        db.Add(verification);
        await db.SaveChangesAsync(ct);

        var docs = new List<Entities.VerificationDocuments>();
        foreach (var document in request.Documents)
        {
            var row = new Entities.VerificationDocuments
            {
                VerificationId = verification.Id,
                DocumentType = document.DocumentType.Trim(),
                FileUrl = document.FileUrl.Trim(),
            };
            docs.Add(row);
            db.Add(row);
        }

        await db.SaveChangesAsync(ct);
        _ = await showrooms.SetVerificationStatusAsync(tenantId, VerificationRequestStatus.Pending, ct);
        return Map(verification, docs);
    }

    public Task<VerificationRequestDto?> GetMyAsync(CancellationToken ct)
    {
        var tenantId = tenant.RequireTenant();
        var verification = db.Set<Entities.DealerVerifications>()
            .Where(v => v.TenantId == tenantId)
            .OrderByDescending(v => v.SubmittedAt)
            .FirstOrDefault();
        if (verification is null)
        {
            return Task.FromResult<VerificationRequestDto?>(null);
        }

        var docs = db.Set<Entities.VerificationDocuments>()
            .Where(d => d.VerificationId == verification.Id)
            .ToList();
        return Task.FromResult<VerificationRequestDto?>(Map(verification, docs));
    }

    public Task<IReadOnlyList<VerificationRequestDto>> ListPendingAsync(CancellationToken ct)
    {
        var rows = db.Set<Entities.DealerVerifications>()
            .Where(v => v.Status == VerificationRequestStatus.Pending)
            .OrderByDescending(v => v.SubmittedAt)
            .ToList();
        var result = new List<VerificationRequestDto>();
        foreach (var verification in rows)
        {
            var docs = db.Set<Entities.VerificationDocuments>()
                .Where(d => d.VerificationId == verification.Id)
                .ToList();
            result.Add(Map(verification, docs));
        }

        return Task.FromResult<IReadOnlyList<VerificationRequestDto>>(result);
    }

    public Task<VerificationRequestDto> ApproveAsync(long verificationId, CancellationToken ct)
    {
        _ = currentUser.RequireUserId();
        return ReviewAsync(verificationId, VerificationRequestStatus.Approved, null, ct);
    }

    public Task<VerificationRequestDto> RejectAsync(long verificationId, string rejectionReason, CancellationToken ct)
    {
        _ = currentUser.RequireUserId();
        if (string.IsNullOrWhiteSpace(rejectionReason))
        {
            throw new AppValidationException("rejection reason is required");
        }

        return ReviewAsync(verificationId, VerificationRequestStatus.Rejected, rejectionReason.Trim(), ct);
    }

    private async Task<VerificationRequestDto> ReviewAsync(long verificationId, int status, string? rejectionReason, CancellationToken ct)
    {
        var verification = db.Set<Entities.DealerVerifications>().FirstOrDefault(v => v.Id == verificationId);
        if (verification is null)
        {
            throw new NotFoundException("verification request not found");
        }

        if (verification.Status != VerificationRequestStatus.Pending)
        {
            throw new ConflictException("verification request is already reviewed");
        }

        verification.Status = status;
        verification.RejectionReason = rejectionReason;
        verification.ReviewedByUserId = currentUser.UserId;
        verification.ReviewedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);

        var tenantStatus = status == VerificationRequestStatus.Approved
            ? VerificationRequestStatus.Approved
            : VerificationRequestStatus.Rejected;
        _ = await showrooms.SetVerificationStatusAsync(verification.TenantId, tenantStatus, ct);

        var docs = db.Set<Entities.VerificationDocuments>()
            .Where(d => d.VerificationId == verification.Id)
            .ToList();
        return Map(verification, docs);
    }

    private static VerificationRequestDto Map(Entities.DealerVerifications verification, List<Entities.VerificationDocuments> docs) => new(
        verification.Id,
        verification.TenantId,
        verification.Status,
        verification.Notes,
        verification.RejectionReason,
        verification.SubmittedAt,
        verification.ReviewedAt,
        docs.Select(d => new VerificationDocumentDto(d.Id, d.DocumentType, d.FileUrl)).ToList());
}
