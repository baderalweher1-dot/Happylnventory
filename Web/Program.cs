// NOTE: Microsoft.OpenApi v2 (pulled in by Swashbuckle.AspNetCore 10.3.1) moved every model type
// out of Microsoft.OpenApi.Models and into Microsoft.OpenApi. WarehouseSystem's
// "using Microsoft.OpenApi.Models;" no longer resolves.
using Domain.Interface;
using Domain.Repositories;
using Domain.Service;
using Entity.Context;
using Entity.Repositories;
using Entity.SeedData;
using Entity.WorkContext;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Serilog;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
var Configuration = builder.Configuration;


Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.SQLite(
        sqliteDbPath: Environment.CurrentDirectory + @"/Logs.db", // or path to your DB file
        tableName: "Logs"
    ).CreateLogger();


builder.Host.UseSerilog();

// Add services to the container.
builder.Services.AddControllers();

Log.Logger.Error("Test");

// Configure DbContext
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        x => x.MigrationsAssembly("Web")
    ));


#region "Authentication"
//JWT API authentication service
var key = Encoding.ASCII.GetBytes(Configuration.GetSection("AppSettings:Token").Value);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidateIssuer = false,
            ValidateAudience = false,
            SaveSigninToken = true,
            ValidateLifetime = true,
        };
    });
#endregion

// Dependency Injection
builder.Services.AddScoped<SessionProvider>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IWarehouseService, WarehouseService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IItemService, ItemsService>();
builder.Services.AddScoped<ILogsService, LogsService>();

builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));


#region "CORS"
builder.Services.AddCors(options =>
{
    options.AddPolicy("CorsPolicy-public",
        builder => builder.SetIsOriginAllowed(origin => true)  //WithOrigins and define a specific origin to be allowed (e.g. https://mydomain.com)
            .AllowAnyMethod()
            .AllowAnyHeader()
    .AllowCredentials()
    .Build());
});
#endregion

// Swagger
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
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

builder.Services.AddSpaStaticFiles(configuration =>
{
    configuration.RootPath = "client/dist/client/browser";
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
    app.MapOpenApi();
}

// Apply pending migrations, then run seeders
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        // Bring the schema up to date before anything queries it. This runs on the
        // AppDbContext registered above, so it reuses the existing DefaultConnection
        // and the "Web" migrations assembly -- no second context or connection.
        // Migrate() is used rather than EnsureCreated() so the __EFMigrationsHistory
        // table stays authoritative and future migrations keep working. It is a no-op
        // when the database is already up to date, and on a freshly cloned repository
        // it creates every table (Roles included) before the seeders below run.
        dbContext.Database.Migrate();

        if (!dbContext.Roles.Any())
            SeedRole.Seed(dbContext);

        if (!dbContext.Users.Any())
            SeedUser.Seed(dbContext);

        if (!dbContext.Countries.Any())
            SeedCountries.Seed(dbContext);

        if (!dbContext.Warehouses.Any())
            SeedWarehouse.Seed(dbContext);

        if (!dbContext.WarehouseItems.Any())
            SeedItems.Seed(dbContext);

        // Runs unconditionally: the bulk seeders above only fire on an empty table,
        // so this is what guarantees the default admin exists (or is restored) when
        // other users are already present.
        SeedUser.EnsureDefaultAdmin(dbContext);
    }
    catch (Exception ex)
    {
        // WarehouseSystem's message here was already corrupted to literal '?' characters in the
        // source file, so it could not be carried over verbatim.
        Console.WriteLine($"An error occurred while migrating or seeding the database: {ex.Message}");
        throw;
    }
}


// Configure middleware
app.UseHttpsRedirection();

app.UseStaticFiles();
app.UseDefaultFiles();
app.UseSpaStaticFiles();

app.UseCors("CorsPolicy-public");  //apply to every request


app.UseRouting();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "My API V1");
    c.RoutePrefix = "swagger";
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();



app.UseSpa(spa =>
{
    spa.Options.SourcePath = "client/dist/client/browser";

    //if (app.Environment.IsDevelopment())
    //{
    //    spa.UseProxyToSpaDevelopmentServer("http://localhost:4200");
    //}
});

app.Run();
