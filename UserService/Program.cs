using Library.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using UserService.Data;
using UserService.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLibraryAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddDirectFrontendCors();

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddScoped<UserService.Services.UserService>();
builder.Services.AddSingleton<RabbitMqPublisher>();
builder.Services.AddHostedService<UserOutboxWorker>();
builder.Services.AddHttpClient<UserService.Services.KeycloakUserClient>(client =>
    client.Timeout = TimeSpan.FromSeconds(10));

// Database connection 
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");

builder.Services.AddDbContext<UserDbContext>(options =>
    options.UseMySql(
        connectionString,
        new MySqlServerVersion(new Version(8, 4, 0))
    )
);

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
// Configure OpenAPI to support OAuth 2.0 login through Keycloak.
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer(
        (document, context, cancellationToken) =>
        {
            // Get the public Keycloak realm URL.
            var authority = builder.Configuration[
                "Keycloak:Authority"
            ] ?? throw new InvalidOperationException(
                "Keycloak Authority is missing.");

            // Register Keycloak as an OAuth 2.0 security scheme.
            document.Components ??= new OpenApiComponents();

            document.Components.SecuritySchemes =
                new Dictionary<string, IOpenApiSecurityScheme>
                {
                    ["Keycloak"] = new OpenApiSecurityScheme
                    {
                        Type = SecuritySchemeType.OAuth2,

                        Flows = new OpenApiOAuthFlows
                        {
                            AuthorizationCode = new OpenApiOAuthFlow
                            {
                                // Keycloak login endpoint.
                                AuthorizationUrl = new Uri(
                                    $"{authority}/protocol/openid-connect/auth"
                                ),

                                // Keycloak token endpoint.
                                TokenUrl = new Uri(
                                    $"{authority}/protocol/openid-connect/token"
                                ),

                                // OAuth/OpenID Connect scopes.
                                Scopes = new Dictionary<string, string>
                                {
                                    ["openid"] = "OpenID Connect",
                                    ["profile"] = "User profile",
                                    ["email"] = "User email"
                                }
                            }
                        }
                    }
                };

            // Tell Swagger which security scheme to use.
            foreach (var path in document.Paths.Values)
            {
                foreach (var operation in path.Operations.Values)
                {
                    operation.Security ??=
                        new List<OpenApiSecurityRequirement>();

                    operation.Security.Add(
                        new OpenApiSecurityRequirement
                        {
                            [new OpenApiSecuritySchemeReference(
                                "Keycloak", document)] =
                                new List<string>()
                        });
                }
            }

            return Task.CompletedTask;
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


if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();

    var db = scope.ServiceProvider
        .GetRequiredService<UserDbContext>();

    await db.Database.MigrateAsync();
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // Enable Swagger UI
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "UserService API");

        // Configure Swagger to use the Keycloak OAuth client.
        options.OAuthClientId("library-userservice");

        // Display the application name in the OAuth login dialog.
        options.OAuthAppName("Library UserService");

        // Use Authorization Code Flow with PKCE (S256).
        // This allows secure login without a client secret.
        options.OAuthUsePkce();

        // Request OpenID Connect scopes.
        options.OAuthScopes("openid", "profile", "email");
    });
}


app.MapControllers();

app.Run();
