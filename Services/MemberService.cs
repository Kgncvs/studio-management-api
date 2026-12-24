using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Üye profillerini yönetir; adı doğrular, ödenmiş aidatı olan üyenin silinmesini engeller.
public class MemberService(IStudioRepository repository)
{
    // Repository'den gelen üye kayıtlarını, ekrana gereken alanları taşıyan DTO'lara çevirir.
    public IReadOnlyList<MemberDto> GetMembers() => repository.GetMembers().Select(ToDto).ToArray();
    public MemberDto GetById(int id) => ToDto(GetRequiredMember(id));
    public MemberDto Create(MemberRequest request) => ToDto(repository.AddMember(ValidateName(request.Name)));

    public MemberDto Update(int id, MemberRequest request)
    {
        GetRequiredMember(id);
        repository.UpdateMemberName(id, ValidateName(request.Name));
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
    private static MemberDto ToDto(Member member) => new(member.Id, member.Name, member.MonthlyFee);
    private static string ValidateName(string? name) => InputRules.Name(name, "Üye adı", 2);
}
