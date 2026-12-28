using System.ComponentModel.DataAnnotations;

namespace StudioManagement.DTOs;

// Oturum ekleme veya güncelleme isteğini ve programa gönderilen yanıtları tanımlar.
public record TodaySessionDto(
    int Id,
    string Time,
    string Lesson,
    string Room,
    string Trainer);

public record SessionDto(
    int Id,
    DateOnly Date,
    string Time,
    int LessonTypeId,
    string Lesson,
    int RoomId,
    string Room,
    int TrainerId,
    string Trainer,
    int Capacity,
    int MemberCount,
    int DurationMinutes);

// IsWaiting true ise üye kapasite dolduğu için bekleme listesindedir.
// Attended: true geldi, false gelmedi, null yoklama alınmadı.
public record SessionMemberDto(int MemberId, string Name, bool IsWaiting, bool? Attended);

public record SessionMembersDto(
    int SessionId,
    int Capacity,
    IReadOnlyList<SessionMemberDto> Members);

// Kopyalanan haftanın özeti; Skipped, hedefte salonu veya eğitmeni dolu olduğu için atlananlardır.
public record CopyWeekDto(DateOnly SourceStart, DateOnly TargetStart, int Copied, int Skipped);

// Haftanın herhangi bir günü gönderilebilir; servis pazartesiyi kendisi bulur.
public class CopyWeekRequest
{
    [Required(ErrorMessage = "Kaynak hafta zorunludur (yyyy-MM-dd).")]
    public DateOnly? SourceDate { get; set; }
    [Required(ErrorMessage = "Hedef hafta zorunludur (yyyy-MM-dd).")]
    public DateOnly? TargetDate { get; set; }
}

public class SessionRequest
{
    [Required(ErrorMessage = "Tarih zorunludur (yyyy-MM-dd).")]
    public DateOnly? Date { get; set; }

    [Required(ErrorMessage = "Saat zorunludur (HH.mm).")]
    [RegularExpression(@"^([01]\d|2[0-3])\.[0-5]\d$", ErrorMessage = "Saat HH.mm biçiminde olmalıdır; örnek: 17.00.")]
    public string Time { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir ders türü kimliği girin.")]
    public int LessonTypeId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir salon kimliği girin.")]
    public int RoomId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir eğitmen kimliği girin.")]
    public int TrainerId { get; set; }
    // Gönderilmezse ders bir saat sayılır.
    [Range(15, 240, ErrorMessage = "Ders süresi 15 ile 240 dakika arasında olmalıdır.")]
    public int DurationMinutes { get; set; } = 60;
}

public class SessionMemberRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir üye kimliği girin.")]
    public int MemberId { get; set; }
}

// null göndermek işareti kaldırır.
public class AttendanceRequest
{
    public bool? Attended { get; set; }
}
