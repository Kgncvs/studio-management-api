namespace StudioManagement.Models;

// Üyenin belirli bir aya ait ödeme tutarını, durumunu ve ödendiği günü temsil eder.
// PaidOn yalnızca ödenmiş kayıtta doludur.
public record MembershipDue(
    int MemberId,
    string Period,
    decimal Amount,
    bool IsPaid,
    DateOnly? PaidOn);
