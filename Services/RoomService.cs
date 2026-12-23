using System.ComponentModel.DataAnnotations;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Salonları yönetir; ad tekrarını ve oturumu olan salonun silinmesini engeller.
public class RoomService(IStudioRepository repository)
{
    public IReadOnlyList<RoomDto> GetRooms() => repository.GetRooms().Select(ToDto).ToArray();
    public RoomDto GetById(int id) => ToDto(GetRequiredRoom(id));
    public RoomDto Create(RoomRequest request) => ToDto(repository.AddRoom(ValidateAndMap(0, request)));

    public RoomDto Update(int id, RoomRequest request)
    {
        GetRequiredRoom(id);
        var room = ValidateAndMap(id, request);
        repository.UpdateRoom(room);
        return ToDto(room);
    }

    public void DeleteRoom(int id)
    {
        GetRequiredRoom(id);
        var sessionCount = repository.CountSessionsByRoom(id);
        if (sessionCount > 0)
            throw new ConflictException($"Bu salona bağlı {sessionCount} oturum var. Önce oturumları başka bir salona taşıyın veya silin.");
        repository.DeleteRoom(id);
    }

    private Room GetRequiredRoom(int id) => repository.GetRoom(id) ?? throw new KeyNotFoundException("Salon bulunamadı.");
    private static RoomDto ToDto(Room room) => new(room.Id, room.Name, room.Capacity);

    private Room ValidateAndMap(int id, RoomRequest request)
    {
        var name = InputRules.Name(request.Name, "Salon adı");
        if (request.Capacity is null or < 1 or > 200)
            throw new ValidationException("Kapasite 1 ile 200 arasında olmalıdır.");
        // Salon kendi adını koruyarak güncellenebilir; bu yüzden kendi kimliği hariç tutulur.
        if (repository.GetRooms().Any(x => x.Id != id && TurkishText.SameName(x.Name, name)))
            throw new ConflictException("Bu adda bir salon zaten var.");
        return new Room(id, name, request.Capacity.Value);
    }
}
