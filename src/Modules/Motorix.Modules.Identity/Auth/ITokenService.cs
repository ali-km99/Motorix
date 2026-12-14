using Motorix.Modules.Identity.Entities;

namespace Motorix.Modules.Identity.Auth;

public interface ITokenService
{
    TokenIssueResult CreateTokens(Users user, IReadOnlyList<string> permissions, long? tenantId);

    string HashRefreshToken(string refreshToken);
}
