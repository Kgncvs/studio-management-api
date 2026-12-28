using System.Globalization;
using StudioManagement.Models;
using StudioManagement.Services;

namespace StudioManagement.Repositories;

// Veritabanı olmadan çalışabilmek için örnek kayıtları uygulama belleğinde tutar.
// Aynı anda gelen istekler listeleri bozmasın diye her işlem tek bir kilit (gate) içinde yapılır.
public class MockStudioRepository : IStudioRepository
{
    private readonly object gate = new();
    private readonly List<Room> rooms = [new(1, "Ring Salonu", 3), new(2, "Tatami Salonu", 8), new(3, "Kafes Salonu", 12)];
    private readonly List<Trainer> trainers = [new(1, "Ece", 600), new(2, "Deniz", 550), new(3, "Ada", 650), new(4, "Can", 500)];
    private readonly List<LessonType> lessonTypes = [new(1, "Boks"), new(2, "Jiu Jitsu"), new(3, "MMA")];
    // Uydurma adlar; database/02_seed.sql ile aynı sıradadır.
    private readonly List<Member> members = new[]
    {
        "Selin Aydın", "Merve Kılıç", "Burak Şahin", "Elif Yıldız",
        "Gökhan Öztürk", "Zeynep Çelik", "İrem Doğan", "Emre Koç",
        "Ayşe Güneş", "Derya Arslan", "Onur Kaplan", "Çiğdem Polat"
    }.Select((name, index) => new Member(index + 1, name, 1800,
        // Uydurma numaralar; ilk üç üyede örnek olarak durur (04_ek_ozellikler.sql ile aynı).
        index < 3 ? $"0500000000{index + 1}" : null, index < 3 ? new DateOnly(2026, 9, index + 1) : null)).ToList();
    private readonly List<Enrollment> enrollments = Enumerable.Range(1, 12)
        .Select(id => new Enrollment(id, (id - 1) % 3 + 1)).ToList();
    // Ring Salonu üç kişilik olduğu için 1. oturumdaki dördüncü üye bekleme listesindedir.
    private readonly List<SessionRegistration> registrations =
        [new(1, 1, 1), new(2, 1, 2), new(3, 1, 3), new(4, 1, 4), new(5, 2, 5), new(6, 2, 6)];
    private readonly List<Session> sessions;
    private readonly List<MembershipDue> dues;
    private int nextRoomId = 4;
    private int nextTrainerId = 5;
    private int nextLessonTypeId = 4;
    private int nextSessionId = 5;
    private int nextMemberId = 13;
    private int nextRegistrationId = 7;
    private readonly StudioClock clock;
    private readonly bool dailyDemoDates;
    private readonly DateOnly seedDate;

    public MockStudioRepository(StudioClock clock, bool dailyDemoDates = false)
    {
        this.clock = clock;
        this.dailyDemoDates = dailyDemoDates;
        var today = clock.Today;
        seedDate = today;
        sessions = [
            new(1, today, new TimeOnly(17, 0), 1, 1, 1),
            new(2, today, new TimeOnly(18, 0), 2, 2, 2),
            new(3, today.AddDays(1), new TimeOnly(10, 0), 3, 3, 3),
            new(4, today.AddDays(-1), new TimeOnly(16, 0), 1, 1, 4)
        ];
        // Aynı örnek aidatlar database/03_features.sql içinde de vardır.
        var period = today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var previousPeriod = today.AddMonths(-1).ToString("yyyy-MM", CultureInfo.InvariantCulture);
        dues = [
            new(1, period, 1800, true, today),
            new(2, period, 1800, false, null),
            new(3, period, 1800, true, today.AddDays(-10)),
            new(4, period, 1800, false, null),
            new(1, previousPeriod, 1800, true, today.AddMonths(-1)),
            new(5, previousPeriod, 1800, false, null)
        ];
    }

    // Kopya listeler ve değiştirilemez record'lar, verinin dışarıdan değiştirilmesini önler.

