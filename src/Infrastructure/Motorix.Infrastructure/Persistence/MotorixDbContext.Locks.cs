using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;

namespace Motorix.Infrastructure.Persistence;

/// <summary>
/// قفل الموارد ضد التزامن (قرار 2 — ملحق 9): تسلسل داخل العملية عبر Semaphore
/// + قفل تطبيقي على SQL Server (`sp_getapplock`) داخل المعاملة الجارية للأمان عبر المثيلات.
/// يُستدعى داخل `ExecuteInTransactionAsync` قبل التحقق الحاسم من الأرصدة.
/// </summary>
public partial class MotorixDbContext
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> ProcessLocks = new();

    public async Task<IAsyncDisposable> AcquireLockAsync(string resource, CancellationToken cancellationToken = default)
    {
        var semaphore = ProcessLocks.GetOrAdd(resource, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken);

        try
        {
            if (Database.IsRelational())
            {
                // قفل تطبيقي بمالك المعاملة — يُحرَّر عند الإغلاق/اللفّ
                await Database.ExecuteSqlRawAsync(
                    "EXEC sp_getapplock @Resource = {0}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;",
                    new object[] { resource },
                    cancellationToken);
            }
        }
        catch
        {
            semaphore.Release();
            throw;
        }

        return new ResourceLock(semaphore);
    }

    private sealed class ResourceLock : IAsyncDisposable
    {
        private readonly SemaphoreSlim _semaphore;
        private int _released;

        public ResourceLock(SemaphoreSlim semaphore)
        {
            _semaphore = semaphore;
        }

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                _semaphore.Release();
            }

            return ValueTask.CompletedTask;
        }
    }
}
