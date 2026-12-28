using System.ComponentModel.DataAnnotations;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Varsayılan aylık aidatı ve her aya ait gerçek ödeme kaydını ayrı yönetir.
public class MembershipFeeService(IStudioRepository repository, MemberService members, StudioClock clock)
{
    public MonthlyFeeDto GetMonthlyFee(int id) => new(id, members.GetRequiredMember(id).MonthlyFee, "TRY");

    // Aylık aidat tutarını değiştirir; örneğin Aralık ayına ait bir ödeme kaydı oluşturmaz.
    public MonthlyFeeDto UpdateMonthlyFee(int id, MonthlyFeeRequest request)
    {
        members.GetRequiredMember(id);
        repository.UpdateMonthlyFee(id, InputRules.Money(request.MonthlyFee, "Aylık aidat"));
        return GetMonthlyFee(id);
    }

    public IReadOnlyList<DueListItemDto> GetDues(string? period, bool? isPaid)
    {
        if (period is not null) InputRules.Period(period);
        return repository.GetDues(period, isPaid)
            .OrderByDescending(x => x.Period, StringComparer.Ordinal)
            .ThenBy(x => x.MemberName, TurkishText.NameOrder)
            .ThenBy(x => x.MemberId)
            .Select(ToListItem)
            .ToArray();
    }

    public MembershipDueDto GetDue(int id, string period)
    {
        var member = members.GetRequiredMember(id);
        InputRules.Period(period);
        var due = repository.GetDue(id, period);
        // Kayıt yoksa sadece önerilen tutar gösterilir; ödeme yapılmış sayılmaz.
        return new MembershipDueDto(id, period, due?.Amount ?? member.MonthlyFee,
            due?.IsPaid ?? false, due is not null, "TRY", due?.PaidOn);
    }

    public MembershipDueDto CreateDue(int id, CreateMemberDueRequest request)
    {
        var member = members.GetRequiredMember(id);
        InputRules.Period(request.Period);
        if (request.IsPaid is null) throw new ValidationException("isPaid alanı zorunludur.");
        if (request.Amount is null && member.MonthlyFee == 0)
            throw new ValidationException("Üyenin aylık aidatı tanımlı değil; tutarı girin.");
        var amount = InputRules.Money(request.Amount ?? member.MonthlyFee, "Dönem tutarı");
        if (repository.GetDue(id, request.Period) is not null)
            throw new ConflictException($"Bu üyenin {request.Period} dönemi için aidat kaydı zaten var.");
        repository.AddDue(new MembershipDue(id, request.Period, amount, request.IsPaid.Value,
            FindPaidOn(null, request.IsPaid.Value)));
        return GetDue(id, request.Period);
    }

    // Ay başında tek işlemle aidat açar. İkinci kez çağrılırsa kayıtlı üyeler atlanır, tutarlar değişmez.
    public PeriodDuesDto CreatePeriodDues(PeriodDuesRequest request)
    {
        InputRules.Period(request.Period);
        var added = repository.AddMissingDues(request.Period);
        var recorded = repository.GetDues(request.Period).Select(x => x.MemberId).ToHashSet();
        var withoutFee = repository.GetMembers().Count(x => x.MonthlyFee == 0 && !recorded.Contains(x.Id));
        return new PeriodDuesDto(request.Period, added.Count, added.Sum(), Math.Max(0, recorded.Count - added.Count), withoutFee, "TRY");
    }

    public MembershipDueDto UpdateDue(int id, string period, MembershipDueRequest request)
    {
        members.GetRequiredMember(id);
        InputRules.Period(period);
        var amount = InputRules.Money(request.Amount, "Dönem tutarı");
        if (request.IsPaid is null) throw new ValidationException("isPaid alanı zorunludur.");
        var paidOn = FindPaidOn(repository.GetDue(id, period), request.IsPaid.Value);
        repository.SaveDue(new MembershipDue(id, period, amount, request.IsPaid.Value, paidOn));
        return GetDue(id, period);
    }

    public void DeleteDue(int id, string period)
    {
        members.GetRequiredMember(id);
        InputRules.Period(period);
        if (repository.GetDue(id, period) is null) throw new KeyNotFoundException("Aidat kaydı bulunamadı.");
        repository.DeleteDue(id, period);
    }

    // Ödenmemiş kaydın ödeme günü yoktur. Zaten ödenmiş kayıtta ilk ödeme günü korunur;
    // böylece tutar düzeltmesi eski bir tahsilatı bugüne taşımaz.
    private DateOnly? FindPaidOn(MembershipDue? current, bool isPaid)
    {
        if (!isPaid) return null;
        return current?.PaidOn ?? clock.Today;
    }

    internal static DueListItemDto ToListItem(DueWithMember due) =>
        new(due.MemberId, due.MemberName, due.Period, due.Amount, due.IsPaid, due.PaidOn);
}
