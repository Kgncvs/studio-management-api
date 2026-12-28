using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;

namespace StudioManagement.Services;

// Farklı servislerin aynı para, ad ve dönem doğrulama kurallarını kullanmasını sağlar.
public static class InputRules
{
    public static decimal Money(decimal? value, string field)
    {
        // Geçersiz tutar yuvarlanıp kaydedilmez; iki basamağı aşarsa istek reddedilir.
        if (value is null || value < 0 || value > 1000000 || decimal.Round(value.Value, 2) != value)
            throw new ValidationException($"{field} 0-1000000 arasında, en fazla iki ondalık basamaklı olmalıdır.");
        return value.Value;
    }

    public static string Name(string? value, string field, int minLength = 1)
    {
        var trimmed = value?.Trim() ?? "";
        // En az sınırı, PostgreSQL gibi gerçek karakterleri sayar; emoji iki karakter sayılmaz.
        if (trimmed.EnumerateRunes().Count() < minLength || trimmed.Length > 100)
            throw new ValidationException($"{field} boş olamaz; {minLength}-100 karakter olmalıdır.");
        // PostgreSQL metinde \0 karakterini saklayamaz; satır sonu gibi görünmez karakterler de ada ait değildir.
        if (trimmed.Any(char.IsControl))
            throw new ValidationException($"{field} geçersiz karakter içeriyor.");
        return trimmed;
    }

    // Telefon isteğe bağlıdır. Boşluk, tire ve parantez atılır; böylece aynı numara hep aynı biçimde saklanır.
    public static string? Phone(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var phone = string.Concat(value.Where(x => x is not (' ' or '-' or '(' or ')')));
        // 0 ile başlayan 11 hane veya + ile başlayan yurt dışı biçimi.
        if (!Regex.IsMatch(phone, @"\A(0[0-9]{10}|\+[0-9]{8,15})\z"))
            throw new ValidationException("Telefon 0 ile başlayan 11 haneli bir numara olmalıdır; örnek: 0500 123 45 67.");
        return phone;
    }

    // Haftanın pazartesisini bulur; takvimin ilk ve son haftası taşacağı için reddedilir.
    public static DateOnly WeekStart(DateOnly day)
    {
        // DayOfWeek pazar gününü 0 sayar; +6 ve %7 ile haftanın ilk günü pazartesi olur.
        var offset = ((int)day.DayOfWeek + 6) % 7;
        if (day.DayNumber <= offset || day.DayNumber - offset + 6 > DateOnly.MaxValue.DayNumber)
            throw new ValidationException("Tarih desteklenen aralığın dışında.");
        return day.AddDays(-offset);
    }

    public static void Period(string? period)
    {
        if (period?.Length != 7 || !DateOnly.TryParseExact(period + "-01", "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new ValidationException("Dönem yyyy-MM biçiminde olmalıdır; örnek: 2026-12.");
    }
}
