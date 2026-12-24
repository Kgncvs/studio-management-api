using System.ComponentModel.DataAnnotations;

namespace StudioManagement.DTOs;

// Salon, eğitmen ve ders türü işlemlerinde API’nin aldığı ve gönderdiği alanları tanımlar.
public record LookupDto(int Id, string Name);
public record RoomDto(int Id, string Name, int Capacity);
public record TrainerFeeDto(int TrainerId, decimal HourlyFee, string Currency);

public class RoomRequest
{
    [Required(ErrorMessage = "Salon adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Salon adı en fazla 100 karakter olmalıdır.")]
    public string Name { get; set; } = "";
    [Required(ErrorMessage = "Kapasite zorunludur.")]
    [Range(1, 200, ErrorMessage = "Kapasite 1 ile 200 arasında olmalıdır.")]
    public int? Capacity { get; set; }
}

public class CreateTrainerRequest
{
    [Required(ErrorMessage = "Eğitmen adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Eğitmen adı en fazla 100 karakter olmalıdır.")]
    public string Name { get; set; } = "";
    [Required(ErrorMessage = "Saatlik ücret zorunludur.")]
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Ücret 0 ile 1000000 arasında olmalıdır.")]
    public decimal? HourlyFee { get; set; }
}

// Ücret ayrı ekranda değiştiği için güncellemede yalnızca ad gönderilir.
public class UpdateTrainerRequest
{
    [Required(ErrorMessage = "Eğitmen adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Eğitmen adı en fazla 100 karakter olmalıdır.")]
    public string Name { get; set; } = "";
}

public class TrainerFeeRequest
{
    [Required(ErrorMessage = "Saatlik ücret zorunludur.")]
    [Range(typeof(decimal), "0", "1000000", ErrorMessage = "Ücret 0 ile 1000000 arasında olmalıdır.")]
    public decimal? HourlyFee { get; set; }
}

public class LessonTypeRequest
{
    [Required(ErrorMessage = "Ders türü adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Ders türü adı en fazla 100 karakter olmalıdır.")]
    public string Name { get; set; } = "";
}
