using Logistics.Host.Infrastructure;


namespace Logistics.Host.Tests.Unit;

/// <summary>Ce argumente sunt o comandă din terminal și ce pornește aplicația web.</summary>
public sealed class InstallationCommandsTest
{
    [Theory]
    [InlineData(new[] { "migrate" }, true)]
    [InlineData(new[] { "modules" }, true)]
    [InlineData(new[] { "shipments", "track" }, true)]
    [InlineData(new[] { "users", "unlink", "ana@firma.ro" }, false)]
    [InlineData(new[] { "--help" }, true)] // lista comenzilor, nu serverul
    [InlineData(new[] { "-h" }, true)]
    [InlineData(new[] { "--version" }, true)]
    [InlineData(new string[0], false)]
    [InlineData(new[] { "--urls", "http://localhost:5000" }, false)] // configurarea aplicației web
    public void CommandsAreKnownByTheirFirstArgument(string[] args, bool command) => Assert.Equal(command, InstallationCommands.Handles(args));
}
