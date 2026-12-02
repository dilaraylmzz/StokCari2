using StokCari.Core.Enums;

namespace StokCari.Core.Dtos;

/// <summary>Bir StokCari kaydının SysmondAX'e gönderim sonucu: eşleştiği SysmondAX ID'si ve ne yapıldığı.</summary>
public sealed record SysmondSendResultDto(SysmondEntityType EntityType, Guid LocalId, Guid SysmondId, SysmondSendOutcome Outcome);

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
