namespace StudioManagement.Models;

// Üyenin belirli bir oturuma katılım kaydıdır; Id kayıt sırasını verir.
public record SessionRegistration(
    int Id,
    int SessionId,
    int MemberId);