    // Salon
    public IReadOnlyList<Room> GetRooms() { lock (gate) return rooms.ToArray(); }
    public Room? GetRoom(int id) { lock (gate) return rooms.Find(x => x.Id == id); }
    public Room AddRoom(Room room)
    {
        lock (gate)
        {
            Require(!rooms.Any(x => TurkishText.SameName(x.Name, room.Name)), "Bu adda bir salon zaten var.");
            var saved = room with { Id = nextRoomId++ };
            rooms.Add(saved);
            return saved;
        }
    }
    public void UpdateRoom(Room room)
    {
        lock (gate)
        {
            var index = FindIndex(rooms, x => x.Id == room.Id);
            Require(!rooms.Any(x => x.Id != room.Id && TurkishText.SameName(x.Name, room.Name)), "Bu adda bir salon zaten var.");
            rooms[index] = room;
        }
    }
    public void DeleteRoom(int id)
    {
        lock (gate)
        {
            var index = FindIndex(rooms, x => x.Id == id);
            Require(!sessions.Any(x => x.RoomId == id), LinkedRecordMessage);
            rooms.RemoveAt(index);
        }
    }
    public int CountSessionsByRoom(int roomId) { lock (gate) return sessions.Count(x => x.RoomId == roomId); }

    // Eğitmen
    public IReadOnlyList<Trainer> GetTrainers() { lock (gate) return trainers.ToArray(); }
    public Trainer? GetTrainer(int id) { lock (gate) return trainers.Find(x => x.Id == id); }
    public Trainer AddTrainer(string name, decimal hourlyFee)
    {
        lock (gate)
        {
            var trainer = new Trainer(nextTrainerId++, name, hourlyFee);
            trainers.Add(trainer);
            return trainer;
        }
    }
    public void UpdateTrainerName(int id, string name)
    {
        lock (gate)
        {
            var index = FindIndex(trainers, x => x.Id == id);
            trainers[index] = trainers[index] with { Name = name };
        }
    }
    public void UpdateTrainerFee(int id, decimal amount)
    {
        lock (gate)
        {
            var index = FindIndex(trainers, x => x.Id == id);
            trainers[index] = trainers[index] with { HourlyFee = amount };
        }
    }
    public void DeleteTrainer(int id)
    {
        lock (gate)
        {
            var index = FindIndex(trainers, x => x.Id == id);
            Require(!sessions.Any(x => x.TrainerId == id), LinkedRecordMessage);
            trainers.RemoveAt(index);
        }
    }
    public int CountSessionsByTrainer(int trainerId) { lock (gate) return sessions.Count(x => x.TrainerId == trainerId); }

    // Ders türü
    public IReadOnlyList<LessonType> GetLessonTypes() { lock (gate) return lessonTypes.ToArray(); }
    public LessonType? GetLessonType(int id) { lock (gate) return lessonTypes.Find(x => x.Id == id); }
    public LessonType AddLessonType(string name)
    {
        lock (gate)
        {
            Require(!lessonTypes.Any(x => TurkishText.SameName(x.Name, name)), "Bu adda bir ders türü zaten var.");
            var lessonType = new LessonType(nextLessonTypeId++, name);
            lessonTypes.Add(lessonType);
            return lessonType;
        }
    }
    public void UpdateLessonTypeName(int id, string name)
    {
        lock (gate)
        {
            var index = FindIndex(lessonTypes, x => x.Id == id);
            Require(!lessonTypes.Any(x => x.Id != id && TurkishText.SameName(x.Name, name)), "Bu adda bir ders türü zaten var.");
            lessonTypes[index] = lessonTypes[index] with { Name = name };
        }
    }
    public void DeleteLessonType(int id)
    {
        lock (gate)
        {
            var index = FindIndex(lessonTypes, x => x.Id == id);
            Require(!sessions.Any(x => x.LessonTypeId == id) && !enrollments.Any(x => x.LessonTypeId == id), LinkedRecordMessage);
            lessonTypes.RemoveAt(index);
        }
    }
    public int CountSessionsByLessonType(int lessonTypeId) { lock (gate) return sessions.Count(x => x.LessonTypeId == lessonTypeId); }
    public int CountEnrollmentsByLessonType(int lessonTypeId) { lock (gate) return enrollments.Count(x => x.LessonTypeId == lessonTypeId); }

