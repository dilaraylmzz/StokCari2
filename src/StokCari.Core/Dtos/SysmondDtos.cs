namespace StokCari.Core.Dtos;

/// <summary>SysmondAX'te entegrasyon kimlik bilgileriyle erişilebilen şirket.</summary>
public sealed record SysmondCompanyDto(Guid Id, string? Name, string? VknTckn);

/// <summary>SysmondAX şirket dönemi (mali yıl). Belge aktarımında companyPeriodId olarak kullanılır.</summary>
public sealed record SysmondPeriodDto(Guid Id, string? Name, Guid CompanyId, bool IsActive);

/// <summary>Salt okunur bağlantı testinin sonucu: token alındı, şirketler/dönemler listelendi ve ping yanıt verdi.</summary>
public sealed record SysmondConnectionTestDto(
    string ApiOrigin,
    DateTime ServerTimeUtc,
    IReadOnlyList<SysmondCompanyDto> Companies,
    IReadOnlyList<SysmondPeriodDto> ActivePeriods);
