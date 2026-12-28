using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Programı filtreler, yeni oturumun tarihini ve ilişkili kayıtlarını doğrular.
public class SessionService(IStudioRepository repository, StudioClock clock)
{
    public IReadOnlyList<TodaySessionDto> GetToday()
    {
        return ToDtos(repository.GetSessions(clock.Today))
            .Select(x => new TodaySessionDto(x.Id, x.Time, x.Lesson, x.Room, x.Trainer))
            .ToArray();
    }

    public IReadOnlyList<SessionDto> GetSessions(DateOnly? date, int? roomId, DateOnly? endDate)
    {
        if (endDate.HasValue)
        {
            if (date is null) throw new ValidationException("Bitiş tarihi için başlangıç tarihi (date) de gereklidir.");
            if (endDate < date) throw new ValidationException("Bitiş tarihi başlangıçtan önce olamaz.");
            // İlk ve son gün dahildir; sınır, tek istekte çok fazla kayıt okunmasını önler.
            if (endDate.Value.DayNumber - date.Value.DayNumber + 1 > 62)
                throw new ValidationException("Tarih aralığı en fazla 62 gün olabilir.");
        }
        if (roomId.HasValue && roomId <= 0)
            throw new ValidationException("Salon kimliği pozitif olmalıdır.");
        if (roomId.HasValue && !repository.GetRooms().Any(x => x.Id == roomId))
            throw new KeyNotFoundException("Salon bulunamadı.");
        return ToDtos(repository.GetSessions(date, roomId, endDate));
    }

    public SessionDto GetById(int id) => ToDto(repository.GetSession(id)
        ?? throw new KeyNotFoundException("Oturum bulunamadı."));

    public SessionDto Create(SessionRequest request)
    {
        var session = ValidateAndMap(0, request);
        return ToDto(repository.AddSession(session));
    }

    public SessionDto Update(int id, SessionRequest request)
    {
        if (repository.GetSession(id) is null) throw new KeyNotFoundException("Oturum bulunamadı.");
        var session = ValidateAndMap(id, request);
        repository.UpdateSession(session);
        // İleri tarihe alınan ders henüz yapılmamıştır; eski yoklaması geçersizdir.
        if (session.Date > clock.Today) repository.ClearAttendance(id);
        return ToDto(session);
    }

    // Oturumla birlikte yalnızca katılım kayıtları silinir; üyeler kalır.
    public void Delete(int id)
    {
        if (repository.GetSession(id) is null) throw new KeyNotFoundException("Oturum bulunamadı.");
        repository.DeleteSession(id);
    }

    // Kaynak haftanın oturumlarını hedef haftanın aynı günlerine kopyalar. Üye kayıtları kopyalanmaz.
    public CopyWeekDto CopyWeek(CopyWeekRequest request)
    {
        var source = InputRules.WeekStart(request.SourceDate ?? throw new ValidationException("Kaynak hafta zorunludur (yyyy-MM-dd)."));
        var target = InputRules.WeekStart(request.TargetDate ?? throw new ValidationException("Hedef hafta zorunludur (yyyy-MM-dd)."));
        if (source == target) throw new ValidationException("Kaynak ve hedef hafta farklı olmalıdır.");
        var found = repository.GetSessions(source, endDate: source.AddDays(6)).Count;
        if (found == 0) throw new ValidationException("Kaynak haftada kopyalanacak oturum yok.");
        var copied = repository.CopySessions(source, source.AddDays(6), target.DayNumber - source.DayNumber);
        return new CopyWeekDto(source, target, copied, Math.Max(0, found - copied));
    }

    private Session ValidateAndMap(int id, SessionRequest request)
    {
        if (request.Date is null || request.Date == DateOnly.MinValue || request.Date == DateOnly.MaxValue)
            throw new ValidationException("Geçerli bir tarih girin (yyyy-MM-dd).");
        if (!TimeOnly.TryParseExact(request.Time, "HH.mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            throw new ValidationException("Saat HH.mm biçiminde olmalıdır; örnek: 17.00.");
        if (!repository.GetLessonTypes().Any(x => x.Id == request.LessonTypeId))
            throw new ValidationException("Seçilen ders türü mevcut değil.");
        if (!repository.GetRooms().Any(x => x.Id == request.RoomId))
            throw new ValidationException("Seçilen salon mevcut değil.");
        if (repository.GetTrainer(request.TrainerId) is null)
            throw new ValidationException("Seçilen eğitmen mevcut değil.");
        // Yalnızca aynı başlangıç saati çakışma sayılır; ders süresi kazanç hesabı içindir, burada kullanılmaz.
        // Güncellenen oturum kendisiyle çakışmasın diye kendi kimliği hariç tutulur.
        var sameTime = repository.GetSessions(request.Date).Where(x => x.Id != id && x.Time == time).ToArray();
        if (sameTime.Any(x => x.RoomId == request.RoomId))
            throw new ConflictException("Bu salonda aynı tarih ve saatte başka bir oturum var. Saati veya salonu değiştirin.");
        if (sameTime.Any(x => x.TrainerId == request.TrainerId))
            throw new ConflictException("Bu eğitmenin aynı tarih ve saatte başka bir oturumu var. Saati veya eğitmeni değiştirin.");
        return new Session(id, request.Date.Value, time, request.LessonTypeId, request.RoomId, request.TrainerId,
            request.DurationMinutes);
    }

    private SessionDto ToDto(Session session) => ToDtos([session]).Single();

    internal IReadOnlyList<SessionDto> ToDtos(IReadOnlyList<Session> sessions)
    {
        // Oturum kimliklerle saklanır; ekranda adlar da gerekir. Her oturum için ayrı sorgu
        // atmamak için bağlı kayıtlar liste başına bir kez okunur.
        var lessons = repository.GetLessonTypes().ToDictionary(x => x.Id);
        var rooms = repository.GetRooms().ToDictionary(x => x.Id);
        var trainers = repository.GetTrainers().ToDictionary(x => x.Id);
        var memberCounts = repository.GetRegistrationCounts(sessions.Select(x => x.Id).ToArray());
        return sessions.Select(session =>
        {
            // Okumalar arasında başka biri bu kaydı silmiş olabilir.
            if (!lessons.TryGetValue(session.LessonTypeId, out var lesson)
                || !rooms.TryGetValue(session.RoomId, out var room)
                || !trainers.TryGetValue(session.TrainerId, out var trainer))
                throw new ConflictException("Program bu sırada değişti. Listeyi yenileyin.");
            return new SessionDto(session.Id, session.Date, session.Time.ToString("HH.mm", CultureInfo.InvariantCulture),
                lesson.Id, lesson.Name, room.Id, room.Name, trainer.Id, trainer.Name,
                room.Capacity, memberCounts.GetValueOrDefault(session.Id), session.DurationMinutes);
        }).ToArray();
    }
}
