namespace Motorix.Modules.Finance.Documents;

/// <summary>منع تكرار طلبات API (07 §6.2 — SC-22/37): نفس المفتاح + نفس الطلب = نفس النتيجة بلا أثر جديد.</summary>
public interface IIdempotencyService
{
    Task<T> ExecuteAsync<T>(
        string key,
        string endpoint,
        string requestHash,
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default);

    string HashRequest(object request);
}
