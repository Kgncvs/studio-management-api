using Npgsql;
using StudioManagement.Models;

namespace StudioManagement.Repositories;

// Kayıtları kalıcı saklamak için aynı veri işlemlerini PostgreSQL’de yürütür.
// Aynı sözleşme ve modeller: Controller / Service / DTO katmanları değişmez.
public class PostgresStudioRepository(NpgsqlDataSource dataSource) : IStudioRepository
{
    public void CheckConnection()
    {
        // LIMIT 0 veri okumaz; tablo veya sütun eksikse (ör. 04_ek_ozellikler.sql çalışmadıysa) hata verir.
        using var command = dataSource.CreateCommand("""
            SELECT id, name, capacity FROM studio.rooms LIMIT 0;
            SELECT id, name, hourly_fee FROM studio.trainers LIMIT 0;
            SELECT id, name FROM studio.lesson_types LIMIT 0;
            SELECT id, session_date, start_time, lesson_type_id, room_id, trainer_id, duration_minutes FROM studio.sessions LIMIT 0;
            SELECT id, name, monthly_fee, phone, joined_on FROM studio.members LIMIT 0;
            SELECT member_id, lesson_type_id FROM studio.enrollments LIMIT 0;
            SELECT member_id, period, amount, is_paid, paid_on FROM studio.membership_dues LIMIT 0;
            SELECT id, session_id, member_id, attended FROM studio.session_registrations LIMIT 0;
            """);
        command.ExecuteNonQuery();
    }

    // Salon
    public IReadOnlyList<Room> GetRooms() => Query("SELECT id, name, capacity FROM studio.rooms ORDER BY id", ReadRoom);
    public Room? GetRoom(int id) => Query("SELECT id, name, capacity FROM studio.rooms WHERE id = @id",
        ReadRoom, ("id", id)).SingleOrDefault();
    public Room AddRoom(Room room) => Query("""
        INSERT INTO studio.rooms (name, capacity) VALUES (@name, @capacity)
        RETURNING id, name, capacity
        """, ReadRoom, ("name", room.Name), ("capacity", room.Capacity)).Single();
    public void UpdateRoom(Room room) => Execute("UPDATE studio.rooms SET name = @name, capacity = @capacity WHERE id = @id",
        ("name", room.Name), ("capacity", room.Capacity), ("id", room.Id));
    // Oturumu olan salonu FK kuralı da sildirmez; servis kontrolünden sonra eklenen oturum böylece korunur.
    public void DeleteRoom(int id) => Execute("DELETE FROM studio.rooms WHERE id = @id", ("id", id));
    public int CountSessionsByRoom(int roomId) => Count("SELECT count(*)::int FROM studio.sessions WHERE room_id = @id", roomId);

    // Eğitmen
    public IReadOnlyList<Trainer> GetTrainers() => Query("SELECT id, name, hourly_fee FROM studio.trainers ORDER BY id", ReadTrainer);
    public Trainer? GetTrainer(int id) => Query("SELECT id, name, hourly_fee FROM studio.trainers WHERE id = @id",
        ReadTrainer, ("id", id)).SingleOrDefault();
    public Trainer AddTrainer(string name, decimal hourlyFee) => Query("""
        INSERT INTO studio.trainers (name, hourly_fee) VALUES (@name, @fee)
        RETURNING id, name, hourly_fee
        """, ReadTrainer, ("name", name), ("fee", hourlyFee)).Single();
    public void UpdateTrainerName(int id, string name) => Execute("UPDATE studio.trainers SET name = @name WHERE id = @id",
        ("name", name), ("id", id));
    public void UpdateTrainerFee(int id, decimal amount) => Execute("UPDATE studio.trainers SET hourly_fee = @fee WHERE id = @id",
        ("fee", amount), ("id", id));
    public void DeleteTrainer(int id) => Execute("DELETE FROM studio.trainers WHERE id = @id", ("id", id));
    public int CountSessionsByTrainer(int trainerId) => Count("SELECT count(*)::int FROM studio.sessions WHERE trainer_id = @id", trainerId);

