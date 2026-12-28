namespace StudioManagement.DTOs;

// Tahsilat raporu ekranına giden toplamları, grafiği ve listeleri tanımlar.
public record CollectionReportDto(
    DateOnly Date,
    PeriodTotalDto Week,
    PeriodTotalDto Month,
    PendingTotalDto Pending,
    IReadOnlyList<MonthTotalDto> Trend,
    IReadOnlyList<DueListItemDto> Payments,
    IReadOnlyList<DueListItemDto> PendingDues,
    string Currency);

public record PeriodTotalDto(DateOnly Start, DateOnly End, decimal Total, int Count);
public record PendingTotalDto(decimal Total, int Count);
public record MonthTotalDto(string Month, decimal Total);

// Seçilen günlerdeki kontenjan kullanımı. Rate, dolu yerlerin yüzdesidir (0-100).
public record OccupancyReportDto(
    DateOnly Start,
    DateOnly End,
    OccupancyRowDto Total,
    IReadOnlyList<OccupancyRowDto> Rooms,
    IReadOnlyList<OccupancyRowDto> Lessons);

public record OccupancyRowDto(string Name, int Sessions, int Capacity, int Seated, int Waiting, int Rate);

// Eğitmenlerin seçilen aydaki kazancı. Yalnızca bitmiş dersler sayılır.
public record TrainerEarningsDto(string Period, IReadOnlyList<TrainerEarningDto> Trainers, decimal Total, string Currency);
public record TrainerEarningDto(int TrainerId, string Name, int Sessions, int Minutes, decimal HourlyFee, decimal Amount);
