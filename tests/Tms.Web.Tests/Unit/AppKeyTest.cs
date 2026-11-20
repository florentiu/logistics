using Tms.Web.Infrastructure.Keys;

namespace Tms.Web.Tests.Unit;

/// <summary>Cheia aplicației: „base64:” și 32 de octeți, ca <c>APP_KEY</c> din Laravel.</summary>
public sealed class AppKeyTest
{
    [Fact]
    public void AGeneratedKeyIsNewEachTimeAndCanBeRead()
    {
        var key = AppKey.Generate();

        Assert.StartsWith("base64:", key, StringComparison.Ordinal);
        Assert.Equal(32, AppKey.Parse(key).Bytes.Length);
        Assert.NotEqual(key, AppKey.Generate());
    }

    [Theory]
    [InlineData(null, "Lipsește cheia aplicației (Tms:AppKey).")]
    [InlineData("  ", "Lipsește cheia aplicației (Tms:AppKey).")]
    [InlineData("o-parola-oarecare-de-32-caractere", "Cheia aplicației (Tms:AppKey) trebuie să fie „base64:” urmat de 32 de octeți.")]
    [InlineData("base64:nu-e-base64!", "Cheia aplicației (Tms:AppKey) trebuie să fie „base64:” urmat de 32 de octeți.")]
    [InlineData("base64:c2N1cnRh", "Cheia aplicației (Tms:AppKey) trebuie să fie „base64:” urmat de 32 de octeți.")]
    public void AMissingOrWrongKeyIsRefusedWithHowToMakeOne(string? value, string error)
    {
        var refused = Assert.Throws<InvalidOperationException>(() => AppKey.Parse(value));

        Assert.Equal($"{error} Generează una cu: dotnet Tms.Web.dll key:generate", refused.Message);
    }
}
