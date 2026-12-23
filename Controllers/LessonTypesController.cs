using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Ders türü listeleme, ekleme, güncelleme ve silme isteklerini servise iletir.
[ApiController]
[Route("api/lesson-types")]
public class LessonTypesController(LessonTypeService service) : ControllerBase
{
    [HttpGet("getLessonTypes")]
    public ActionResult<IReadOnlyList<LookupDto>> GetLessonTypes()
    {
        return Ok(service.GetLessonTypes());
    }

    [HttpGet("getLessonTypeById/{id:int}")]
    public ActionResult<LookupDto> GetById(int id)
    {
        return Ok(service.GetById(id));
    }

    [HttpPost("createLessonType")]
    public ActionResult<LookupDto> Create(LessonTypeRequest request)
    {
        var lessonType = service.Create(request);
        return CreatedAtAction(nameof(GetById), new { id = lessonType.Id }, lessonType);
    }

    [HttpPut("updateLessonType/{id:int}")]
    public ActionResult<LookupDto> Update(int id, LessonTypeRequest request)
    {
        return Ok(service.Update(id, request));
    }

    [HttpDelete("deleteLessonType/{id:int}")]
    public IActionResult Delete(int id)
    {
        service.DeleteLessonType(id);
        return NoContent();
    }
}
