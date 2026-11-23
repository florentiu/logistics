namespace Logistics.Domain.Shared;

/// <summary>Cine e autentificat acum (în aplicație, din sesiune; în teste, un utilizator fix).</summary>
public interface ICurrentUser
{
    Actor Actor { get; }
}
