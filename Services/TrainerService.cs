using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Eğitmenleri ve saatlik ücretlerini yönetir; oturumu olan eğitmenin silinmesini engeller.
// İki kişi aynı adı taşıyabildiği için eğitmende ad tekrarı serbesttir.
public class TrainerService(IStudioRepository repository)
{
    public IReadOnlyList<LookupDto> GetTrainers() => repository.GetTrainers().Select(ToDto).ToArray();
    public LookupDto GetById(int id) => ToDto(GetRequiredTrainer(id));

    public LookupDto Create(CreateTrainerRequest request)
    {
        var name = InputRules.Name(request.Name, "Eğitmen adı");
        var amount = InputRules.Money(request.HourlyFee, "Saatlik ücret");
        return ToDto(repository.AddTrainer(name, amount));
    }

    public LookupDto Update(int id, UpdateTrainerRequest request)
    {
        GetRequiredTrainer(id);
        repository.UpdateTrainerName(id, InputRules.Name(request.Name, "Eğitmen adı"));
        return GetById(id);
    }

    public void DeleteTrainer(int id)
    {
        GetRequiredTrainer(id);
        var sessionCount = repository.CountSessionsByTrainer(id);
        if (sessionCount > 0)
            throw new ConflictException($"Bu eğitmene bağlı {sessionCount} oturum var. Önce oturumlara başka bir eğitmen atayın veya oturumları silin.");
        repository.DeleteTrainer(id);
    }

    public TrainerFeeDto GetTrainerFee(int id)
    {
        var trainer = GetRequiredTrainer(id);
        return new TrainerFeeDto(trainer.Id, trainer.HourlyFee, "TRY");
    }

    public TrainerFeeDto UpdateTrainerFee(int id, TrainerFeeRequest request)
    {
        GetRequiredTrainer(id);
        repository.UpdateTrainerFee(id, InputRules.Money(request.HourlyFee, "Saatlik ücret"));
        return GetTrainerFee(id);
    }

    private Trainer GetRequiredTrainer(int id) => repository.GetTrainer(id) ?? throw new KeyNotFoundException("Eğitmen bulunamadı.");
    private static LookupDto ToDto(Trainer trainer) => new(trainer.Id, trainer.Name);
}
