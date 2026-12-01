namespace BuildingBlocks.Http.Auth;

public static class AuthSchemes
{
    public const string Usuario = "Usuario";
}

public static class AuthPolicies
{
    public const string UsuarioJwt = "UsuarioJwt";

    public static string ForScheme(string schemeName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schemeName);
        return $"{schemeName}Jwt";
    }
}

public static class UsuarioJwtClaims
{
    public const string Sub = "sub";
}
