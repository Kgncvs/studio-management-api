using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Üye sayfasının özetini kurar; var olan servislerin kurallarını tekrar yazmadan bir araya getirir.
public class MemberSummaryService(IStudioRepository repository, MemberService members, MemberLessonService lessons,
    SessionService sessions, StudioClock clock)
{
    public MemberSummaryDto GetSummary(int id)
    {
        var member = members.GetRequiredMember(id);
        var registrations = repository.GetMemberSessions(id, clock.Today);
        var positions = registrations.ToDictionary(x => x.Session.Id, x => x.Position);
        // Bekleme kuralı oturum ekranıyla aynıdır: kayıt sırası kapasiteyi aşan üye bekler.
        var upcoming = sessions.ToDtos(registrations.Select(x => x.Session).ToArray())
            .Select(x => new MemberSessionDto(x.Id, x.Date, x.Time, x.Lesson, x.Room, x.Trainer, positions[x.Id] > x.Capacity))
            .ToArray();
        var dues = repository.GetMemberDues(id).OrderByDescending(x => x.Period, StringComparer.Ordinal).ToArray();
        var pending = dues.Where(x => !x.IsPaid).ToArray();
        var attendance = repository.GetAttendance(id, clock.Today);
        return new MemberSummaryDto(member.Id, member.Name, member.Phone, member.JoinedOn, member.MonthlyFee, lessons.GetLessons(id).Lessons, upcoming,
            attendance.Attended, attendance.Total,
            dues.Where(x => x.IsPaid).Sum(x => x.Amount), pending.Sum(x => x.Amount), pending.Length,
            dues.Select(MembershipFeeService.ToListItem).ToArray(), "TRY");
    }
}