    // Ders türü
    public IReadOnlyList<LessonType> GetLessonTypes() => Query("SELECT id, name FROM studio.lesson_types ORDER BY id", ReadLessonType);
    public LessonType? GetLessonType(int id) => Query("SELECT id, name FROM studio.lesson_types WHERE id = @id",
        ReadLessonType, ("id", id)).SingleOrDefault();
    public LessonType AddLessonType(string name) => Query("INSERT INTO studio.lesson_types (name) VALUES (@name) RETURNING id, name",
        ReadLessonType, ("name", name)).Single();
    public void UpdateLessonTypeName(int id, string name) => Execute("UPDATE studio.lesson_types SET name = @name WHERE id = @id",
        ("name", name), ("id", id));
    public void DeleteLessonType(int id) => Execute("DELETE FROM studio.lesson_types WHERE id = @id", ("id", id));
    public int CountSessionsByLessonType(int lessonTypeId) => Count("SELECT count(*)::int FROM studio.sessions WHERE lesson_type_id = @id", lessonTypeId);
    public int CountEnrollmentsByLessonType(int lessonTypeId) => Count("SELECT count(*)::int FROM studio.enrollments WHERE lesson_type_id = @id", lessonTypeId);

    // Ders programı
    public IReadOnlyList<Session> GetSessions(DateOnly? date = null, int? roomId = null, DateOnly? endDate = null)
    {
        var sql = "SELECT id, session_date, start_time, lesson_type_id, room_id, trainer_id, duration_minutes FROM studio.sessions WHERE true";
        var parameters = new List<(string, object)>();
        if (date.HasValue)
        {
            // Bitiş verilmezse aralık tek gündür.
            sql += " AND session_date BETWEEN @date AND @endDate";
            parameters.Add(("date", date.Value));
            parameters.Add(("endDate", endDate ?? date.Value));
        }
        if (roomId.HasValue) { sql += " AND room_id = @room"; parameters.Add(("room", roomId.Value)); }
        return Query(sql + " ORDER BY session_date, start_time, id", ReadSession, parameters.ToArray());
    }
    public Session? GetSession(int id) => Query("""
        SELECT id, session_date, start_time, lesson_type_id, room_id, trainer_id, duration_minutes
        FROM studio.sessions WHERE id = @id
        """, ReadSession, ("id", id)).SingleOrDefault();
    public Session AddSession(Session session) => Query("""
        INSERT INTO studio.sessions (session_date, start_time, lesson_type_id, room_id, trainer_id, duration_minutes)
        VALUES (@date, @time, @lesson, @room, @trainer, @duration)
        RETURNING id, session_date, start_time, lesson_type_id, room_id, trainer_id, duration_minutes
        """, ReadSession, ("date", session.Date), ("time", session.Time), ("lesson", session.LessonTypeId),
        ("room", session.RoomId), ("trainer", session.TrainerId), ("duration", session.DurationMinutes)).Single();
    public void UpdateSession(Session session) => Execute("""
        UPDATE studio.sessions SET session_date = @date, start_time = @time,
        lesson_type_id = @lesson, room_id = @room, trainer_id = @trainer,
        duration_minutes = @duration WHERE id = @id
        """, ("date", session.Date), ("time", session.Time), ("lesson", session.LessonTypeId),
        ("room", session.RoomId), ("trainer", session.TrainerId), ("duration", session.DurationMinutes), ("id", session.Id));
    // Katılım kayıtlarını aynı komut içinde FK'deki ON DELETE CASCADE siler.
    public void DeleteSession(int id) => Execute("DELETE FROM studio.sessions WHERE id = @id", ("id", id));

    // Bütün hafta tek komutla kopyalanır. Dolu saatleri iki UNIQUE indeks bulur, ON CONFLICT o satırları atlar.
    public int CopySessions(DateOnly start, DateOnly end, int dayOffset) => Query("""
        INSERT INTO studio.sessions (session_date, start_time, lesson_type_id, room_id, trainer_id, duration_minutes)
        SELECT session_date + @offset, start_time, lesson_type_id, room_id, trainer_id, duration_minutes
        FROM studio.sessions WHERE session_date BETWEEN @start AND @end
        ORDER BY session_date, start_time, id
        ON CONFLICT DO NOTHING
        RETURNING id
        """, row => row.GetInt32(0), ("offset", dayOffset), ("start", start), ("end", end)).Count;

