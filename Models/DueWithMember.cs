namespace StudioManagement.Models;

// Aidat listesi satırı: aidat kaydını üyenin adıyla birlikte taşır.
public record DueWithMember(
    int MemberId,
    string MemberName,
    string Period,
    decimal Amount,
    bool IsPaid,
    DateOnly? PaidOn);
