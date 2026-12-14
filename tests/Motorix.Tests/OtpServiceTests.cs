using Microsoft.EntityFrameworkCore;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Infrastructure.Time;
using Motorix.Modules.Identity.Auth;
using Motorix.Modules.Identity.Entities;

namespace Motorix.Tests;

/// <summary>OTP: 6 أرقام، 10 دقائق، استهلاك واحد، قفل بعد 5 محاولات (01 §4).</summary>
public class OtpServiceTests
{
    private const long CurrentUserId = 42;

    private static (OtpService Service, Motorix.Infrastructure.Persistence.MotorixDbContext Db, FakeMessageSender Sender) Create()
    {
        var db = TestDb.Create();
        var sender = new FakeMessageSender();
        var service = new OtpService(db, new SystemClock(), new FakeCurrentUser(CurrentUserId), sender);
        return (service, db, sender);
    }

    [Fact]
    public async Task Request_SendsSixDigitCode()
    {
        var (service, db, sender) = Create();
        await service.RequestAsync("user@example.com", 0);

        var record = await db.Set<VerificationCodes>().SingleAsync();
        Assert.Equal(6, record.Code.Length);
        Assert.True(record.Code.All(char.IsDigit));
        Assert.Equal(CurrentUserId, record.UserId);
        Assert.Equal(10, (int)(record.ExpiresAt - record.CreatedAt).TotalMinutes);
        Assert.Single(sender.Sent);
    }

    [Fact]
    public async Task Verify_ConsumesCodeOnce()
    {
        var (service, db, _) = Create();
        await service.RequestAsync("user@example.com", 0);
        var code = (await db.Set<VerificationCodes>().SingleAsync()).Code;

        Assert.True(await service.VerifyAsync("user@example.com", 0, code));
        await Assert.ThrowsAnyAsync<AppException>(() => service.VerifyAsync("user@example.com", 0, code));
    }

    [Fact]
    public async Task Verify_ExpiredCode_Rejected()
    {
        var (service, db, _) = Create();
        await service.RequestAsync("user@example.com", 0);
        var record = await db.Set<VerificationCodes>().SingleAsync();
        record.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();

        await Assert.ThrowsAnyAsync<AppException>(() => service.VerifyAsync("user@example.com", 0, record.Code));
    }

    [Fact]
    public async Task Verify_FiveFailures_LockCode()
    {
        var (service, db, _) = Create();
        await service.RequestAsync("user@example.com", 0);
        var code = (await db.Set<VerificationCodes>().SingleAsync()).Code;

        for (var i = 0; i < 5; i++)
        {
            await Assert.ThrowsAnyAsync<AppException>(() => service.VerifyAsync("user@example.com", 0, "000000"));
        }

        // القفل: حتى الرمز الصحيح يُرفض
        await Assert.ThrowsAnyAsync<AppException>(() => service.VerifyAsync("user@example.com", 0, code));
    }

    [Fact]
    public async Task Request_SecondActiveCode_Rejected()
    {
        var (service, _, _) = Create();
        await service.RequestAsync("user@example.com", 0);
        await Assert.ThrowsAnyAsync<AppException>(() => service.RequestAsync("user@example.com", 0));
    }
}