    // Ders programı
    public IReadOnlyList<Session> GetSessions(DateOnly? date = null, int? roomId = null, DateOnly? endDate = null)
    {
        // Bitiş verilmezse aralık tek gündür.
        var lastDate = endDate ?? date;
        lock (gate) return sessions.Select(x => dailyDemoDates
            ? x with { Date = clock.Today.AddDays(x.Date.DayNumber - seedDate.DayNumber) } : x)
            .Where(x => (!date.HasValue || (x.Date >= date && x.Date <= lastDate)) &&
            (!roomId.HasValue || x.RoomId == roomId)).OrderBy(x => x.Date).ThenBy(x => x.Time).ThenBy(x => x.Id).ToArray();
    }
    public Session? GetSession(int id) { lock (gate) return sessions.Find(x => x.Id == id); }
    public Session AddSession(Session session)
    {
        lock (gate)
        {
            RequireSessionReferences(session);
            RequireFreeSlot(session);
            var saved = session with { Id = nextSessionId++ };
            sessions.Add(saved);
            return saved;
        }
    }
    public void UpdateSession(Session session)
    {
        lock (gate)
        {
            var index = FindIndex(sessions, x => x.Id == session.Id);
            RequireSessionReferences(session);
            RequireFreeSlot(session);
            sessions[index] = session;
        }
    }
    public void DeleteSession(int id)
    {
        lock (gate)
        {
            sessions.RemoveAt(FindIndex(sessions, x => x.Id == id));
            registrations.RemoveAll(x => x.SessionId == id);
        }
    }

    public int CopySessions(DateOnly start, DateOnly end, int dayOffset)
    {
        lock (gate)
        {
            var source = sessions.Where(x => x.Date >= start && x.Date <= end)
                .OrderBy(x => x.Date).ThenBy(x => x.Time).ThenBy(x => x.Id).ToArray();
            var copied = 0;
            foreach (var session in source)
            {
                var copy = session with { Id = 0, Date = session.Date.AddDays(dayOffset) };
                if (!IsFreeSlot(copy)) continue;
                sessions.Add(copy with { Id = nextSessionId++ });
                copied++;
            }
            return copied;
        }
    }

    // Oturuma katılım kayıtları
    public IReadOnlyList<SessionMember> GetSessionMembers(int sessionId)
    {
        lock (gate) return registrations.Where(x => x.SessionId == sessionId).OrderBy(x => x.Id)
            .Select(x => new SessionMember(members.Single(member => member.Id == x.MemberId), x.Attended)).ToArray();
    }
    public IReadOnlyList<MemberSession> GetMemberSessions(int memberId, DateOnly start)
    {
        lock (gate) return registrations.Where(x => x.MemberId == memberId)
            .Select(x => new MemberSession(sessions.Single(session => session.Id == x.SessionId),
                registrations.Count(other => other.SessionId == x.SessionId && other.Id <= x.Id)))
            .Where(x => x.Session.Date >= start)
            .OrderBy(x => x.Session.Date).ThenBy(x => x.Session.Time).ThenBy(x => x.Session.Id).ToArray();
    }
    public IReadOnlyDictionary<int, int> GetRegistrationCounts(IReadOnlyList<int> sessionIds)
    {
        lock (gate) return registrations.Where(x => sessionIds.Contains(x.SessionId))
            .GroupBy(x => x.SessionId).ToDictionary(x => x.Key, x => x.Count());
    }
    public void AddRegistration(int sessionId, int memberId)
    {
        lock (gate)
        {
            if (!sessions.Any(x => x.Id == sessionId)) throw new KeyNotFoundException("Oturum bulunamadı.");
            Require(members.Any(x => x.Id == memberId), LinkedRecordMessage);
            Require(!registrations.Any(x => x.SessionId == sessionId && x.MemberId == memberId), "Bu üye bu oturuma zaten kayıtlı.");
            registrations.Add(new SessionRegistration(nextRegistrationId++, sessionId, memberId));
        }
    }
    public void DeleteRegistration(int sessionId, int memberId)
    {
        lock (gate) registrations.RemoveAt(FindIndex(registrations, x => x.SessionId == sessionId && x.MemberId == memberId));
    }
    public void UpdateAttendance(int sessionId, int memberId, bool? attended)
    {
        lock (gate)
        {
            var index = FindIndex(registrations, x => x.SessionId == sessionId && x.MemberId == memberId);
            registrations[index] = registrations[index] with { Attended = attended };
        }
    }
    public void ClearAttendance(int sessionId)
    {
        lock (gate)
            for (var i = 0; i < registrations.Count; i++)
                if (registrations[i].SessionId == sessionId) registrations[i] = registrations[i] with { Attended = null };
    }
    public AttendanceCount GetAttendance(int memberId, DateOnly lastDay)
    {
        lock (gate)
        {
            var marked = registrations.Where(x => x.MemberId == memberId && x.Attended is not null
                && sessions.Single(session => session.Id == x.SessionId).Date <= lastDay).ToArray();
            return new AttendanceCount(marked.Count(x => x.Attended == true), marked.Length);
        }
    }

