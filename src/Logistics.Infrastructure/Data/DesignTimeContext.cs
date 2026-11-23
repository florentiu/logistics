using Microsoft.EntityFrameworkCore.Design;

namespace Logistics.Infrastructure.Data;

/// <summary>
/// Contextul pentru <c>dotnet ef</c> (migrările noi), fără să pornească aplicația. Nu se
/// conectează la bază: șirul de conexiune de aici doar alege furnizorul (<see cref="DatabaseServer"/>).
/// </summary>
internal sealed class DesignTimeContext : IDesignTimeDbContextFactory<LogisticsDbContext>
{
    public LogisticsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<LogisticsDbContext>();
        DatabaseServer.Use(options, "Host=localhost;Database=logistics");

        return new LogisticsDbContext(options.Options);
    }
}
