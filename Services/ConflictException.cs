namespace StudioManagement.Services;

// İstek doğru biçimde olsa da mevcut kayıtlarla çakıştığında fırlatılır; HTTP 409 olur.
public class ConflictException(string message) : Exception(message);
