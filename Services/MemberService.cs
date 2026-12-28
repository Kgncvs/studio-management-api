using System.ComponentModel.DataAnnotations;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Üye profillerini yönetir; adı, telefonu, tarihi ve aylık aidatı doğrular, ödenmiş aidatı olan üyenin silinmesini engeller.
public class MemberService(IStudioRepository repository, StudioClock clock)
{
    // Repository'den gelen üye kayıtlarını, ekrana gereken alanları taşıyan DTO'lara çevirir.
    public IReadOnlyList<MemberDto> GetMembers() => repository.GetMembers().Select(ToDto).ToArray();
    public MemberDto GetById(int id) => ToDto(GetRequiredMember(id));
    public MemberDto Create(MemberRequest request) => ToDto(repository.AddMember(
        ValidateAndMap(0, request, 0) with { JoinedOn = request.JoinedOn ?? clock.Today }));

    public MemberDto Update(int id, MemberRequest request)
    {
        var current = GetRequiredMember(id);
        repository.UpdateMember(ValidateAndMap(id, request, current.MonthlyFee));
        return GetById(id);
    }

    // Aynı adlı üyeler karışmasın diye silme ada göre değil, yalnızca kimliğe göre yapılır.
    public void DeleteMember(int id)
    {
        GetRequiredMember(id);
        var paidCount = repository.CountPaidDues(id);
        if (paidCount > 0)
            throw new ConflictException($"Bu üyenin {paidCount} ödenmiş aidat kaydı var. Silinirse tahsilat raporu değişir; önce hatalı aidat kayıtlarını silin.");
        repository.DeleteMember(id);
    }

    internal Member GetRequiredMember(int id) => repository.GetMember(id) ?? throw new KeyNotFoundException("Üye bulunamadı.");
    private static MemberDto ToDto(Member member) => new(member.Id, member.Name, member.MonthlyFee, member.Phone, member.JoinedOn);
    // İstekte aylık aidat yoksa currentFee yazılır; böylece kayıtlı tutar yanlışlıkla sıfırlanmaz.
    private Member ValidateAndMap(int id, MemberRequest request, decimal currentFee)
    {
        if (request.JoinedOn > clock.Today) throw new ValidationException("Üyelik başlangıcı gelecekte olamaz.");
        if (request.JoinedOn?.Year < 1950) throw new ValidationException("Üyelik başlangıcı 1950 veya sonrası olmalıdır.");
        return new Member(id, InputRules.Name(request.Name, "Üye adı", 2),
            InputRules.Money(request.MonthlyFee ?? currentFee, "Aylık aidat"), InputRules.Phone(request.Phone), request.JoinedOn);
    }
}
