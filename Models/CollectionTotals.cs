namespace StudioManagement.Models;

// Tahsilat raporu için veri kaynağının hesapladığı toplamları taşır.
public record CollectionTotals(
    decimal WeekTotal,
    int WeekCount,
    decimal MonthTotal,
    int MonthCount,
    decimal PendingTotal,
    int PendingCount);

// Month, ilgili ayın ilk günüdür.
public record MonthlyTotal(DateOnly Month, decimal Total);