    // Oturuma katılım kayıtları
    public IReadOnlyList<SessionMember> GetSessionMembers(int sessionId) => Query("""
        SELECT m.id, m.name, m.monthly_fee, m.phone, m.joined_on, r.attended
        FROM studio.session_registrations r JOIN studio.members m ON m.id = r.member_id
        WHERE r.session_id = @id ORDER BY r.id
        """, row => new SessionMember(ReadMember(row), row.IsDBNull(5) ? null : row.GetBoolean(5)), ("id", sessionId));
    // Alt sorgu üyenin o oturumdaki sırasını sayar; servis bunu kapasiteyle karşılaştırıp beklemeyi bulur.
    public IReadOnlyList<MemberSession> GetMemberSessions(int memberId, DateOnly start) => Query("""
        SELECT s.id, s.session_date, s.start_time, s.lesson_type_id, s.room_id, s.trainer_id, s.duration_minutes,
               (SELECT count(*)::int FROM studio.session_registrations other
                WHERE other.session_id = r.session_id AND other.id <= r.id)
        FROM studio.session_registrations r JOIN studio.sessions s ON s.id = r.session_id
        WHERE r.member_id = @id AND s.session_date >= @start
        ORDER BY s.session_date, s.start_time, s.id
        """, row => new MemberSession(ReadSession(row), row.GetInt32(7)), ("id", memberId), ("start", start));
    public IReadOnlyDictionary<int, int> GetRegistrationCounts(IReadOnlyList<int> sessionIds) => Query("""
        SELECT session_id, count(*)::int FROM studio.session_registrations
        WHERE session_id = ANY(@ids) GROUP BY session_id
        """, row => (SessionId: row.GetInt32(0), Count: row.GetInt32(1)), ("ids", sessionIds.ToArray()))
        .ToDictionary(x => x.SessionId, x => x.Count);
    public void AddRegistration(int sessionId, int memberId)
    {
        using var connection = dataSource.OpenConnection();
        using var transaction = connection.BeginTransaction();
        // Oturum satırı kilitlenir; aynı anda gelen iki kayıt sıraya girer ve bekleme sırası karışmaz.
        using var lockSession = new NpgsqlCommand("SELECT id FROM studio.sessions WHERE id = @session FOR UPDATE", connection, transaction);
        lockSession.Parameters.AddWithValue("session", sessionId);
        if (lockSession.ExecuteScalar() is null) throw new KeyNotFoundException("Oturum bulunamadı.");
        using var insert = new NpgsqlCommand(
            "INSERT INTO studio.session_registrations (session_id, member_id) VALUES (@session, @member)", connection, transaction);
        insert.Parameters.AddWithValue("session", sessionId);
        insert.Parameters.AddWithValue("member", memberId);
        insert.ExecuteNonQuery();
        transaction.Commit();
    }
    public void DeleteRegistration(int sessionId, int memberId) => Execute(
        "DELETE FROM studio.session_registrations WHERE session_id = @session AND member_id = @member",
        ("session", sessionId), ("member", memberId));
    public void UpdateAttendance(int sessionId, int memberId, bool? attended) => Execute(
        "UPDATE studio.session_registrations SET attended = @attended WHERE session_id = @session AND member_id = @member",
        ("attended", OrNull(attended)), ("session", sessionId), ("member", memberId));
    // Kayıtlı üye olmayabilir; Execute sıfır satırda hata verdiği için burada kullanılmaz.
    public void ClearAttendance(int sessionId)
    {
        using var command = CreateCommand("UPDATE studio.session_registrations SET attended = NULL WHERE session_id = @id", [("id", sessionId)]);
        command.ExecuteNonQuery();
    }
    // count(sütun) boş (NULL) satırları saymaz; yoklaması alınmamış dersler böylece dışarıda kalır.
    public AttendanceCount GetAttendance(int memberId, DateOnly lastDay) => Query("""
        SELECT count(*) FILTER (WHERE r.attended)::int, count(r.attended)::int
        FROM studio.session_registrations r JOIN studio.sessions s ON s.id = r.session_id
        WHERE r.member_id = @id AND s.session_date <= @lastDay
        """, row => new AttendanceCount(row.GetInt32(0), row.GetInt32(1)), ("id", memberId), ("lastDay", lastDay)).Single();

