using AutoMapper;
using StokCari.Core.Dtos;
using StokCari.Core.Entities;
using StokCari.Core.Enums;

namespace StokCari.Services.Mapping;

/// <summary>
/// Entity -> DTO ve istek -> entity eşlemeleri. Aynı adlı alanlar otomatik eşlenir; yalnızca farklı olanlar burada tanımlanır.
/// İş kuralı gerektiren alanlar (şirket, bakiye, durum, numara, parola özeti, toplam tutar) eşlenmez; servisler atar.
/// </summary>
public class MappingProfile : Profile
{
    public MappingProfile()
    {
        // İstekten gelen tüm metinlerin baştaki/sondaki boşlukları tek noktada temizlenir (servislerdeki .Trim() tekrarının yerine).
        ValueTransformers.Add<string>(s => s == null ? null! : s.Trim());

        // ---------------------------------------------------------------- Entity -> DTO
        CreateMap<Company, CompanyDto>();
        CreateMap<User, UserDto>();
        CreateMap<Stock, StockDto>();
        CreateMap<Account, AccountDto>();
        CreateMap<ReceiptSeries, ReceiptSeriesDto>();

        // Stok ve cari adları entity'de yok; ReceiptService toplu sorguyla doldurur. DocNo fişte hazır saklanır.
        CreateMap<Receipt, ReceiptDto>()
            .ForMember(d => d.AccountName, o => o.Ignore())
            .ForMember(d => d.StockName, o => o.Ignore());

        // ---------------------------------------------------------------- İstek -> entity
        // MemberList.Source: isteğin her alanı bir yere eşlenmeli; entity'nin istekte olmayan alanlarına (Id, CompanyId,
        // Balance, denetim alanları ...) dokunulmaz. Güncellemede mapper.Map(request, entity) mevcut kaydın üzerine yazar.
        CreateMap<CompanyRequest, Company>(MemberList.Source);
        CreateMap<StockRequest, Stock>(MemberList.Source);
        CreateMap<AccountRequest, Account>(MemberList.Source);

        // Parola düz metin olarak entity'ye gitmez; servis özetini (hash) PasswordHash'e yazar.
        // Admin bir şirkete bağlanamaz: rol Admin ise CompanyId boş bırakılır.
        CreateMap<CreateUserRequest, User>(MemberList.Source)
            .ForSourceMember(s => s.Password, o => o.DoNotValidate())
            .ForSourceMember(s => s.CompanyId, o => o.DoNotValidate()) // aşağıdaki MapFrom ile eşleniyor
            .ForMember(d => d.CompanyId, o => o.MapFrom(s => s.Role == UserRole.Admin ? null : s.CompanyId));
        CreateMap<UpdateUserRequest, User>(MemberList.Source)
            .ForSourceMember(s => s.NewPassword, o => o.DoNotValidate())
            .ForSourceMember(s => s.CompanyId, o => o.DoNotValidate()) // aşağıdaki MapFrom ile eşleniyor
            .ForMember(d => d.CompanyId, o => o.MapFrom(s => s.Role == UserRole.Admin ? null : s.CompanyId));

        // Seri, numara, belge no, durum ve toplam tutar ReceiptService'te iş kurallarıyla atanır.
        CreateMap<CreateReceiptRequest, Receipt>(MemberList.Source);
        CreateMap<UpdateReceiptRequest, Receipt>(MemberList.Source);

        // Seri adı büyük harfe çevrilir: "sat" ve "SAT" aynı seridir.
        CreateMap<CreateReceiptSeriesRequest, ReceiptSeries>(MemberList.Source)
            .ForSourceMember(s => s.Series, o => o.DoNotValidate()) // aşağıdaki MapFrom ile eşleniyor
            .ForMember(d => d.Series, o => o.MapFrom(s => s.Series.Trim().ToUpperInvariant()));
    }
}
