using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Ders türlerini yönetir; ad tekrarını ve kullanılan türün silinmesini engeller.
public class LessonTypeService(IStudioRepository repository)
{
    public IReadOnlyList<LookupDto> GetLessonTypes() => repository.GetLessonTypes().Select(ToDto).ToArray();
    public LookupDto GetById(int id) => ToDto(GetRequiredLessonType(id));
    public LookupDto Create(LessonTypeRequest request) => ToDto(repository.AddLessonType(ValidateName(0, request.Name)));

    public LookupDto Update(int id, LessonTypeRequest request)
    {
        GetRequiredLessonType(id);
        repository.UpdateLessonTypeName(id, ValidateName(id, request.Name));
        return GetById(id);
    }

    public void DeleteLessonType(int id)
    {
        GetRequiredLessonType(id);
        var sessionCount = repository.CountSessionsByLessonType(id);
        var memberCount = repository.CountEnrollmentsByLessonType(id);
        if (sessionCount > 0 || memberCount > 0)
            throw new ConflictException($"Bu ders türüne bağlı {sessionCount} oturum ve {memberCount} üye kaydı var. Önce bu kayıtları değiştirin veya silin.");
        repository.DeleteLessonType(id);
    }

    private LessonType GetRequiredLessonType(int id) => repository.GetLessonType(id) ?? throw new KeyNotFoundException("Ders türü bulunamadı.");
    private static LookupDto ToDto(LessonType lessonType) => new(lessonType.Id, lessonType.Name);

    private string ValidateName(int id, string? value)
    {
        var name = InputRules.Name(value, "Ders türü adı");
        if (repository.GetLessonTypes().Any(x => x.Id != id && TurkishText.SameName(x.Name, name)))
            throw new ConflictException("Bu adda bir ders türü zaten var.");
        return name;
    }
}
