// NOTE: Microsoft.OpenApi v2 (pulled in by Swashbuckle.AspNetCore 10.3.1) moved every model type
// out of Microsoft.OpenApi.Models and into Microsoft.OpenApi. WarehouseSystem's
// "using Microsoft.OpenApi.Models;" no longer resolves.
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// Swagger
builder.Services.AddEndpointsApiExplorer();

#region "Swagger API"

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "API's", Version = "v1" });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Authorization header using the Bearer scheme",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
    });

    // Microsoft.OpenApi v2: OpenApiSecurityScheme no longer carries a Reference property, and
    // OpenApiSecurityRequirement is keyed by OpenApiSecuritySchemeReference rather than by the
    // scheme itself. This replaces WarehouseSystem's
    //   new OpenApiSecurityScheme { Reference = new OpenApiReference { Id = "Bearer", Type = ReferenceType.SecurityScheme } }
    // Swashbuckle 10.x takes a factory here so the reference can be bound to the host document.
    c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        { new OpenApiSecuritySchemeReference("Bearer", document), new List<string>() }
    });
});
#endregion

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "My API V1");
    c.RoutePrefix = "swagger";
});

app.UseAuthorization();

app.MapControllers();

app.Run();
