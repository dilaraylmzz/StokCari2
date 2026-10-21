using StokCari.Core.Constants;
using StokCari.Core.Exceptions;
using StokCari.Core.Interfaces;

namespace StokCari.Tests.Infrastructure;

/// <summary>HttpCurrentUser ile aynı kuralları uygulayan, HttpContext gerektirmeyen test kimliği.</summary>
public sealed class TestCurrentUser : ICurrentUser
{
    public Guid? UserId { get; init; }
    public string? Role { get; init; }
    public bool IsAdmin => Role == Roles.Admin;

    /// <summary>User: token'daki şirket. Admin: X-Company-Id başlığı (null = tüm şirketler).</summary>
    public Guid? CompanyId { get; init; }

    public static TestCurrentUser Admin(Guid userId, Guid? headerCompanyId = null) =>
        new() { UserId = userId, Role = Roles.Admin, CompanyId = headerCompanyId };

    public static TestCurrentUser User(Guid userId, Guid companyId) =>
        new() { UserId = userId, Role = Roles.User, CompanyId = companyId };

    /// <summary>Login gibi kimliksiz istekler.</summary>
    public static TestCurrentUser Anonymous() => new();

    public Guid RequireCompanyId()
    {
        if (CompanyId is null)
            throw new BadRequestException("Bu işlem için bir şirket seçilmelidir.");

        if (CompanyId == Guid.Empty)
            throw new ForbiddenException("Kullanıcı bir şirkete bağlı değil.");

        return CompanyId.Value;
    }

    public Guid RequireUserId() =>
        UserId ?? throw new UnauthorizedException("Kimlik doğrulama gerekli.");
}
