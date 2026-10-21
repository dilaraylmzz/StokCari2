using StokCari.Core.Dtos;
using StokCari.Core.Enums;
using StokCari.Core.Exceptions;
using StokCari.Tests.Infrastructure;

namespace StokCari.Tests.Services;

public class CompanyAndUserServiceTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    // ---------------------------------------------------------------- Şirket

    [Fact]
    public async Task Company_CreateWithDuplicateCode_ThrowsConflict()
    {
        var code = UniqueCode("C");
        using var scope = AdminScope();
        await scope.Companies.CreateAsync(new CompanyRequest { Code = code, Name = "A" }, Ct);

        await Assert.ThrowsAsync<ConflictException>(() => scope.Companies.CreateAsync(new CompanyRequest { Code = code, Name = "B" }, Ct));
    }

    [Fact]
    public async Task Company_CreateWithDuplicateCode_WhileAdminHasOtherCompanyHeader_ThrowsConflict()
    {
        var tenant = await CreateTenantAsync();
        var code = UniqueCode("C");
        using (var scope = AdminScope())
            await scope.Companies.CreateAsync(new CompanyRequest { Code = code, Name = "A" }, Ct);

        // Başlıktaki şirket filtresi diğer şirketleri gizler; benzersizlik kontrolü yine de çakışmayı yakalamalı.
        using (var scope = AdminScope(tenant.CompanyId))
        {
            var ex = await Assert.ThrowsAsync<ConflictException>(() =>
                scope.Companies.CreateAsync(new CompanyRequest { Code = code, Name = "B" }, Ct));
            Assert.Contains(code, ex.Message);
        }
    }

    [Fact]
    public async Task Company_UpdateToExistingCode_ThrowsConflict()
    {
        using var scope = AdminScope();
        var first = await scope.Companies.CreateAsync(new CompanyRequest { Code = UniqueCode("C"), Name = "A" }, Ct);
        var second = await scope.Companies.CreateAsync(new CompanyRequest { Code = UniqueCode("C"), Name = "B" }, Ct);

        await Assert.ThrowsAsync<ConflictException>(() =>
            scope.Companies.UpdateAsync(second.Id, new CompanyRequest { Code = first.Code, Name = "B" }, Ct));
    }

    [Fact]
    public async Task Company_UpdateKeepingOwnCode_Succeeds()
    {
        using var scope = AdminScope();
        var company = await scope.Companies.CreateAsync(new CompanyRequest { Code = UniqueCode("C"), Name = "A" }, Ct);

        var updated = await scope.Companies.UpdateAsync(company.Id, new CompanyRequest { Code = company.Code, Name = "Yeni", IsActive = false }, Ct);

        Assert.Equal("Yeni", updated.Name);
        Assert.False(updated.IsActive);
    }

    [Fact]
    public async Task Company_DeleteWithActiveUsers_ThrowsConflict()
    {
        var tenant = await CreateTenantAsync();

        using var scope = AdminScope();
        await Assert.ThrowsAsync<ConflictException>(() => scope.Companies.DeleteAsync(tenant.CompanyId, Ct));
    }

    [Fact]
    public async Task Company_DeleteWithoutUsersOrDrafts_SoftDeletes()
    {
        using var scope = AdminScope();
        var company = await scope.Companies.CreateAsync(new CompanyRequest { Code = UniqueCode("C"), Name = "A" }, Ct);

        await scope.Companies.DeleteAsync(company.Id, Ct);

        await Assert.ThrowsAsync<NotFoundException>(() => scope.Companies.GetAsync(company.Id, Ct));
    }

    // ---------------------------------------------------------------- Kullanıcı

    [Fact]
    public async Task User_CreateAdminWithCompany_ThrowsBadRequest()
    {
        var tenant = await CreateTenantAsync();

        using var scope = AdminScope();
        var request = NewUser(UserRole.Admin, tenant.CompanyId);

        await Assert.ThrowsAsync<BadRequestException>(() => scope.Users.CreateAsync(request, Ct));
    }

    [Fact]
    public async Task User_CreateUserWithoutCompany_ThrowsBadRequest()
    {
        using var scope = AdminScope();

        await Assert.ThrowsAsync<BadRequestException>(() => scope.Users.CreateAsync(NewUser(UserRole.User, null), Ct));
    }

    [Fact]
    public async Task User_CreateWithUnknownCompany_ThrowsBadRequest()
    {
        using var scope = AdminScope();

        await Assert.ThrowsAsync<BadRequestException>(() => scope.Users.CreateAsync(NewUser(UserRole.User, Guid.NewGuid()), Ct));
    }

    [Fact]
    public async Task User_CreateWithDuplicateUsername_IsCaseInsensitive()
    {
        var tenant = await CreateTenantAsync();

        using var scope = AdminScope();
        var request = NewUser(UserRole.User, tenant.CompanyId);
        request.Username = tenant.Username.ToUpperInvariant();

        await Assert.ThrowsAsync<ConflictException>(() => scope.Users.CreateAsync(request, Ct));
    }

    [Fact]
    public async Task User_CreateWithDuplicateUsername_WhileAdminHasOtherCompanyHeader_ThrowsConflict()
    {
        var tenant = await CreateTenantAsync();
        var other = await CreateTenantAsync();

        // Admin başka şirketin başlığıyla çalışırken bile kullanıcı adı çakışması servis tarafından yakalanmalı.
        using var scope = AdminScope(other.CompanyId);
        var request = NewUser(UserRole.User, other.CompanyId);
        request.Username = tenant.Username;

        var ex = await Assert.ThrowsAsync<ConflictException>(() => scope.Users.CreateAsync(request, Ct));
        Assert.Contains(tenant.Username, ex.Message);
    }

    [Fact]
    public async Task User_CreateAdmin_ClearsCompany()
    {
        using var scope = AdminScope();
        var admin = await scope.Users.CreateAsync(NewUser(UserRole.Admin, null), Ct);

        Assert.Null(admin.CompanyId);
        Assert.Equal(UserRole.Admin, admin.Role);
    }

    [Fact]
    public async Task User_Update_ChangesPasswordOnlyWhenProvided()
    {
        var tenant = await CreateTenantAsync();

        using (var scope = AdminScope())
        {
            await scope.Users.UpdateAsync(tenant.UserId, new UpdateUserRequest
            {
                Email = "yeni@example.com", Role = UserRole.User, CompanyId = tenant.CompanyId, IsActive = true
            }, Ct);
        }

        using (var scope = Scope(TestCurrentUser.Anonymous()))
            await scope.Auth.LoginAsync(new LoginRequest { Username = tenant.Username, Password = "User12345!" }, Ct);

        using (var scope = AdminScope())
        {
            await scope.Users.UpdateAsync(tenant.UserId, new UpdateUserRequest
            {
                Email = "yeni@example.com", Role = UserRole.User, CompanyId = tenant.CompanyId, IsActive = true,
                NewPassword = "Yeni12345!"
            }, Ct);
        }

        using (var scope = Scope(TestCurrentUser.Anonymous()))
        {
            await Assert.ThrowsAsync<UnauthorizedException>(() =>
                scope.Auth.LoginAsync(new LoginRequest { Username = tenant.Username, Password = "User12345!" }, Ct));
            await scope.Auth.LoginAsync(new LoginRequest { Username = tenant.Username, Password = "Yeni12345!" }, Ct);
        }
    }

    [Fact]
    public async Task User_DeleteSelf_ThrowsConflict()
    {
        using var scope = AdminScope();

        await Assert.ThrowsAsync<ConflictException>(() => scope.Users.DeleteAsync(Fixture.Admin.UserId!.Value, Ct));
    }

    [Fact]
    public async Task User_Delete_PreventsLogin()
    {
        var tenant = await CreateTenantAsync();

        using (var scope = AdminScope())
            await scope.Users.DeleteAsync(tenant.UserId, Ct);

        using (var scope = Scope(TestCurrentUser.Anonymous()))
        {
            await Assert.ThrowsAsync<UnauthorizedException>(() =>
                scope.Auth.LoginAsync(new LoginRequest { Username = tenant.Username, Password = "User12345!" }, Ct));
        }
    }

    private static CreateUserRequest NewUser(UserRole role, Guid? companyId) => new()
    {
        Username = UniqueCode("u").ToLowerInvariant(),
        Email = "kullanici@example.com",
        Password = "Parola123!",
        Role = role,
        CompanyId = companyId
    };
}
