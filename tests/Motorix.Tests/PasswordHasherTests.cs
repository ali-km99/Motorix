using Motorix.Modules.Identity.Auth;

namespace Motorix.Tests;

/// <summary>تشفير BCrypt (01 §4).</summary>
public class PasswordHasherTests
{
    private readonly BCryptPasswordHasher _hasher = new();

    [Fact]
    public void Hash_ThenVerify_RoundTrips()
    {
        var hash = _hasher.Hash("Str0ngPass!");
        Assert.True(_hasher.Verify("Str0ngPass!", hash));
    }

    [Fact]
    public void Verify_WrongPassword_Fails()
    {
        var hash = _hasher.Hash("Str0ngPass!");
        Assert.False(_hasher.Verify("wrong-pass", hash));
    }

    [Fact]
    public void Hash_SaltsDiffer_ForSamePassword()
    {
        var a = _hasher.Hash("Str0ngPass!");
        var b = _hasher.Hash("Str0ngPass!");
        Assert.NotEqual(a, b); // BCrypt salt فريد لكل تشفير
    }
}
