using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Eğitmen kayıtları ve saatlik ücret isteklerini TrainerService’e iletir.
[ApiController]
[Route("api/trainers")]
public class TrainersController(TrainerService service) : ControllerBase
{
    [HttpGet("getTrainers")]
    public ActionResult<IReadOnlyList<LookupDto>> GetTrainers()
    {
        return Ok(service.GetTrainers());
    }

    [HttpGet("getTrainerFee/{id:int}")]
    public ActionResult<TrainerFeeDto> GetFee(int id)
    {
        return Ok(service.GetTrainerFee(id));
    }

    [HttpPut("updateTrainerFee/{id:int}")]
    public ActionResult<TrainerFeeDto> UpdateFee(int id, TrainerFeeRequest request)
    {
        return Ok(service.UpdateTrainerFee(id, request));
    }

    [HttpGet("getTrainerById/{id:int}")]
    public ActionResult<LookupDto> GetById(int id)
    {
        return Ok(service.GetById(id));
    }

    [HttpPost("createTrainer")]
    public ActionResult<LookupDto> Create(CreateTrainerRequest request)
    {
        var trainer = service.Create(request);
        return CreatedAtAction(nameof(GetById), new { id = trainer.Id }, trainer);
    }

    [HttpPut("updateTrainer/{id:int}")]
    public ActionResult<LookupDto> Update(int id, UpdateTrainerRequest request)
    {
        return Ok(service.Update(id, request));
    }

    [HttpDelete("deleteTrainer/{id:int}")]
    public IActionResult Delete(int id)
    {
        service.DeleteTrainer(id);
        return NoContent();
    }
}
