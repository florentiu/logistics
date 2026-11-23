using Logistics.Infrastructure.Accounts;

namespace Logistics.Web.Tests.Support;

/// <summary>
/// Oamenii firmei de test, la furnizorul de identitate (<see cref="FakeIdentityProvider"/>): un
/// administrator („Șef Test”) și un dispecer („Ana Test”). Conturile lor: <see cref="TestApp.AddUsersAsync"/>;
/// intrarea: <see cref="TestBrowser.LoginAsync"/>.
/// </summary>
public static class TestPeople
{
    public static Person Admin { get; } = new("admin-sub", "admin@example.com", "Șef Test", [User.Admin]);

    public static Person Dispatcher { get; } = new("dispecer-sub", "dispecer@example.com", "Ana Test", [User.Dispatcher]);

    /// <summary>Omul cu emailul dat.</summary>
    public static Person Of(string email) => new[] { Admin, Dispatcher }.SingleOrDefault(person => person.Email == email)
        ?? throw new ArgumentException($"Furnizorul de test nu-l are pe {email}: doar {Admin.Email} și {Dispatcher.Email}.", nameof(email));
}
