namespace Logistics.Kernel;

/// <summary>Cine e autentificat acum (în aplicație, din sesiune; în teste, un utilizator fix).</summary>
public interface ICurrentUser
{
    Actor Actor { get; }
}
