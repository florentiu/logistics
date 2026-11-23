using Logistics.Domain.Shared;
using Logistics.Infrastructure.Accounts;

namespace Logistics.Web.Accounts;

/// <summary>
/// Utilizatorul autentificat la cererea curentă, citit din bază de sesiune
/// (<see cref="SessionCookie"/>); fără el (în consolă, la un webhook) e sistemul.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    public User? User => http.HttpContext is { } context ? Of(context) : null;

    public Actor Actor => User?.Actor ?? Actor.System;

    public static User? Of(HttpContext context) => context.Items.TryGetValue(typeof(User), out var user) ? user as User : null;

    internal static void Set(HttpContext context, User user) => context.Items[typeof(User)] = user;
}
