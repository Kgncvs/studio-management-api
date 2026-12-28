using StudioManagement.Models;

namespace StudioManagement.Repositories;

// Veri okumak veya yazmak için hangi metotların kullanılacağını tanımlar.
// Servis aynı metotları çağırır; verinin bellekten mi veritabanından mı geldiğini bilmez.
public interface IStudioRepository
{
    // Salon
    IReadOnlyList<Room> GetRooms();
    Room? GetRoom(int id);
    Room AddRoom(Room room);
    void UpdateRoom(Room room);
    void DeleteRoom(int id);
    int CountSessionsByRoom(int roomId);

    // Eğitmen
    IReadOnlyList<Trainer> GetTrainers();
    Trainer? GetTrainer(int id);
    Trainer AddTrainer(string name, decimal hourlyFee);
    void UpdateTrainerName(int id, string name);
    void UpdateTrainerFee(int id, decimal amount);
    void DeleteTrainer(int id);
    int CountSessionsByTrainer(int trainerId);

    // Ders türü
    IReadOnlyList<LessonType> GetLessonTypes();
    LessonType? GetLessonType(int id);
    LessonType AddLessonType(string name);
    void UpdateLessonTypeName(int id, string name);
    void DeleteLessonType(int id);
    int CountSessionsByLessonType(int lessonTypeId);
    int CountEnrollmentsByLessonType(int lessonTypeId);

    // Ders programı. endDate verilirse date ile endDate arası (ikisi de dahil) gelir.
    IReadOnlyList<Session> GetSessions(DateOnly? date = null, int? roomId = null, DateOnly? endDate = null);
    Session? GetSession(int id);
    Session AddSession(Session session);
    void UpdateSession(Session session);
    void DeleteSession(int id);
    // Aralıktaki oturumları gün farkı kadar ileri veya geri kopyalar; dolu saatleri atlar, eklenen sayıyı döndürür.
    int CopySessions(DateOnly start, DateOnly end, int dayOffset);

    // Oturuma katılım kayıtları. Üyeler kayıt sırasıyla gelir.
    IReadOnlyList<SessionMember> GetSessionMembers(int sessionId);
    IReadOnlyList<MemberSession> GetMemberSessions(int memberId, DateOnly start);
    IReadOnlyDictionary<int, int> GetRegistrationCounts(IReadOnlyList<int> sessionIds);
    void AddRegistration(int sessionId, int memberId);
    void DeleteRegistration(int sessionId, int memberId);
    void UpdateAttendance(int sessionId, int memberId, bool? attended);
    void ClearAttendance(int sessionId);
    // lastDay sonrasındaki dersler sayılmaz.
    AttendanceCount GetAttendance(int memberId, DateOnly lastDay);

    // Üye ve aylık aidat tutarı
    IReadOnlyList<Member> GetMembers();
    Member? GetMember(int id);
    Member AddMember(Member member);
    // Ad, telefon ve üyelik başlangıcını yazar; aylık aidata dokunmaz.
    void UpdateMember(Member member);
    void UpdateMonthlyFee(int id, decimal amount);
    void DeleteMember(int id);

    // Üye ders kayıtları
    IReadOnlyList<Enrollment> GetEnrollments(int memberId);
    void ReplaceEnrollments(int memberId, IReadOnlyList<int> lessonTypeIds);

    // Aylık ödeme kayıtları
    IReadOnlyList<DueWithMember> GetDues(string? period = null, bool? isPaid = null);
    IReadOnlyList<DueWithMember> GetMemberDues(int memberId);
    MembershipDue? GetDue(int memberId, string period);
    int CountPaidDues(int memberId);
    void AddDue(MembershipDue due);
    // Aylık aidatı olan ve bu dönemde kaydı bulunmayan üyelere bekleyen kayıt açar; eklenen tutarları döndürür.
    IReadOnlyList<decimal> AddMissingDues(string period);
    void SaveDue(MembershipDue due);
    void DeleteDue(int memberId, string period);

    // Tahsilat raporu. Tarih aralıklarının ilk ve son günü dahildir.
    CollectionTotals GetCollectionTotals(DateOnly weekStart, DateOnly weekEnd, DateOnly monthStart, DateOnly monthEnd);
    IReadOnlyList<MonthlyTotal> GetMonthlyTotals(DateOnly start, DateOnly end);
    IReadOnlyList<DueWithMember> GetPayments(DateOnly start, DateOnly end);
}
