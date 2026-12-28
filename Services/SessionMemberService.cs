using System.ComponentModel.DataAnnotations;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Üyeleri belirli bir oturuma kaydeder, kaydı siler, yoklama alır ve bekleme listesini hesaplar.
public class SessionMemberService(IStudioRepository repository, StudioClock clock)
{
    public SessionMembersDto GetMembers(int sessionId)
    {
        var session = GetRequiredSession(sessionId);
        var capacity = repository.GetRoom(session.RoomId)?.Capacity ?? throw new KeyNotFoundException("Salon bulunamadı.");
        // Üyeler kayıt sırasıyla gelir: ilk "kapasite" kadarı derste, sonrakiler beklemededir.
        // Bekleme durumu saklanmaz; biri çıkınca sıradaki üye kendiliğinden öne geçer.
        var members = repository.GetSessionMembers(sessionId)
            .Select((row, index) => new SessionMemberDto(row.Member.Id, row.Member.Name, index >= capacity, row.Attended))
            .ToArray();
        return new SessionMembersDto(sessionId, capacity, members);
    }

    public SessionMembersDto AddMember(int sessionId, SessionMemberRequest request)
    {
        GetRequiredSession(sessionId);
        if (repository.GetMember(request.MemberId) is null)
            throw new ValidationException("Seçilen üye mevcut değil.");
        if (IsRegistered(sessionId, request.MemberId))
            throw new ConflictException("Bu üye bu oturuma zaten kayıtlı.");
        repository.AddRegistration(sessionId, request.MemberId);
        return GetMembers(sessionId);
    }

    public void RemoveMember(int sessionId, int memberId)
    {
        GetRequiredSession(sessionId);
        if (!IsRegistered(sessionId, memberId))
            throw new KeyNotFoundException("Bu üyenin bu oturumda kaydı yok.");
        repository.DeleteRegistration(sessionId, memberId);
    }

    // Yoklama: üyenin derse gelip gelmediğini yazar.
    public SessionMembersDto UpdateAttendance(int sessionId, int memberId, AttendanceRequest request)
    {
        var session = GetRequiredSession(sessionId);
        var member = GetMembers(sessionId).Members.FirstOrDefault(x => x.MemberId == memberId)
            ?? throw new KeyNotFoundException("Bu üyenin bu oturumda kaydı yok.");
        if (session.Date > clock.Today)
            throw new ValidationException("Yoklama, ders günü gelmeden alınamaz.");
        if (member.IsWaiting && request.Attended is not null)
            throw new ConflictException("Bekleme listesindeki üyenin yoklaması alınamaz; önce derste yer açılmalıdır.");
        repository.UpdateAttendance(sessionId, memberId, request.Attended);
        return GetMembers(sessionId);
    }

    private Session GetRequiredSession(int id) => repository.GetSession(id) ?? throw new KeyNotFoundException("Oturum bulunamadı.");
    private bool IsRegistered(int sessionId, int memberId) => repository.GetSessionMembers(sessionId).Any(x => x.Member.Id == memberId);
}
