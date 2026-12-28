using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Raporlar ekranının tahsilat, doluluk ve eğitmen kazancı isteklerini ReportService’e iletir.
[ApiController]
[Route("api/reports")]
public class ReportsController(ReportService service) : ControllerBase
{
    [HttpGet("getCollectionReport")]
    public ActionResult<CollectionReportDto> GetCollectionReport([FromQuery] DateOnly? date)
    {
        return Ok(service.GetCollectionReport(date));
    }

    [HttpGet("getOccupancyReport")]
    public ActionResult<OccupancyReportDto> GetOccupancyReport([FromQuery] DateOnly? date, [FromQuery] DateOnly? endDate)
    {
        return Ok(service.GetOccupancyReport(date, endDate));
    }

    [HttpGet("getTrainerEarnings")]
    public ActionResult<TrainerEarningsDto> GetTrainerEarnings([FromQuery] string? period)
    {
        return Ok(service.GetTrainerEarnings(period));
    }
}
