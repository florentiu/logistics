namespace Logistics.Infrastructure.Data;

/// <summary>
/// Serverul de baze de date al instalării: singurul loc din cod care îl numește. Tot restul
/// (tabelele, interogările, unitatea de lucru, migrările) e EF Core standard, fără SQL scris de mână.
/// </summary>
/// <remarks>
/// Acum e PostgreSQL, prin furnizorul lui (Npgsql). Pentru alt server (SQL Server, SQLite, MySQL):
/// furnizorul lui aici și în <c>Logistics.Infrastructure.csproj</c>, apoi migrările lui, făcute din
/// nou cu <c>dotnet ef migrations add</c>: cele din <c>Data/Migrations</c> au tipurile coloanelor
/// alese de furnizorul PostgreSQL.
/// </remarks>
internal static class DatabaseServer
{
    public static void Use(DbContextOptionsBuilder options, string connectionString) => options.UseNpgsql(connectionString);
}
