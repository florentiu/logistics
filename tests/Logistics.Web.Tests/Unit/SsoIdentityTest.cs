using System.Security.Claims;
using Logistics.Web.Accounts;

namespace Logistics.Web.Tests.Unit;

/// <summary>Cine a intrat prin contul firmei, din claim-urile ID token-ului (<see cref="SsoIdentity"/>).</summary>
public sealed class SsoIdentityTest
{
    private const string Issuer = "https://login.example.com/firma/v2.0";

    [Fact]
    public void TheClaimsGiveThePersonAndTheRole()
    {
        var identity = SsoIdentity.From(Principal(("sub", "ana-sub"), ("email", "ana.pop@example.com"), ("name", "Ana Pop"), ("roles", User.Dispatcher), ("email_verified", "true")), "roles");

        Assert.Equal(new SsoIdentity(Issuer, "ana-sub", "ana.pop@example.com", "Ana Pop", User.Dispatcher, true), identity);
    }

    [Fact]
    public void TheAdminRoleComesFirstAndUnknownRolesDoNotCount()
    {
        Assert.Equal(User.Admin, Role(("roles", "Contabil"), ("roles", User.Dispatcher), ("roles", "ADMIN")));
        Assert.Equal(User.Dispatcher, Role(("roles", " dispecer "), ("roles", "Contabil")));
        Assert.Null(Role(("roles", "Contabil")));
        Assert.Null(Role());
        Assert.Null(Role(("role", User.Admin))); // alt claim decât cel din configurare
        Assert.Equal(User.Admin, SsoIdentity.From(Principal(("sub", "x"), ("email", "x@example.com"), ("http://schemas.microsoft.com/ws/2008/06/identity/claims/role", User.Admin)), "http://schemas.microsoft.com/ws/2008/06/identity/claims/role")!.Role); // ADFS
    }

    [Fact]
    public void WithoutAnEmailTheUserPrincipalNameAndWithoutANameTheStartOfTheEmail()
    {
        var identity = SsoIdentity.From(Principal(("sub", "x"), ("preferred_username", "lucrator.depozit@example.com")), "roles")!;

        Assert.Equal(("lucrator.depozit@example.com", "lucrator.depozit", (bool?)null), (identity.Email, identity.Name, identity.EmailVerified));
    }

    [Fact]
    public void WithoutSubjectIssuerOrAnEmailThereIsNobody()
    {
        Assert.Null(SsoIdentity.From(Principal(("email", "x@example.com")), "roles"));
        Assert.Null(SsoIdentity.From(Principal(("sub", "x")), "roles"));
        Assert.Null(SsoIdentity.From(Principal(("sub", "x"), ("preferred_username", "ana")), "roles")); // un nume de cont, nu un email
        Assert.Null(SsoIdentity.From(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "x"), new Claim("email", "x@example.com")], "test")), "roles")); // fără emitent
    }

    [Fact]
    public void TheIssuerComesFromTheClaimsWhenTheIssClaimIsMissing()
    {
        var identity = new ClaimsIdentity([new Claim("sub", "x", ClaimValueTypes.String, Issuer), new Claim("email", "x@example.com", ClaimValueTypes.String, Issuer)], "test");

        Assert.Equal(Issuer, SsoIdentity.From(new ClaimsPrincipal(identity), "roles")!.Issuer);
    }

    private static string? Role(params (string Type, string Value)[] roles) =>
        SsoIdentity.From(Principal([("sub", "x"), ("email", "x@example.com"), .. roles]), "roles")!.Role;

    private static ClaimsPrincipal Principal(params (string Type, string Value)[] claims) =>
        new(new ClaimsIdentity([new Claim("iss", Issuer), .. claims.Select(claim => new Claim(claim.Type, claim.Value))], "test"));
}
