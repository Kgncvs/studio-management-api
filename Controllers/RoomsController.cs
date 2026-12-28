using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Salon listeleme, ekleme, güncelleme ve silme isteklerini RoomService’e iletir.
[ApiController]
[Route("api/rooms")]
public class RoomsController(RoomService service) : ControllerBase
{
    [HttpGet("getRooms")]
    public ActionResult<IReadOnlyList<RoomDto>> GetRooms()
    {
        return Ok(service.GetRooms());
    }

    [HttpGet("getRoomById/{id:int}")]
    public ActionResult<RoomDto> GetById(int id)
    {
        return Ok(service.GetById(id));
    }

    [HttpPost("createRoom")]
    public ActionResult<RoomDto> Create(RoomRequest request)
    {
        var room = service.Create(request);
        return CreatedAtAction(nameof(GetById), new { id = room.Id }, room);
    }

    [HttpPut("updateRoom/{id:int}")]
    public ActionResult<RoomDto> Update(int id, RoomRequest request)
    {
        return Ok(service.Update(id, request));
    }

    [HttpDelete("deleteRoom/{id:int}")]
    public IActionResult Delete(int id)
    {
        service.DeleteRoom(id);
        return NoContent();
    }
}