    // Üye ve aylık aidat tutarı
    public IReadOnlyList<Member> GetMembers() { lock (gate) return members.ToArray(); }
    public Member? GetMember(int id) { lock (gate) return members.Find(x => x.Id == id); }
    public Member AddMember(Member member)
    {
        lock (gate)
        {
            var saved = member with { Id = nextMemberId++ };
            members.Add(saved);
            return saved;
        }
    }
    public void UpdateMember(Member member)
    {
        lock (gate)
        {
            var index = FindIndex(members, x => x.Id == member.Id);
            members[index] = member;
        }
    }
    public void UpdateMonthlyFee(int id, decimal amount)
    {
        lock (gate)
        {
            var index = FindIndex(members, x => x.Id == id);
            members[index] = members[index] with { MonthlyFee = amount };
        }
    }
    public void DeleteMember(int id)
    {
        lock (gate)
        {
            // Önce engel kontrol edilir; böylece silme yarıda kalıp bağlı kayıtları kaybetmez.
            var index = FindIndex(members, x => x.Id == id);
            Require(!dues.Any(x => x.MemberId == id && x.IsPaid), LinkedRecordMessage);
            enrollments.RemoveAll(x => x.MemberId == id);
            registrations.RemoveAll(x => x.MemberId == id);
            dues.RemoveAll(x => x.MemberId == id);
            members.RemoveAt(index);
        }
    }

    // Üye ders kayıtları
    public IReadOnlyList<Enrollment> GetEnrollments(int memberId)
    {
        lock (gate) return enrollments.Where(x => x.MemberId == memberId).ToArray();
    }
    public void ReplaceEnrollments(int memberId, IReadOnlyList<int> lessonTypeIds)
    {
        lock (gate)
        {
            FindIndex(members, x => x.Id == memberId);
            Require(lessonTypeIds.All(id => lessonTypes.Any(x => x.Id == id)), LinkedRecordMessage);
            enrollments.RemoveAll(x => x.MemberId == memberId);
            enrollments.AddRange(lessonTypeIds.Select(id => new Enrollment(memberId, id)));
        }
    }

    // Aylık ödeme kayıtları
    public IReadOnlyList<DueWithMember> GetDues(string? period = null, bool? isPaid = null)
    {
        lock (gate) return dues.Where(x => (period is null || x.Period == period) && (isPaid is null || x.IsPaid == isPaid))
            .Select(WithMember).ToArray();
    }
    public IReadOnlyList<DueWithMember> GetMemberDues(int memberId)
    {
        lock (gate) return dues.Where(x => x.MemberId == memberId).Select(WithMember).ToArray();
    }
    public MembershipDue? GetDue(int memberId, string period)
    {
        lock (gate) return dues.Find(x => x.MemberId == memberId && x.Period == period);
    }
    public int CountPaidDues(int memberId) { lock (gate) return dues.Count(x => x.MemberId == memberId && x.IsPaid); }
    public void AddDue(MembershipDue due)
    {
        lock (gate)
        {
            Require(members.Any(x => x.Id == due.MemberId), LinkedRecordMessage);
            Require(!dues.Any(x => x.MemberId == due.MemberId && x.Period == due.Period),
                $"Bu üyenin {due.Period} dönemi için aidat kaydı zaten var.");
            dues.Add(due);
        }
    }
    public IReadOnlyList<decimal> AddMissingDues(string period)
    {
        lock (gate)
        {
            var added = members.Where(x => x.MonthlyFee > 0 && !dues.Any(due => due.MemberId == x.Id && due.Period == period))
                .Select(x => new MembershipDue(x.Id, period, x.MonthlyFee, false, null)).ToArray();
            dues.AddRange(added);
            return added.Select(x => x.Amount).ToArray();
        }
    }
    public void SaveDue(MembershipDue due)
    {
        lock (gate)
        {
            Require(members.Any(x => x.Id == due.MemberId), LinkedRecordMessage);
            dues.RemoveAll(x => x.MemberId == due.MemberId && x.Period == due.Period);
            dues.Add(due);
        }
    }
    public void DeleteDue(int memberId, string period)
    {
        lock (gate) dues.RemoveAt(FindIndex(dues, x => x.MemberId == memberId && x.Period == period));
    }

