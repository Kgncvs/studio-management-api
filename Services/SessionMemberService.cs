using System.ComponentModel.DataAnnotations;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Üyeleri belirli bir oturuma kaydeder, kaydı siler ve bekleme listesini hesaplar.
public class SessionMemberService(IStudioRepository repository)
{
    public SessionMembersDto GetMembers(int sessionId)
    {
        var session = GetRequiredSession(sessionId);
        var capacity = repository.GetRoom(session.RoomId)?.Capacity ?? throw new KeyNotFoundException("Salon bulunamadı.");
        // Üyeler kayıt sırasıyla gelir: ilk "kapasite" kadarı derste, sonrakiler beklemededir.
        // Bekleme durumu saklanmaz; biri çıkınca sıradaki üye kendiliğinden öne geçer.
        var members = repository.GetSessionMembers(sessionId)
            .Select((member, index) => new SessionMemberDto(member.Id, member.Name, index >= capacity))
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

    private Session GetRequiredSession(int id) => repository.GetSession(id) ?? throw new KeyNotFoundException("Oturum bulunamadı.");
    private bool IsRegistered(int sessionId, int memberId) => repository.GetSessionMembers(sessionId).Any(x => x.Id == memberId);
}
