using System.Globalization;

namespace StudioManagement.Services;

// Ad karşılaştırma ve sıralamada Türkçe kuralları kullanır (I-ı, İ-i, ç-ş-ğ sırası).
public static class TurkishText
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("tr-TR");

    // Sıralama serviste yapılır; böylece veritabanının dil ayarı sonucu değiştirmez.
    public static readonly StringComparer NameOrder = StringComparer.Create(Culture, ignoreCase: true);

    // "JIU JITSU" Türkçe kuralla "jıu jıtsu" olur; bu yüzden dilden bağımsız eşitlik de aynı ad sayılır.
    public static bool SameName(string first, string second) =>
        first.ToLower(Culture) == second.ToLower(Culture)
        || string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
}
