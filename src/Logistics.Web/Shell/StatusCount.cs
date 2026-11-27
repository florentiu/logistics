namespace Logistics.Web.Shell;

/// <summary>O stare din meniul stărilor unei liste: cheia, numele, culoarea (accent, success, warning, danger sau neutră, "") și câte rânduri are.</summary>
public sealed record StatusCount(string Value, string Title, string Tone, int Count);
