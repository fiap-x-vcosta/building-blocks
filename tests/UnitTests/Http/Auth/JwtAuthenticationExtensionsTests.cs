using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using BuildingBlocks.Http.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace UnitTests.Http.Auth;

public class JwtAuthenticationExtensionsTests
{
    [Fact]
    public void AddBuildingBlocksJwtAuthentication_WithPem_ConfiguresUsuarioSchemeAndPolicy()
    {
        using var rsa = RSA.Create(2048);
        var publicPem = rsa.ExportSubjectPublicKeyInfoPem();
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddBuildingBlocksJwtAuthentication(options =>
        {
            options.Schemes[AuthSchemes.Usuario] = new JwtSchemeOptions
            {
                Issuer = "issuer-usuario",
                Audience = "audience-usuario",
                PublicKeyPem = publicPem,
                RequireHttpsMetadata = false
            };
        });
        using var provider = services.BuildServiceProvider();

        var usuario = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(AuthSchemes.Usuario);
        Assert.Equal("issuer-usuario", usuario.TokenValidationParameters.ValidIssuer);
        Assert.NotNull(usuario.TokenValidationParameters.IssuerSigningKey);

        var authOptions = provider.GetRequiredService<IOptions<Microsoft.AspNetCore.Authorization.AuthorizationOptions>>().Value;
        Assert.NotNull(authOptions.GetPolicy(AuthPolicies.UsuarioJwt));
        Assert.Equal(AuthPolicies.UsuarioJwt, AuthPolicies.ForScheme(AuthSchemes.Usuario));
    }

    [Fact]
    public void AddBuildingBlocksJwtAuthentication_FromConfiguration_ReadsJwtSchemesSection()
    {
        using var rsa = RSA.Create(2048);
        var publicPem = rsa.ExportSubjectPublicKeyInfoPem();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:DefaultScheme"] = AuthSchemes.Usuario,
                ["Jwt:Schemes:Usuario:Issuer"] = "cfg-usuario",
                ["Jwt:Schemes:Usuario:Audience"] = "aud-usuario",
                ["Jwt:Schemes:Usuario:PublicKeyPem"] = publicPem,
                ["Jwt:Schemes:Usuario:RequireHttpsMetadata"] = "false"
            })
            .Build();
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddBuildingBlocksJwtAuthentication(configuration);
        using var provider = services.BuildServiceProvider();

        var usuario = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(AuthSchemes.Usuario);
        Assert.Equal("cfg-usuario", usuario.TokenValidationParameters.ValidIssuer);
    }

    [Fact]
    public void AddBuildingBlocksJwtAuthentication_WithAdditionalScheme_RegistersWithoutChangingCore()
    {
        using var rsa = RSA.Create(2048);
        var publicPem = rsa.ExportSubjectPublicKeyInfoPem();
        const string adminScheme = "Admin";
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddBuildingBlocksJwtAuthentication(options =>
        {
            options.Schemes[AuthSchemes.Usuario] = new JwtSchemeOptions
            {
                Issuer = "issuer-usuario",
                Audience = "audience-usuario",
                PublicKeyPem = publicPem,
                RequireHttpsMetadata = false
            };
            options.Schemes[adminScheme] = new JwtSchemeOptions
            {
                Issuer = "issuer-admin",
                Audience = "audience-admin",
                PublicKeyPem = publicPem,
                RequireHttpsMetadata = false
            };
        });
        using var provider = services.BuildServiceProvider();

        var admin = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(adminScheme);
        Assert.Equal("issuer-admin", admin.TokenValidationParameters.ValidIssuer);

        var authOptions = provider.GetRequiredService<IOptions<Microsoft.AspNetCore.Authorization.AuthorizationOptions>>().Value;
        Assert.NotNull(authOptions.GetPolicy(AuthPolicies.ForScheme(adminScheme)));
        Assert.NotNull(authOptions.GetPolicy(AuthPolicies.UsuarioJwt));
    }

    [Fact]
    public void AddBuildingBlocksJwtAuthentication_WithJwksUrl_SetsConfigurationManager()
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddBuildingBlocksJwtAuthentication(options =>
        {
            options.Schemes[AuthSchemes.Usuario] = new JwtSchemeOptions
            {
                Issuer = "issuer-usuario",
                Audience = "audience-usuario",
                JwksUrl = "http://localhost/.well-known/jwks.json",
                RequireHttpsMetadata = false
            };
        });
        using var provider = services.BuildServiceProvider();

        var usuario = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(AuthSchemes.Usuario);
        Assert.NotNull(usuario.ConfigurationManager);
        Assert.Null(usuario.TokenValidationParameters.IssuerSigningKey);
    }

    [Fact]
    public void AddBuildingBlocksJwtAuthentication_Throws_WhenBothPemAndJwksConfigured()
    {
        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(() =>
            services.AddBuildingBlocksJwtAuthentication(options =>
            {
                options.Schemes[AuthSchemes.Usuario] = new JwtSchemeOptions
                {
                    Issuer = "i",
                    Audience = "a",
                    PublicKeyPem = "pem",
                    JwksUrl = "http://jwks"
                };
            }));
    }

    [Fact]
    public void AddBuildingBlocksJwtAuthentication_Throws_WhenDefaultSchemeMissing()
    {
        using var rsa = RSA.Create(2048);
        var publicPem = rsa.ExportSubjectPublicKeyInfoPem();
        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(() =>
            services.AddBuildingBlocksJwtAuthentication(options =>
            {
                options.DefaultScheme = "Missing";
                options.Schemes[AuthSchemes.Usuario] = new JwtSchemeOptions
                {
                    Issuer = "i",
                    Audience = "a",
                    PublicKeyPem = publicPem
                };
            }));
    }

    [Fact]
    public void CreateRsaSecurityKey_ValidatesSignedTokenWithSubClaim()
    {
        using var rsa = RSA.Create(2048);
        var privateKey = new RsaSecurityKey(rsa);
        var publicPem = rsa.ExportSubjectPublicKeyInfoPem();
        var userId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1");
        var signingCredentials = new SigningCredentials(privateKey, SecurityAlgorithms.RsaSha256);
        var token = new JwtSecurityToken(
            issuer: "issuer-usuario",
            audience: "audience-usuario",
            claims: [new Claim(UsuarioJwtClaims.Sub, userId.ToString())],
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: signingCredentials);
        var jwt = new JwtSecurityTokenHandler().WriteToken(token);

        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidIssuer = "issuer-usuario",
            ValidAudience = "audience-usuario",
            IssuerSigningKey = JwtKeyMaterial.CreateRsaSecurityKey(publicPem)
        };

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(jwt, parameters, out _);

        Assert.Equal(userId.ToString(), principal.FindFirst(UsuarioJwtClaims.Sub)?.Value);
    }
}
