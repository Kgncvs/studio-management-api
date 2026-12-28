using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace StudioManagement.Controllers;

// Swagger'da her işlemin gerçekten döndürebildiği HTTP kodlarını gösterir; API'nin davranışını değiştirmez.
public class SwaggerResponseFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var responses = operation.Responses ??= new OpenApiResponses();
        var method = context.ApiDescription.HttpMethod;
        // Swashbuckle başarılı yanıtı hep 200 sayar; ekleme 201, silme gövdesiz 204 döndürür.
        // Toplu işlemler tek kayıt oluşturmaz; ProducesResponseType ile 200 döndürdüklerini kendileri belirtir.
        var hasOwnStatus = context.MethodInfo.GetCustomAttributes<ProducesResponseTypeAttribute>().Any();
        if (method == "POST" && !hasOwnStatus && responses.Remove("200", out var created))
            responses["201"] = new OpenApiResponse { Description = "Kayıt oluşturuldu.", Content = created.Content };
        if (method == "DELETE")
        {
            responses.Remove("200");
            responses["204"] = new OpenApiResponse { Description = "Kayıt silindi; yanıt gövdesi yoktur." };
        }

        if (context.ApiDescription.ParameterDescriptions.Count > 0) Add("400", "Giriş geçersiz.");
        if (context.ApiDescription.RelativePath?.Contains('{') == true
            || context.ApiDescription.ParameterDescriptions.Any(x => x.Name == "roomId")) Add("404", "Kayıt bulunamadı.");
        if (method != "GET") Add("409", "İşlem mevcut kayıtlarla çakışıyor.");
        Add("503", "Veritabanına ulaşılamıyor.");

        void Add(string status, string description) => responses[status] = new OpenApiResponse { Description = description };
    }
}
