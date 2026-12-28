namespace StudioManagement.Models;

// Üyenin kayıtlı olduğu oturum ve o oturumdaki kayıt sırası (ilk kayıt 1).
public record MemberSession(Session Session, int Position);
