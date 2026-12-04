using Microsoft.OpenApi.Models;
using Library.Security;
using System.Text.Json.Serialization;
using Asp.Versioning;
using Loan.Data;
using Loan.Messaging;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLibraryAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddDirectFrontendCors();

// Add services to the container.

var connectionString = builder.Configuration.GetConnectionString("LoanWrite")
    ?? throw new InvalidOperationException("Loan MySQL connection string is missing");

builder.Services.AddDbContext<LoanDbContext>(options => options.UseMySql(
    connectionString,
    new MySqlServerVersion(new Version(8, 4, 0))));

builder.Services.Configure<RabbitMqOptions>(
    builder.Configuration.GetSection("RabbitMq"));
builder.Services.AddSingleton<IRabbitMqPublisher, RabbitMqPublisher>();
builder.Services.Configure<Loan.Models.LoanOptions>(
    builder.Configuration.GetSection("Loan"));
builder.Services.AddHostedService<CatalogItemConsumer>();
builder.Services.AddHostedService<OverdueLoanWorker>();

// Statuses are sent and shown as text ("Available"), like in Loan's events
// and Reservation's API. Requests may still send the old numbers.
builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// URL-segment versioning (/api/v1/...)
builder.Services
    .AddApiVersioning(options =>
    {
        options.DefaultApiVersion = new ApiVersion(1, 0);
        options.AssumeDefaultVersionWhenUnspecified = true;
        options.ReportApiVersions = true;
        options.ApiVersionReader = new UrlSegmentApiVersionReader();
    })
    .AddMvc()
    .AddApiExplorer(options =>
    {
        // Swagger shows /api/v1/... instead of /api/v{version}/...
        options.GroupNameFormat = "'v'VVV";
        options.SubstituteApiVersionInUrl = true;
    });

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    // Use the XML comments (summaries and <example> values) in Swagger.
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "Loan.xml"));
    // Lets enum properties (e.g. status) carry their own description and example.
    options.UseAllOfToExtendReferenceSchemas();
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste a Keycloak access token."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference
            {
                Type = ReferenceType.SecurityScheme,
                Id = "Bearer"
            }
        }] = Array.Empty<string>()
    });
});

var app = builder.Build();

app.UseHttpsRedirection();
app.UseRouting();
if (app.Environment.IsDevelopment() &&
    app.Configuration.GetValue<bool>("Frontend:EnableDirectCors"))
    app.UseCors("DirectFrontend");
app.UseAuthentication();
app.UseAuthorization();


// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

//health check endpoint
app.MapGet("/health", () =>
    Results.Ok(new { status = "ok", service = "loan" }));



app.MapControllers();

app.Run();
