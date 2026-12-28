namespace StudioManagement.Models;

// Oturuma kayıtlı üye ve yoklaması. Attended boşsa (null) yoklama henüz alınmamıştır.
public record SessionMember(Member Member, bool? Attended);

// Üyenin yoklaması alınmış derslerinin sayısı ve bunların kaçına geldiği.
public record AttendanceCount(int Attended, int Total);
