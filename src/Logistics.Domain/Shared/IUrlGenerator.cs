namespace Logistics.Domain.Shared;

/// <summary>Adresa completă a unei pagini din aplicație (de exemplu în codurile QR de pe foi).</summary>
public interface IUrlGenerator
{
    Uri To(string path);
}
