using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Üye, ders kaydı ve aidat isteklerini ilgili servislere yönlendirir.
[ApiController]
[Route("api/members")]
public class MembersController(
    MemberService members,
    MemberSummaryService summaries,
    MemberLessonService lessons,
    MembershipFeeService fees) : ControllerBase
{
    [HttpGet("getMembers")]
    public ActionResult<IReadOnlyList<MemberDto>> GetMembers()
    {
        // Listeyi MemberService'ten alıp 200 OK ile arayüze döndürür.
        return Ok(members.GetMembers());
    }

    [HttpGet("getMemberById/{id:int}")]
    public ActionResult<MemberDto> GetById(int id)
    {
        return Ok(members.GetById(id));
    }

    [HttpGet("getMemberSummary/{id:int}")]
    public ActionResult<MemberSummaryDto> GetSummary(int id)
    {
        return Ok(summaries.GetSummary(id));
    }

    [HttpPost("createMember")]
    public ActionResult<MemberDto> Create(MemberRequest request)
    {
        var member = members.Create(request);
        return CreatedAtAction(nameof(GetById), new { id = member.Id }, member);
    }

    [HttpPut("updateMember/{id:int}")]
    public ActionResult<MemberDto> Update(int id, MemberRequest request)
    {
        return Ok(members.Update(id, request));
    }

    [HttpDelete("deleteMember/{id:int}")]
    public IActionResult Delete(int id)
    {
        // Silme başarılıysa gövdesiz 204 döner; engeller MemberService'te kontrol edilir.
        members.DeleteMember(id);
        return NoContent();
    }

    [HttpGet("getMemberLessons/{id:int}")]
    public ActionResult<MemberLessonsDto> GetLessons(int id)
    {
        return Ok(lessons.GetLessons(id));
    }

    [HttpPut("updateMemberLessons/{id:int}")]
    public ActionResult<MemberLessonsDto> UpdateLessons(int id, MemberLessonsRequest request)
    {
        return Ok(lessons.UpdateLessons(id, request));
    }

    [HttpGet("getMemberMonthlyFee/{id:int}")]
    public ActionResult<MonthlyFeeDto> GetMonthlyFee(int id)
    {
        return Ok(fees.GetMonthlyFee(id));
    }

    [HttpPut("updateMemberMonthlyFee/{id:int}")]
    public ActionResult<MonthlyFeeDto> UpdateMonthlyFee(int id, MonthlyFeeRequest request)
    {
        return Ok(fees.UpdateMonthlyFee(id, request));
    }

    [HttpGet("getDues")]
    public ActionResult<IReadOnlyList<DueListItemDto>> GetDues([FromQuery] string? period, [FromQuery] bool? isPaid)
    {
        return Ok(fees.GetDues(period, isPaid));
    }

    [HttpPost("createMemberDue/{id:int}")]
    public ActionResult<MembershipDueDto> CreateDue(int id, CreateMemberDueRequest request)
    {
        var due = fees.CreateDue(id, request);
        return CreatedAtAction(nameof(GetDue), new { id, period = due.Period }, due);
    }

    [HttpPost("createPeriodDues")]
    [ProducesResponseType<PeriodDuesDto>(StatusCodes.Status200OK)]
    public ActionResult<PeriodDuesDto> CreatePeriodDues(PeriodDuesRequest request)
    {
        return Ok(fees.CreatePeriodDues(request));
    }

    [HttpGet("getMemberDue/{id:int}/{period}")]
    public ActionResult<MembershipDueDto> GetDue(int id, string period)
    {
        return Ok(fees.GetDue(id, period));
    }

    [HttpPut("updateMemberDue/{id:int}/{period}")]
    public ActionResult<MembershipDueDto> UpdateDue(int id, string period, MembershipDueRequest request)
    {
        return Ok(fees.UpdateDue(id, period, request));
    }

    [HttpDelete("deleteMemberDue/{id:int}/{period}")]
    public IActionResult DeleteDue(int id, string period)
    {
        fees.DeleteDue(id, period);
        return NoContent();
    }
}