    // Üye ve aylık aidat tutarı
    public IReadOnlyList<Member> GetMembers() => Query("SELECT id, name, monthly_fee, phone, joined_on FROM studio.members ORDER BY id", ReadMember);
    public Member? GetMember(int id) => Query("SELECT id, name, monthly_fee, phone, joined_on FROM studio.members WHERE id = @id",
        ReadMember, ("id", id)).SingleOrDefault();
    public Member AddMember(Member member) => Query("""
        INSERT INTO studio.members (name, monthly_fee, phone, joined_on) VALUES (@name, @fee, @phone, @joinedOn)
        RETURNING id, name, monthly_fee, phone, joined_on
        """, ReadMember, ("name", member.Name), ("fee", member.MonthlyFee), ("phone", OrNull(member.Phone)), ("joinedOn", OrNull(member.JoinedOn))).Single();
    public void UpdateMember(Member member) => Execute(
        "UPDATE studio.members SET name = @name, monthly_fee = @fee, phone = @phone, joined_on = @joinedOn WHERE id = @id",
        ("name", member.Name), ("fee", member.MonthlyFee), ("phone", OrNull(member.Phone)), ("joinedOn", OrNull(member.JoinedOn)), ("id", member.Id));
    public void UpdateMonthlyFee(int id, decimal amount) => Execute("UPDATE studio.members SET monthly_fee = @amount WHERE id = @id",
        ("amount", amount), ("id", id));

