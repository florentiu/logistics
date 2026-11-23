namespace Logistics.Domain.Shared;

/// <summary>Adresa completă a unei pagini din aplicație (de ex. pentru codurile QR).</summary>
public interface IUrlGenerator
{
    Uri To(string path);
}
