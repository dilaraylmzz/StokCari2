using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using StokCari.Core.Dtos;
using StokCari.Core.Enums;
using StokCari.Core.Interfaces;
using StokCari.Data;
using StokCari.Data.Interceptors;
using StokCari.Services.Mapping;

namespace StokCari.Tests.Infrastructure;

/// <summary>
/// Testler gerçek PostgreSQL üzerinde çalışır (ILIKE, xmin, filtreli unique indeksler InMemory sağlayıcıda yoktur).
/// Bağlantı dizesi STOKCARI_TEST_CONNECTION ortam değişkeninden, yoksa API'nin user-secrets'ındaki
/// ConnectionStrings:Default değerinden alınır ve veritabanı adı "stokcari_tests" yapılır.
/// Test veritabanı her çalıştırmada silinip migration'larla yeniden oluşturulur.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    private const string ApiUserSecretsId = "stokcari-api-dev-secrets";
    private const string TestDatabaseName = "stokcari_tests";

    public string ConnectionString { get; } = ResolveConnectionString();

    public IMapper Mapper { get; } = new MapperConfiguration(
        cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();

    /// <summary>Veritabanında gerçekten var olan Admin (approved_by / cancelled_by yabancı anahtarları için gerekli).</summary>
    public TestCurrentUser Admin { get; private set; } = default!;

    public async Task InitializeAsync()
    {
        await using (var db = CreateDbContext(TestCurrentUser.Anonymous()))
        {
            await db.Database.EnsureDeletedAsync();
            await db.Database.MigrateAsync();
        }

        var bootstrap = TestCurrentUser.Admin(Guid.NewGuid());
        using var scope = new TestScope(this, bootstrap);
        var admin = await scope.Users.CreateAsync(new CreateUserRequest
        {
            Username = "test-admin",
            Email = "test-admin@example.com",
            Password = "Admin12345!",
            Role = UserRole.Admin
        }, CancellationToken.None);

        Admin = TestCurrentUser.Admin(admin.Id);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public AppDbContext CreateDbContext(ICurrentUser user)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .AddInterceptors(new AuditSaveChangesInterceptor(user))
            .Options;

        return new AppDbContext(options, user);
    }

    private static string ResolveConnectionString()
    {
        var fromEnv = Environment.GetEnvironmentVariable("STOKCARI_TEST_CONNECTION");
        var raw = !string.IsNullOrWhiteSpace(fromEnv)
            ? fromEnv
            : new ConfigurationBuilder().AddUserSecrets(ApiUserSecretsId).Build().GetConnectionString("Default");

        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException(
                "Test veritabanı bağlantısı bulunamadı. STOKCARI_TEST_CONNECTION ortam değişkenini veya API user-secrets'ındaki ConnectionStrings:Default değerini tanımlayın.");
        }

        var builder = new NpgsqlConnectionStringBuilder(raw);
        if (string.IsNullOrWhiteSpace(fromEnv))
            builder.Database = TestDatabaseName;

        // Veritabanı her çalıştırmada silindiği için yanlışlıkla geliştirme veritabanına bağlanılmasın.
        if (builder.Database is null || !builder.Database.EndsWith("_tests", StringComparison.Ordinal))
            throw new InvalidOperationException($"Test veritabanı adı '_tests' ile bitmelidir (şu an: '{builder.Database}').");

        return builder.ConnectionString;
    }
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Database";
}
