using System.ComponentModel.DataAnnotations;

namespace StudioManagement.DTOs;

// Üye, ders kaydı ve aidat işlemlerinde kullanılan JSON alanlarını tanımlar.
public record MemberDto(int Id, string Name, decimal MonthlyFee, string? Phone, DateOnly? JoinedOn);

public record MemberLessonsDto(
    int MemberId,
    IReadOnlyList<LookupDto> Lessons);

public record MonthlyFeeDto(
    int MemberId,
    decimal MonthlyFee,
    string Currency);

public record MembershipDueDto(
    int MemberId,
    string Period,
    decimal Amount,
    bool IsPaid,
    bool IsRecorded,
    string Currency,
    DateOnly? PaidOn);

// Üye adıyla birlikte gösterilen aidat listesi ve rapor satırı.
public record DueListItemDto(
    int MemberId,
    string MemberName,
    string Period,
    decimal Amount,
    bool IsPaid,
    DateOnly? PaidOn);

// Üye sayfasında tek istekle gelen özet: dersler, gelecek oturumlar ve aidat toplamları.
public record MemberSummaryDto(
    int Id,
    string Name,
    string? Phone,
    DateOnly? JoinedOn,
    decimal MonthlyFee,
    IReadOnlyList<LookupDto> Lessons,
    IReadOnlyList<MemberSessionDto> UpcomingSessions,
    int AttendedCount,
    int AttendanceTotal,
    decimal PaidTotal,
    decimal PendingTotal,
    int PendingCount,
    IReadOnlyList<DueListItemDto> Dues,
    string Currency);

public record MemberSessionDto(
    int SessionId,
    DateOnly Date,
    string Time,
    string Lesson,
    string Room,
    string Trainer,
    bool IsWaiting);

// Toplu aidat sonucu. WithoutFee: aylık aidatı 0 olduğu için kayıt açılamayan üye sayısı.
public record PeriodDuesDto(string Period, int Created, decimal CreatedTotal, int AlreadyRecorded, int WithoutFee, string Currency);

public class PeriodDuesRequest
{
    [Required(ErrorMessage = "Dönem zorunludur (yyyy-MM).")]
    public string Period { get; set; } = "";
}

public class MemberRequest
{
    [Required(ErrorMessage = "Üye adı zorunludur.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Üye adı 2-100 karakter olmalıdır.")]
    public string Name { get; set; } = "";
    // İkisi de isteğe bağlıdır. Yeni üyede tarih gönderilmezse bugün yazılır.
    public string? Phone { get; set; }
    public DateOnly? JoinedOn { get; set; }
    // Gönderilmezse yeni üyede 0 yazılır, güncellemede kayıtlı tutar korunur.
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Aidat 0 ile 1000000 arasında olmalıdır.")]
    public decimal? MonthlyFee { get; set; }
}

// Boş dizi tüm ders seçimlerini kaldırır; alanı hiç göndermemek geçersizdir.
public class MemberLessonsRequest
{
    [Required(ErrorMessage = "Ders kimlikleri zorunludur; kaydı kaldırmak için boş dizi gönderin.")]
    public int[]? LessonTypeIds { get; set; }
}

public class MonthlyFeeRequest
{
    [Required(ErrorMessage = "Aylık aidat zorunludur.")]
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Aidat 0 ile 1000000 arasında olmalıdır.")]
    public decimal? MonthlyFee { get; set; }
}

public class MembershipDueRequest
{
    [Required(ErrorMessage = "Dönem tutarı zorunludur.")]
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Tutar 0 ile 1000000 arasında olmalıdır.")]
    public decimal? Amount { get; set; }
    [Required(ErrorMessage = "Ödeme durumu (isPaid) zorunludur.")]
    public bool? IsPaid { get; set; }
}

// Tutar gönderilmezse üyenin tanımlı aylık aidatı kullanılır.
public class CreateMemberDueRequest
{
    [Required(ErrorMessage = "Dönem zorunludur (yyyy-MM).")]
    public string Period { get; set; } = "";
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Tutar 0 ile 1000000 arasında olmalıdır.")]
    public decimal? Amount { get; set; }
    [Required(ErrorMessage = "Ödeme durumu (isPaid) zorunludur.")]
    public bool? IsPaid { get; set; }
}
