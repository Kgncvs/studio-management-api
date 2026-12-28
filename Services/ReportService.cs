using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Seçilen güne göre hafta, ay ve altı aylık tarih aralıklarını belirleyip tahsilat raporunu kurar.
// Toplamları repository (PostgreSQL'de SUM) hesaplar; burada bütün aidatlar okunup toplanmaz.
public class ReportService(IStudioRepository repository, SessionService sessions, StudioClock clock)
{
    public CollectionReportDto GetCollectionReport(DateOnly? date)
    {
        var day = date ?? clock.Today;
        DateOnly weekStart, weekEnd, monthStart, monthEnd, trendStart;
        try
        {
            weekStart = InputRules.WeekStart(day);
            weekEnd = weekStart.AddDays(6);
            monthStart = new DateOnly(day.Year, day.Month, 1);
            monthEnd = new DateOnly(day.Year, day.Month, DateTime.DaysInMonth(day.Year, day.Month));
            trendStart = monthStart.AddMonths(-5);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new ValidationException("Rapor tarihi desteklenen aralığın dışında.");
        }

        var totals = repository.GetCollectionTotals(weekStart, weekEnd, monthStart, monthEnd);
        var monthlyTotals = repository.GetMonthlyTotals(trendStart, monthEnd).ToDictionary(x => x.Month, x => x.Total);
        // Ödeme olmayan ay sorgudan gelmez; grafikte eksik kalmaması için 0 yazılır.
        var trend = Enumerable.Range(0, 6)
            .Select(offset => trendStart.AddMonths(offset))
            .Select(month => new MonthTotalDto(month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                monthlyTotals.GetValueOrDefault(month)))
            .ToArray();
        var payments = repository.GetPayments(monthStart, monthEnd)
            .OrderByDescending(x => x.PaidOn)
            .ThenBy(x => x.MemberName, TurkishText.NameOrder)
            .ThenBy(x => x.MemberId)
            .ThenBy(x => x.Period, StringComparer.Ordinal)
            .Select(MembershipFeeService.ToListItem)
            .ToArray();
        var pendingDues = repository.GetDues(isPaid: false)
            .OrderBy(x => x.Period, StringComparer.Ordinal)
            .ThenBy(x => x.MemberName, TurkishText.NameOrder)
            .ThenBy(x => x.MemberId)
            .Select(MembershipFeeService.ToListItem)
            .ToArray();

        return new CollectionReportDto(
            day,
            new PeriodTotalDto(weekStart, weekEnd, totals.WeekTotal, totals.WeekCount),
            new PeriodTotalDto(monthStart, monthEnd, totals.MonthTotal, totals.MonthCount),
            new PendingTotalDto(totals.PendingTotal, totals.PendingCount),
            trend,
            payments,
            pendingDues,
            "TRY");
    }

    // Tarih verilmezse bu hafta raporlanır. Aralık kuralları (en fazla 62 gün) SessionService'tedir.
    public OccupancyReportDto GetOccupancyReport(DateOnly? date, DateOnly? endDate)
    {
        if (date is null && endDate is null)
        {
            date = InputRules.WeekStart(clock.Today);
            endDate = date.Value.AddDays(6);
        }
        var rows = sessions.GetSessions(date, null, endDate ?? date);
        // Oturumu olmayan salon ve ders de listelenir; boş kalan yer raporda görünmelidir.
        return new OccupancyReportDto(date!.Value, endDate ?? date.Value, ToRow("Toplam", rows),
            repository.GetRooms().Select(room => ToRow(room.Name, rows.Where(x => x.RoomId == room.Id))).ToArray(),
            repository.GetLessonTypes().Select(lesson => ToRow(lesson.Name, rows.Where(x => x.LessonTypeId == lesson.Id))).ToArray());
    }

    // Dönem verilmezse bu ay hesaplanır. Kazanç = biten derslerin süresi x eğitmenin şimdiki saatlik ücreti.
    public TrainerEarningsDto GetTrainerEarnings(string? period)
    {
        period ??= clock.Today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        InputRules.Period(period);
        var monthStart = DateOnly.ParseExact(period + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var monthEnd = new DateOnly(monthStart.Year, monthStart.Month, DateTime.DaysInMonth(monthStart.Year, monthStart.Month));
        var now = clock.Now;
        var finished = repository.GetSessions(monthStart, endDate: monthEnd)
            .Where(x => x.Date.ToDateTime(x.Time) <= now.AddMinutes(-x.DurationMinutes))
            .ToLookup(x => x.TrainerId);
        var trainers = repository.GetTrainers().Select(trainer =>
        {
            var minutes = finished[trainer.Id].Sum(x => x.DurationMinutes);
            var amount = Math.Round(minutes * trainer.HourlyFee / 60, 2, MidpointRounding.AwayFromZero);
            return new TrainerEarningDto(trainer.Id, trainer.Name, finished[trainer.Id].Count(), minutes, trainer.HourlyFee, amount);
        }).ToArray();
        return new TrainerEarningsDto(period, trainers, trainers.Sum(x => x.Amount), "TRY");
    }

    private static OccupancyRowDto ToRow(string name, IEnumerable<SessionDto> source)
    {
        var rows = source.ToArray();
        var capacity = rows.Sum(x => x.Capacity);
        // Bekleyenler dolu yer sayılmaz; böylece oran yüzde 100'ü aşmaz.
        var seated = rows.Sum(x => Math.Min(x.MemberCount, x.Capacity));
        var rate = capacity == 0 ? 0 : (int)Math.Round(seated * 100m / capacity, MidpointRounding.AwayFromZero);
        return new OccupancyRowDto(name, rows.Length, capacity, seated, rows.Sum(x => x.MemberCount) - seated, rate);
    }
}
