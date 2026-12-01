using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using StokCari.Services.Mapping;

namespace StokCari.Tests.Mapping;

/// <summary>Veritabanı gerektirmez: eşleme kurallarını uygulama açılmadan doğrular.</summary>
public class MappingProfileTests
{
    /// <summary>
    /// Bir DTO'ya veya entity'ye alan eklenip eşlemesi unutulursa (ör. istekte olup entity'de karşılığı olmayan alan)
    /// bu test kırmızı olur ve eksik alanın adını gösterir.
    /// </summary>
    [Fact]
    public void Configuration_IsValid()
    {
        var configuration = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance);

        configuration.AssertConfigurationIsValid();
    }
}
