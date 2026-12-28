using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Programı listeler; oturum ve oturuma katılım isteklerini ilgili servise iletir.
[ApiController]
[Route("api/sessions")]
public class SessionsController(SessionService service, SessionMemberService members) : ControllerBase
{
    [HttpGet("getTodaySessions")]
    public ActionResult<IReadOnlyList<TodaySessionDto>> GetToday()
    {
        return Ok(service.GetToday());
    }

    [HttpGet("getSessions")]
    public ActionResult<IReadOnlyList<SessionDto>> GetSessions([FromQuery] DateOnly? date, [FromQuery] int? roomId,
        [FromQuery] DateOnly? endDate)
    {
        return Ok(service.GetSessions(date, roomId, endDate));
    }

    [HttpGet("getSessionById/{id:int}")]
    public ActionResult<SessionDto> GetById(int id)
    {
        return Ok(service.GetById(id));
    }

    [HttpPost("createSession")]
    public ActionResult<SessionDto> Create(SessionRequest request)
    {
        var session = service.Create(request);
        // 201 yanıtının Location başlığı, yeni oturumun okunabileceği adresi gösterir.
        return CreatedAtAction(nameof(GetById), new { id = session.Id }, session);
    }

    [HttpPut("updateSession/{id:int}")]
    public ActionResult<SessionDto> Update(int id, SessionRequest request)
    {
        return Ok(service.Update(id, request));
    }

    [HttpDelete("deleteSession/{id:int}")]
    public IActionResult Delete(int id)
    {
        service.Delete(id);
        return NoContent();
    }

    [HttpPost("copyWeek")]
    [ProducesResponseType<CopyWeekDto>(StatusCodes.Status200OK)]
    public ActionResult<CopyWeekDto> CopyWeek(CopyWeekRequest request)
    {
        return Ok(service.CopyWeek(request));
    }

    [HttpGet("getSessionMembers/{id:int}")]
    public ActionResult<SessionMembersDto> GetMembers(int id)
    {
        return Ok(members.GetMembers(id));
    }

    [HttpPost("addSessionMember/{id:int}")]
    public ActionResult<SessionMembersDto> AddMember(int id, SessionMemberRequest request)
    {
        return CreatedAtAction(nameof(GetMembers), new { id }, members.AddMember(id, request));
    }

    [HttpPut("updateAttendance/{id:int}/{memberId:int}")]
    public ActionResult<SessionMembersDto> UpdateAttendance(int id, int memberId, AttendanceRequest request)
    {
        return Ok(members.UpdateAttendance(id, memberId, request));
    }

    [HttpDelete("removeSessionMember/{id:int}/{memberId:int}")]
    public IActionResult RemoveMember(int id, int memberId)
    {
        members.RemoveMember(id, memberId);
        return NoContent();
    }
}
