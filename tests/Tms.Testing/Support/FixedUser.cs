using Tms.Shared;

namespace Tms.Tests.Support;

/// <summary>Mereu același utilizator autentificat (în teste).</summary>
public sealed class FixedUser(Actor actor) : ICurrentUser
{
    public Actor Actor => actor;
}
