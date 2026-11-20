using Microsoft.AspNetCore.Http;
using Tms.Shared;
using Tms.Web.Accounts;

namespace Tms.Web.Tests.Unit;

/// <summary>Cum apare un utilizator în aplicație (din <c>App\Models\User</c>) și cine face acțiunile.</summary>
public sealed class UserTest
{
    [Theory]
    [InlineData("Șef Test", "ana@firma.ro", "ȘT")]
    [InlineData("", "ana.dobre@firma.ro", "AD")]
    [InlineData("Ion", "ion@firma.ro", "I")]
    [InlineData("maria-elena popescu", "m@firma.ro", "ME")]
    [InlineData("", "", "?")]
    public void InitialsFromTheNameOrTheEmail(string name, string email, string initials) =>
        Assert.Equal(initials, Make(name, email).Initials);

    [Fact]
    public void DisplayNameAndRole()
    {
        Assert.Equal(("Ana Pop", "Administrator", true), (Make("Ana Pop", "ana@firma.ro").DisplayName, Make("Ana Pop", "ana@firma.ro").RoleTitle, Make("Ana Pop", "ana@firma.ro").IsAdmin));
        var dispatcher = Make("", "ion@firma.ro", User.Dispatcher);
        Assert.Equal(("ion@firma.ro", "Dispecer", false), (dispatcher.DisplayName, dispatcher.RoleTitle, dispatcher.IsAdmin));
        Assert.Equal("sef", Make("X", "x@firma.ro", "sef").RoleTitle); // un rol necunoscut: cum e scris
    }

    [Fact]
    public void TheCurrentUserActsUnderTheirNameOtherwiseTheSystemDoes()
    {
        var context = new DefaultHttpContext();
        var current = new CurrentUser(new HttpContextAccessor { HttpContext = context });
        Assert.Equal(Actor.System, current.Actor);

        context.Items[typeof(User)] = Make("Ana Pop", "ana@firma.ro") is var user ? WithId(user, 7) : null;
        Assert.Equal(new Actor(7, "Ana Pop"), current.Actor);

        Assert.Equal(Actor.System, new CurrentUser(new HttpContextAccessor { HttpContext = null }).Actor); // fără cerere: în consolă
    }

    private static User Make(string name, string email, string role = User.Admin) => new() { Name = name, Email = email, Role = role };

    private static User WithId(User user, int id)
    {
        user.Id = id;

        return user;
    }
}
