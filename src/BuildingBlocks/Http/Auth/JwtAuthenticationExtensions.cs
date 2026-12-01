using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace BuildingBlocks.Http.Auth;

public static class JwtAuthenticationExtensions
{
    public static IServiceCollection AddBuildingBlocksJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var options = configuration.GetSection(JwtAuthenticationOptions.SectionName)
            .Get<JwtAuthenticationOptions>() ?? new JwtAuthenticationOptions();

        return services.AddBuildingBlocksJwtAuthentication(options);
    }

    public static IServiceCollection AddBuildingBlocksJwtAuthentication(
        this IServiceCollection services,
        Action<JwtAuthenticationOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new JwtAuthenticationOptions();
        configure(options);
        return services.AddBuildingBlocksJwtAuthentication(options);
    }

    public static IServiceCollection AddBuildingBlocksJwtAuthentication(
        this IServiceCollection services,
        JwtAuthenticationOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        if (options.Schemes.Count == 0)
        {
            throw new InvalidOperationException("Jwt:Schemes must contain at least one scheme.");
        }

        if (string.IsNullOrWhiteSpace(options.DefaultScheme)
            || !options.Schemes.ContainsKey(options.DefaultScheme))
        {
            throw new InvalidOperationException(
                $"Jwt:DefaultScheme '{options.DefaultScheme}' must exist in Jwt:Schemes.");
        }

        foreach (var (schemeName, scheme) in options.Schemes)
        {
            JwtKeyMaterial.ValidateScheme(schemeName, scheme);
        }

        var authentication = services.AddAuthentication(auth =>
        {
            auth.DefaultAuthenticateScheme = options.DefaultScheme;
            auth.DefaultChallengeScheme = options.DefaultScheme;
        });

        foreach (var (schemeName, scheme) in options.Schemes)
        {
            authentication.AddJwtBearer(schemeName, bearer => ConfigureBearer(bearer, scheme));
        }

        var authorization = services.AddAuthorizationBuilder();
        foreach (var schemeName in options.Schemes.Keys)
        {
            var policyName = AuthPolicies.ForScheme(schemeName);
            authorization.AddPolicy(policyName, policy =>
            {
                policy.AddAuthenticationSchemes(schemeName);
                policy.RequireAuthenticatedUser();
            });
        }

        return services;
    }

    private static void ConfigureBearer(JwtBearerOptions bearer, JwtSchemeOptions scheme)
    {
        bearer.RequireHttpsMetadata = scheme.RequireHttpsMetadata;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidIssuer = scheme.Issuer,
            ValidAudience = scheme.Audience,
            ClockSkew = TimeSpan.FromMinutes(1)
        };

        if (!string.IsNullOrWhiteSpace(scheme.PublicKeyPem))
        {
            bearer.TokenValidationParameters.IssuerSigningKey =
                JwtKeyMaterial.CreateRsaSecurityKey(scheme.PublicKeyPem);
            return;
        }

        bearer.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
            scheme.JwksUrl!,
            new JwksConfigurationRetriever(),
            new HttpDocumentRetriever { RequireHttps = scheme.RequireHttpsMetadata })
        {
            AutomaticRefreshInterval = TimeSpan.FromHours(12),
            RefreshInterval = TimeSpan.FromMinutes(5)
        };
    }
}
