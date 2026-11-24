using Logistics.Infrastructure.Accounts;

namespace Logistics.Web.Tests.Support;

/// <summary>
/// Oamenii firmei de test, la furnizorul de identitate (<see cref="FakeIdentityProvider"/>): un
/// administrator („Șef Test”), un dispecer („Ana Test”) și un șef de depozit („Dan Test”). Conturile
/// primilor doi: <see cref="TestApp.AddUsersAsync"/>;
/// intrarea: <see cref="TestBrowser.LoginAsync"/>.
/// </summary>
public static class TestPeople
{
    public static Person Admin { get; } = new("admin-sub", "admin@example.com", "Șef Test", [User.Admin]);

    public static Person Dispatcher { get; } = new("dispecer-sub", "dispecer@example.com", "Ana Test", [User.Dispatcher]);

    /// <summary>Șeful de depozit („Dan Test”): configurația depozitului, fără Setări. Contul i se face la prima intrare.</summary>
    public static Person WarehouseManager { get; } = new("depozit-sub", "depozit@example.com", "Dan Test", [User.WarehouseManager]);

    /// <summary>Omul cu emailul dat.</summary>
    public static Person Of(string email) => new[] { Admin, Dispatcher, WarehouseManager }.SingleOrDefault(person => person.Email == email)
        ?? throw new ArgumentException($"Furnizorul de test nu-l are pe {email}: doar {Admin.Email}, {Dispatcher.Email} și {WarehouseManager.Email}.", nameof(email));
}
