namespace Motorix.BuildingBlocks.Abstractions;

/// <summary>
/// واجهة الوصول للبيانات للوحدات (بلا اعتماد على EF) — تُحقن بـ MotorixDbContext.
/// فلاتر العزل (Global Query Filters) سارية تلقائياً على الاستعلامات.
/// </summary>
public interface IAppDbContext
{
    IQueryable<TEntity> Set<TEntity>()
        where TEntity : class;

    /// <summary>
    /// استعلام يتجاوز فلاتر العزل — للسوق العام فقط: يعرض Published + مستأجر نشط (docs/04 §3).
    /// </summary>
    IQueryable<TEntity> SetUnfiltered<TEntity>()
        where TEntity : class;

    void Add<TEntity>(TEntity entity)
        where TEntity : class;

    void Remove<TEntity>(TEntity entity)
        where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>ينفّذ العملية في معاملة DB ذرية واحدة (07 §6.1 — الترحيل أثر واحد).</summary>
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default);

    /// <summary>
    /// قفل تسلسلي على مورد (مثل خزينة) — آمن ضد التزامن عبر المثيلات (قرار 2 — ملحق 9).
    /// يُستدعى داخل المعاملة؛ الإفلات يحرّر القفل.
    /// </summary>
    Task<IAsyncDisposable> AcquireLockAsync(string resource, CancellationToken cancellationToken = default);
}
