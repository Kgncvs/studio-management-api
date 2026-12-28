namespace StudioManagement.Models;

// Üyenin kimliğini, adını ve varsayılan aylık aidat tutarını, telefonunu ve üyelik başlangıcını taşır.
public record Member(
    int Id,
    string Name,
    decimal MonthlyFee,
    string? Phone = null,
    DateOnly? JoinedOn = null);
