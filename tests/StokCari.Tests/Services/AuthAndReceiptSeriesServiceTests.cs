using StokCari.Core.Dtos;
using StokCari.Core.Enums;
using StokCari.Core.Exceptions;
using StokCari.Tests.Infrastructure;

namespace StokCari.Tests.Services;

public class AuthAndReceiptSeriesServiceTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    // ---------------------------------------------------------------- Giriş

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsTokenAndCompany()
    {
        var tenant = await CreateTenantAsync();

        using var scope = Scope(TestCurrentUser.Anonymous());
        var response = await scope.Auth.LoginAsync(new LoginRequest { Username = tenant.Username, Password = "User12345!" }, Ct);

        Assert.False(string.IsNullOrEmpty(response.Token));
        Assert.Equal(tenant.UserId, response.UserId);
        Assert.Equal(tenant.CompanyId, response.CompanyId);
        Assert.Equal(UserRole.User, response.Role);
    }

    [Fact]
    public async Task Login_UsernameIsCaseInsensitive()
    {
        var tenant = await CreateTenantAsync();

        using var scope = Scope(TestCurrentUser.Anonymous());
        var response = await scope.Auth.LoginAsync(new LoginRequest { Username = tenant.Username.ToUpperInvariant(), Password = "User12345!" }, Ct);

        Assert.Equal(tenant.UserId, response.UserId);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ThrowsUnauthorized()
    {
        var tenant = await CreateTenantAsync();

        using var scope = Scope(TestCurrentUser.Anonymous());
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            scope.Auth.LoginAsync(new LoginRequest { Username = tenant.Username, Password = "yanlis-parola" }, Ct));
    }

    [Fact]
    public async Task Login_WithWildcardUsername_ThrowsUnauthorized()
    {
        await CreateTenantAsync();

        // ILIKE joker karakteri kullanıcı adı yerine geçmemeli.
        using var scope = Scope(TestCurrentUser.Anonymous());
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            scope.Auth.LoginAsync(new LoginRequest { Username = "%", Password = "User12345!" }, Ct));
    }

    [Fact]
    public async Task Login_UserOfInactiveCompany_ThrowsUnauthorized()
    {
        var tenant = await CreateTenantAsync();

        using (var scope = AdminScope())
        {
            var company = await scope.Companies.GetAsync(tenant.CompanyId, Ct);
            await scope.Companies.UpdateAsync(tenant.CompanyId, new CompanyRequest { Code = company.Code, Name = company.Name, IsActive = false }, Ct);
        }

        using (var scope = Scope(TestCurrentUser.Anonymous()))
        {
            await Assert.ThrowsAsync<UnauthorizedException>(() =>
                scope.Auth.LoginAsync(new LoginRequest { Username = tenant.Username, Password = "User12345!" }, Ct));
        }
    }

    [Fact]
    public async Task Login_InactiveUser_ThrowsUnauthorized()
    {
        var tenant = await CreateTenantAsync();

        using (var scope = AdminScope())
        {
            await scope.Users.UpdateAsync(tenant.UserId, new UpdateUserRequest
            {
                Email = "user@example.com", Role = UserRole.User, CompanyId = tenant.CompanyId, IsActive = false
            }, Ct);
        }

        using (var scope = Scope(TestCurrentUser.Anonymous()))
        {
            await Assert.ThrowsAsync<UnauthorizedException>(() =>
                scope.Auth.LoginAsync(new LoginRequest { Username = tenant.Username, Password = "User12345!" }, Ct));
        }
    }

    // ---------------------------------------------------------------- Fiş serileri

    [Fact]
    public async Task Series_Create_NormalizesToUpperCase()
    {
        var tenant = await CreateTenantAsync();

        using var scope = AdminScope(tenant.CompanyId);
        var series = await scope.ReceiptSeries.CreateAsync(new CreateReceiptSeriesRequest { Series = " iade ", Type = ReceiptType.Purchase }, Ct);

        Assert.Equal("IADE", series.Series);
        Assert.Equal(0, series.LastNumber);
    }

    [Fact]
    public async Task Series_CreateDuplicate_ThrowsConflict()
    {
        var tenant = await CreateTenantAsync();

        using var scope = AdminScope(tenant.CompanyId);
        await Assert.ThrowsAsync<ConflictException>(() =>
            scope.ReceiptSeries.CreateAsync(new CreateReceiptSeriesRequest { Series = "sat", Type = ReceiptType.Sale }, Ct));
    }

    [Fact]
    public async Task Series_List_FiltersByType_AndShowsLastNumber()
    {
        var tenant = await CreateTenantAsync();
        var stock = await CreateStockAsync(tenant);
        var account = await CreateAccountAsync(tenant);
        var purchase = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Purchase, 1, 10);
        await ApproveAsync(tenant, purchase.Id);
        var draft = await CreateReceiptAsync(tenant, account.Id, stock.Id, ReceiptType.Sale, 1, 10);
        await ApproveAsync(tenant, draft.Id);

        using var scope = Scope(tenant.User);
        var all = await scope.ReceiptSeries.ListAsync(null, Ct);
        var sales = await scope.ReceiptSeries.ListAsync(ReceiptType.Sale, Ct);

        Assert.Equal(2, all.Count);
        var sale = Assert.Single(sales);
        Assert.Equal(SaleSeries, sale.Series);
        Assert.Equal(1, sale.LastNumber);
    }

    [Fact]
    public async Task Series_ListAsAdminWithoutCompanyHeader_ThrowsBadRequest()
    {
        using var scope = AdminScope();

        await Assert.ThrowsAsync<BadRequestException>(() => scope.ReceiptSeries.ListAsync(null, Ct));
    }
}
