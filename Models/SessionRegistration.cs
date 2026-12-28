namespace StudioManagement.Models;

// Üyenin belirli bir oturuma katılım kaydıdır; Id kayıt sırasını, Attended yoklamayı verir.
public record SessionRegistration(
    int Id,
    int SessionId,
    int MemberId,
    bool? Attended = null);
