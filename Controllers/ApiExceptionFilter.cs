using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Npgsql;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Geçersiz giriş, bulunamayan kayıt, çakışma ve veritabanı hatasını farklı HTTP durumlarıyla döndürür.
public class ApiExceptionFilter(ILogger<ApiExceptionFilter> logger) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var status = context.Exception switch
        {
            ValidationException => StatusCodes.Status400BadRequest,
            KeyNotFoundException => StatusCodes.Status404NotFound,
            ConflictException => StatusCodes.Status409Conflict,
            // Servis kontrolünden sonra araya başka bir istek girerse FK (23503) veya benzersizlik (23505)
            // kuralı veriyi korur. PostgresException da bir NpgsqlException olduğu için önce kontrol edilir.
            PostgresException { SqlState: "23503" or "23505" } => StatusCodes.Status409Conflict,
            NpgsqlException => StatusCodes.Status503ServiceUnavailable,
            _ => 0
        };
        // Tanınmayan hataları burada değiştirmeyiz; ASP.NET Core kendi hata akışını işletir.
        if (status == 0) return;
        // İstemci genel mesaj görür; gerçek neden (yetki, bağlantı, eksik tablo) API terminaline yazılır.
        if (status == StatusCodes.Status503ServiceUnavailable)
            logger.LogError(context.Exception, "Veritabanı isteği başarısız. SqlState: {SqlState}", (context.Exception as PostgresException)?.SqlState ?? "yok");
        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = status,
            Title = status switch { 400 => "Giriş geçersiz.", 404 => "Kayıt bulunamadı.", 409 => "İşlem mevcut kayıtlarla çakışıyor.", _ => "Veritabanı işlemi tamamlanamadı." },
            // SQL ayrıntısı istemciye gönderilmez; veritabanı hatalarında genel mesaj kullanılır.
            Detail = context.Exception switch
            {
                PostgresException { SqlState: "23503" } => "Kayıt başka kayıtlarla bağlantılı veya bağlı kayıt az önce silindi. Sayfayı yenileyip tekrar deneyin.",
                PostgresException { ConstraintName: "sessions_room_slot_idx" } => "Bu salonda aynı tarih ve saatte başka bir oturum var. Saati veya salonu değiştirin.",
                PostgresException { ConstraintName: "sessions_trainer_slot_idx" } => "Bu eğitmenin aynı tarih ve saatte başka bir oturumu var. Saati veya eğitmeni değiştirin.",
                PostgresException { SqlState: "23505" } => "Aynı kayıt zaten var. Sayfayı yenileyip tekrar deneyin.",
                NpgsqlException => "Backend veritabanı bağlantısını ve şemasını kontrol edin.",
                _ => context.Exception.Message
            }
        }) { StatusCode = status };
        context.ExceptionHandled = true;
    }
}
