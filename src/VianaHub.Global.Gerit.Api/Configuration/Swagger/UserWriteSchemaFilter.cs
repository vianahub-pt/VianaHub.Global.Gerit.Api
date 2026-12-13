using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using VianaHub.Global.Gerit.Application.Dtos.Request.Identity.User;

namespace VianaHub.Global.Gerit.Api.Configuration.Swagger;

internal sealed class UserWriteSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type == typeof(CreateUserRequest) || context.Type == typeof(UpdateUserRequest))
            schema.Properties.Remove("isActive");
    }
}
