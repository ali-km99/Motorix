using Microsoft.EntityFrameworkCore;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Infrastructure.Persistence;

/// <summary>
/// حماية على مستوى EF (07 §6.2 — BR-R1): السجلات المالية غير القابلة للتعديل (الحركات/القيود/اللوتات)
/// لا تُحدَّث ولا تُحذف أبداً؛ مستند مرحّل لا يُعدَّل إلا بأعمدة التصحيح (الحالة/العلاقة/السبب).
/// التصحيح = عكس/بديل فقط — والانعكاس يضيف سجلاً معكوساً دون حذف التاريخ.
/// </summary>
public partial class MotorixDbContext
{
    private static readonly string[] CorrectableDocumentColumns =
    {
        "Status", "ReversalOfId", "ReplacedById", "CorrectionReason", "UpdatedAt", "AccountingPeriodId", "PostedAt", "PostedByUserId",
    };

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        SaveChangesCoreAsync(cancellationToken);

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default) =>
        SaveChangesCoreAsync(cancellationToken, acceptAllChangesOnSuccess);

    private Task<int> SaveChangesCoreAsync(CancellationToken cancellationToken, bool acceptAllChangesOnSuccess = true)
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Deleted)
            {
                if (IsImmutable(entry.Entity))
                {
                    throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "immutable financial record cannot be deleted — correct by reversal (BR-R1)");
                }

                if (entry.Entity is FinancialDocuments deletedDoc && deletedDoc.Status == (int)DocumentStatus.Posted)
                {
                    throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "posted document cannot be deleted — correct by reversal (BR-R1)");
                }
            }

            if (entry.State == EntityState.Modified)
            {
                if (entry.Entity is CashboxEntries or JournalEntries or JournalLines or CurrencyLots)
                {
                    // الاستثناء الوحيد: إتمام اقتران الحركتين المترابطتين (CounterEntryId) في نفس المعاملة
                    var changed = entry.Properties.Where(p => p.IsModified).Select(p => p.Metadata.Name).ToList();
                    var onlyPairing = entry.Entity is CashboxEntries && changed.Count == 1 && changed[0] == "CounterEntryId";
                    if (!onlyPairing)
                    {
                        throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "immutable financial record cannot be modified — correct by reversal (BR-R1)");
                    }
                }

                if (entry.Entity is FinancialDocuments doc)
                {
                    var originalStatus = entry.Property(nameof(FinancialDocuments.Status)).OriginalValue;
                    if (originalStatus is int status && status == (int)DocumentStatus.Posted)
                    {
                        var changed = entry.Properties
                            .Where(p => p.IsModified)
                            .Select(p => p.Metadata.Name)
                            .Where(name => !CorrectableDocumentColumns.Contains(name))
                            .ToList();
                        if (changed.Count > 0)
                        {
                            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "posted document is immutable — correct by reversal/replacement (BR-R1)");
                        }
                    }
                }
            }
        }

        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private static bool IsImmutable(object entity) =>
        entity is CashboxEntries or JournalEntries or JournalLines or CurrencyLots;

    /// <summary>معاملة ذرية واحدة للترحيل (07 §6.1). على مزود InMemory تُنفَّذ العملية مباشرة.</summary>
    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default)
    {
        if (!Database.IsRelational())
        {
            await operation(cancellationToken);
            return;
        }

        var strategy = Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
            await operation(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }
}