    // Tahsilat raporu: bellekte SQL olmadığı için aynı toplamlar LINQ ile bulunur.
    public CollectionTotals GetCollectionTotals(DateOnly weekStart, DateOnly weekEnd, DateOnly monthStart, DateOnly monthEnd)
    {
        lock (gate)
        {
            var week = dues.Where(x => x.IsPaid && x.PaidOn >= weekStart && x.PaidOn <= weekEnd).ToArray();
            var month = dues.Where(x => x.IsPaid && x.PaidOn >= monthStart && x.PaidOn <= monthEnd).ToArray();
            var pending = dues.Where(x => !x.IsPaid).ToArray();
            return new CollectionTotals(week.Sum(x => x.Amount), week.Length,
                month.Sum(x => x.Amount), month.Length, pending.Sum(x => x.Amount), pending.Length);
        }
    }
    public IReadOnlyList<MonthlyTotal> GetMonthlyTotals(DateOnly start, DateOnly end)
    {
        lock (gate) return dues.Where(x => x.IsPaid && x.PaidOn >= start && x.PaidOn <= end)
            .GroupBy(x => new DateOnly(x.PaidOn!.Value.Year, x.PaidOn.Value.Month, 1))
            .Select(x => new MonthlyTotal(x.Key, x.Sum(due => due.Amount))).ToArray();
    }
    public IReadOnlyList<DueWithMember> GetPayments(DateOnly start, DateOnly end)
    {
        lock (gate) return dues.Where(x => x.IsPaid && x.PaidOn >= start && x.PaidOn <= end).Select(WithMember).ToArray();
    }

    // Aşağıdakiler kilit içinden çağrılır ve PostgreSQL'in FK / UNIQUE kurallarının bellekteki karşılığıdır.
    // Servis aynı kontrolü önceden yapar; bunlar araya giren eşzamanlı isteği yakalar.
    private const string LinkedRecordMessage = "Kayıt başka kayıtlarla bağlantılı veya bağlı kayıt az önce silindi. Sayfayı yenileyip tekrar deneyin.";
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new ConflictException(message);
    }
    private void RequireSessionReferences(Session session) => Require(
        rooms.Any(x => x.Id == session.RoomId) && trainers.Any(x => x.Id == session.TrainerId)
        && lessonTypes.Any(x => x.Id == session.LessonTypeId), LinkedRecordMessage);
    private bool IsFreeSlot(Session session) =>
        !sessions.Any(x => x.Id != session.Id && x.Date == session.Date && x.Time == session.Time
            && (x.RoomId == session.RoomId || x.TrainerId == session.TrainerId));
    private void RequireFreeSlot(Session session) => Require(IsFreeSlot(session),
        "Salon veya eğitmen bu tarih ve saatte dolu.");
    private static int FindIndex<T>(List<T> list, Predicate<T> match)
    {
        var index = list.FindIndex(match);
        return index >= 0 ? index : throw new KeyNotFoundException("Kayıt bulunamadı.");
    }
    private DueWithMember WithMember(MembershipDue due) => new(due.MemberId,
        members.Single(x => x.Id == due.MemberId).Name, due.Period, due.Amount, due.IsPaid, due.PaidOn);
}
