using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text.Json;
using System.Globalization;

namespace Library.Security;

public static class LibraryAuthentication
{
    public static IServiceCollection AddLibraryAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        var authority = configuration["Keycloak:Authority"]
            ?? throw new InvalidOperationException("Keycloak Authority is missing.");
        var audience = configuration["Keycloak:Audience"]
            ?? throw new InvalidOperationException("Keycloak Audience is missing.");
        var internalUrl = configuration["Keycloak:InternalBaseUrl"];

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authority;
                options.Audience = audience;
                options.RequireHttpsMetadata = !environment.IsDevelopment();
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = authority,
                    IssuerValidator = (issuer, _, _) =>
                        string.Equals(issuer, authority, StringComparison.Ordinal)
                            ? issuer
                            : throw new SecurityTokenInvalidIssuerException("Unexpected token issuer."),
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ValidateIssuerSigningKey = true,
                    RequireSignedTokens = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "preferred_username",
                    RoleClaimType = ClaimTypes.Role
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        var identity = context.Principal?.Identity as ClaimsIdentity;
                        if (identity == null || string.IsNullOrWhiteSpace(
                                context.Principal?.FindFirst("sub")?.Value))
                        {
                            context.Fail("Missing subject.");
                            return Task.CompletedTask;
                        }

                        // Only accept application roles from Keycloak realm_access.
                        foreach (var claim in identity.FindAll(ClaimTypes.Role).ToList())
                            identity.RemoveClaim(claim);

                        var realmAccess = context.Principal?.FindFirst("realm_access")?.Value;
                        if (string.IsNullOrWhiteSpace(realmAccess))
                            return Task.CompletedTask;

                        try
                        {
                            using var json = JsonDocument.Parse(realmAccess);
                            if (json.RootElement.ValueKind == JsonValueKind.Object &&
                                json.RootElement.TryGetProperty("roles", out var roles) &&
                                roles.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var role in roles.EnumerateArray())
                                {
                                    if (role.ValueKind == JsonValueKind.String &&
                                        role.GetString() is string name && (name is "user" or "admin"))
                                        identity.AddClaim(new Claim(ClaimTypes.Role, name));
                                }
                            }
                        }
                        catch (JsonException)
                        {
                            context.Fail("Invalid realm role claim.");
                        }
                        return Task.CompletedTask;
                    }
                };

                // Local development: access Keycloak through container DNS,
                // but keep the public issuer for token validation.
                if (environment.IsDevelopment() && !string.IsNullOrWhiteSpace(internalUrl))
                {
                    options.BackchannelHttpHandler = new KeycloakBackchannelHandler(
                        new Uri(authority), new Uri(internalUrl));
                }
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy("AdminOnly", policy => policy
                .RequireAuthenticatedUser().RequireClaim("sub").RequireRole("admin"));
            options.AddPolicy("LibraryUser", policy => policy
                .RequireAuthenticatedUser().RequireClaim("sub").RequireRole("user", "admin"));
            options.AddPolicy("LibraryMember", policy => policy
                .RequireAuthenticatedUser().RequireClaim("sub").RequireRole("user", "admin")
                .RequireAssertion(context => context.User.IsInRole("admin") ||
                    context.User.GetLibraryUserId().HasValue));
        });
        return services;
    }

    // Only enabled for direct browser calls in the local Compose environment.
    public static IServiceCollection AddDirectFrontendCors(this IServiceCollection services)
    {
        services.AddCors(options => options.AddPolicy("DirectFrontend", policy => policy
            .WithOrigins("http://localhost:5173", "http://localhost:3000")
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
            .WithHeaders("Accept", "Authorization", "Content-Type", "Idempotency-Key")));
        return services;
    }
}

public static class ClaimsPrincipalExtensions
{
    public static int? GetLibraryUserId(this ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true)
            return null;

        var claims = user.FindAll("library_user_id").ToArray();
        return claims.Length == 1 && int.TryParse(claims[0].Value,
            NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
            ? id : null;
    }
}

internal sealed class KeycloakBackchannelHandler : DelegatingHandler
{
    private readonly Uri _publicUri;
    private readonly Uri _internalUri;

    public KeycloakBackchannelHandler(Uri publicUri, Uri internalUri)
        : base(new HttpClientHandler { AllowAutoRedirect = false })
    {
        _publicUri = publicUri;
        _internalUri = internalUri;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is { } uri &&
            uri.Scheme == _publicUri.Scheme && uri.Host == _publicUri.Host &&
            uri.Port == _publicUri.Port && uri.AbsolutePath.StartsWith(
                _publicUri.AbsolutePath.TrimEnd('/') + "/", StringComparison.Ordinal))
        {
            request.RequestUri = new UriBuilder(uri)
            {
                Scheme = _internalUri.Scheme,
                Host = _internalUri.Host,
                Port = _internalUri.Port
            }.Uri;
        }
        return base.SendAsync(request, cancellationToken);
    }
}