    public void DeleteMember(int id)
    {
        using var connection = dataSource.OpenConnection();
        using var transaction = connection.BeginTransaction();
        // Üye satırı kilitlenir; silme bitene kadar bu üyeye yeni ders, katılım veya aidat eklenemez.
        LockMember(id, connection, transaction);
        string[] commands =
        [
            "DELETE FROM studio.enrollments WHERE member_id = @id",
            "DELETE FROM studio.session_registrations WHERE member_id = @id",
            "DELETE FROM studio.membership_dues WHERE member_id = @id AND NOT is_paid",
            // Ödenmiş aidat kaldıysa FK bu komutu reddeder; commit olmadığı için önceki silmeler de geri alınır.
            "DELETE FROM studio.members WHERE id = @id"
        ];
        foreach (var sql in commands)
        {
            using var command = new NpgsqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("id", id);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    // Üye ders kayıtları
    public IReadOnlyList<Enrollment> GetEnrollments(int memberId) => Query("""
        SELECT member_id, lesson_type_id FROM studio.enrollments WHERE member_id = @id ORDER BY lesson_type_id
        """, row => new Enrollment(row.GetInt32(0), row.GetInt32(1)), ("id", memberId));

    public void ReplaceEnrollments(int memberId, IReadOnlyList<int> lessonTypeIds)
    {
        using var connection = dataSource.OpenConnection();
        using var transaction = connection.BeginTransaction();
        // Aynı üyenin iki eşzamanlı değişikliği birbirinin derslerini karıştırmaz.
        LockMember(memberId, connection, transaction);
        using var delete = new NpgsqlCommand("DELETE FROM studio.enrollments WHERE member_id = @id", connection, transaction);
        delete.Parameters.AddWithValue("id", memberId);
        delete.ExecuteNonQuery();
        foreach (var lessonId in lessonTypeIds)
        {
            using var insert = new NpgsqlCommand("INSERT INTO studio.enrollments (member_id, lesson_type_id) VALUES (@member, @lesson)", connection, transaction);
            insert.Parameters.AddWithValue("member", memberId);
            insert.Parameters.AddWithValue("lesson", lessonId);
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    // Aylık ödeme kayıtları
    private const string DueWithMemberSelect = """
        SELECT d.member_id, m.name, d.period, d.amount, d.is_paid, d.paid_on
        FROM studio.membership_dues d JOIN studio.members m ON m.id = d.member_id WHERE true
        """;
    public IReadOnlyList<DueWithMember> GetDues(string? period = null, bool? isPaid = null)
    {
        var sql = DueWithMemberSelect;
        var parameters = new List<(string, object)>();
        if (period is not null) { sql += " AND d.period = @period"; parameters.Add(("period", period)); }
        if (isPaid.HasValue) { sql += " AND d.is_paid = @paid"; parameters.Add(("paid", isPaid.Value)); }
        return Query(sql, ReadDueWithMember, parameters.ToArray());
    }
    public IReadOnlyList<DueWithMember> GetMemberDues(int memberId) =>
        Query(DueWithMemberSelect + " AND d.member_id = @id", ReadDueWithMember, ("id", memberId));
    public MembershipDue? GetDue(int memberId, string period) => Query("""
        SELECT member_id, period, amount, is_paid, paid_on FROM studio.membership_dues
        WHERE member_id = @id AND period = @period
        """, row => new MembershipDue(row.GetInt32(0), row.GetString(1), row.GetDecimal(2), row.GetBoolean(3), ReadDate(row, 4)),
        ("id", memberId), ("period", period)).SingleOrDefault();
    public int CountPaidDues(int memberId) => Count("SELECT count(*)::int FROM studio.membership_dues WHERE member_id = @id AND is_paid", memberId);
    public void AddDue(MembershipDue due) => Execute("""
        INSERT INTO studio.membership_dues (member_id, period, amount, is_paid, paid_on)
        VALUES (@id, @period, @amount, @paid, @paidOn)
        """, DueParameters(due));
    // Üyeler tek tek okunup yazılmaz; tek INSERT ... SELECT yarım kalmaz. Kaydı olan üyeyi birincil anahtar atlatır.
    // FOR KEY SHARE: o anda silinen üye beklenir ve atlanır; bütün işlem geri alınmaz.
    public IReadOnlyList<decimal> AddMissingDues(string period) => Query("""
        INSERT INTO studio.membership_dues (member_id, period, amount, is_paid)
        SELECT id, @period, monthly_fee, false FROM studio.members WHERE monthly_fee > 0
        FOR KEY SHARE
        ON CONFLICT DO NOTHING
        RETURNING amount
        """, row => row.GetDecimal(0), ("period", period));
    public void SaveDue(MembershipDue due) => Execute("""
        INSERT INTO studio.membership_dues (member_id, period, amount, is_paid, paid_on)
        VALUES (@id, @period, @amount, @paid, @paidOn)
        ON CONFLICT (member_id, period) DO UPDATE
        SET amount = EXCLUDED.amount, is_paid = EXCLUDED.is_paid, paid_on = EXCLUDED.paid_on
        """, DueParameters(due));
    public void DeleteDue(int memberId, string period) => Execute(
        "DELETE FROM studio.membership_dues WHERE member_id = @id AND period = @period", ("id", memberId), ("period", period));

    // Tahsilat raporu: toplamları veritabanı hesaplar, satırlar API'ye taşınmaz.
    // FILTER, tek sorguda her toplamın yalnızca kendi koşuluna uyan satırları almasını sağlar.
    // WHERE, eski ödemeleri baştan eler; tablo büyüyünce 03_features.sql içindeki iki kısmi indeks kullanılabilir.
    public CollectionTotals GetCollectionTotals(DateOnly weekStart, DateOnly weekEnd, DateOnly monthStart, DateOnly monthEnd) => Query("""
        SELECT coalesce(sum(amount) FILTER (WHERE is_paid AND paid_on BETWEEN @weekStart AND @weekEnd), 0),
               count(*) FILTER (WHERE is_paid AND paid_on BETWEEN @weekStart AND @weekEnd)::int,
               coalesce(sum(amount) FILTER (WHERE is_paid AND paid_on BETWEEN @monthStart AND @monthEnd), 0),
               count(*) FILTER (WHERE is_paid AND paid_on BETWEEN @monthStart AND @monthEnd)::int,
               coalesce(sum(amount) FILTER (WHERE NOT is_paid), 0),
               count(*) FILTER (WHERE NOT is_paid)::int
        FROM studio.membership_dues
        WHERE NOT is_paid
           OR (is_paid AND paid_on BETWEEN least(@weekStart, @monthStart) AND greatest(@weekEnd, @monthEnd))
        """, row => new CollectionTotals(row.GetDecimal(0), row.GetInt32(1), row.GetDecimal(2), row.GetInt32(3),
            row.GetDecimal(4), row.GetInt32(5)),
        ("weekStart", weekStart), ("weekEnd", weekEnd), ("monthStart", monthStart), ("monthEnd", monthEnd)).Single();
    public IReadOnlyList<MonthlyTotal> GetMonthlyTotals(DateOnly start, DateOnly end) => Query("""
        SELECT date_trunc('month', paid_on::timestamp)::date, sum(amount)
        FROM studio.membership_dues
        WHERE is_paid AND paid_on BETWEEN @start AND @end
        GROUP BY 1
        """, row => new MonthlyTotal(row.GetFieldValue<DateOnly>(0), row.GetDecimal(1)), ("start", start), ("end", end));
    public IReadOnlyList<DueWithMember> GetPayments(DateOnly start, DateOnly end) => Query(
        DueWithMemberSelect + " AND d.is_paid AND d.paid_on BETWEEN @start AND @end", ReadDueWithMember, ("start", start), ("end", end));

    private static void LockMember(int id, NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        using var command = new NpgsqlCommand("SELECT id FROM studio.members WHERE id = @id FOR UPDATE", connection, transaction);
        command.Parameters.AddWithValue("id", id);
        if (command.ExecuteScalar() is null) throw new KeyNotFoundException("Üye bulunamadı.");
    }
    private List<T> Query<T>(string sql, Func<NpgsqlDataReader, T> map, params (string Name, object Value)[] parameters)
    {
        using var command = CreateCommand(sql, parameters);
        using var reader = command.ExecuteReader();
        var results = new List<T>();
        while (reader.Read()) results.Add(map(reader));
        return results;
    }
    private int Count(string sql, int id) => Query(sql, row => row.GetInt32(0), ("id", id)).Single();
    // INSERT, UPDATE ve DELETE için: hiçbir satır etkilenmediyse kayıt yoktur.
    private void Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var command = CreateCommand(sql, parameters);
        if (command.ExecuteNonQuery() == 0) throw new KeyNotFoundException("Kayıt bulunamadı.");
    }
    private NpgsqlCommand CreateCommand(string sql, (string Name, object Value)[] parameters)
    {
        var command = dataSource.CreateCommand(sql);
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter.Name, parameter.Value);
        return command;
    }
    private static (string, object)[] DueParameters(MembershipDue due) =>
    [
        ("id", due.MemberId), ("period", due.Period), ("amount", due.Amount), ("paid", due.IsPaid),
        ("paidOn", OrNull(due.PaidOn))
    ];
    // C# null değeri SQL'e DBNull olarak gönderilir.
    private static object OrNull(object? value) => value ?? DBNull.Value;
    private static Room ReadRoom(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1), row.GetInt32(2));
    private static Trainer ReadTrainer(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1), row.GetDecimal(2));
    private static LessonType ReadLessonType(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1));
    private static Member ReadMember(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1), row.GetDecimal(2),
        row.IsDBNull(3) ? null : row.GetString(3), ReadDate(row, 4));
    private static Session ReadSession(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetFieldValue<DateOnly>(1),
        row.GetFieldValue<TimeOnly>(2), row.GetInt32(3), row.GetInt32(4), row.GetInt32(5), row.GetInt32(6));
    private static DueWithMember ReadDueWithMember(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1),
        row.GetString(2), row.GetDecimal(3), row.GetBoolean(4), ReadDate(row, 5));
    private static DateOnly? ReadDate(NpgsqlDataReader row, int index) =>
        row.IsDBNull(index) ? null : row.GetFieldValue<DateOnly>(index);
}
