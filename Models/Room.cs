namespace StudioManagement.Models;

// Oturumların bağlandığı salonun kimliğini, adını ve kaç kişilik olduğunu taşır.
public record Room(
    int Id,
    string Name,
    int Capacity);
