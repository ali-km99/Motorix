namespace Motorix.Modules.Identity.Auth;

/// <summary>تشفير كلمات المرور (01 §4: BCrypt).</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string passwordHash);
}
