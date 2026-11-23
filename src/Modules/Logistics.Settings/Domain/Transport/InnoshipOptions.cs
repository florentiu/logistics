namespace Logistics.Settings.Domain.Transport;

/// <summary>
/// Ce cere integrarea Innoship în afară de cheia API (care e secretă și stă separat, în
/// <see cref="Kernel.ISecrets"/>): locația din contul Innoship (de unde pleacă coletele) și,
/// opțional, curierul și serviciul.
/// </summary>
/// <param name="Location">Locația (depozitul înregistrat în contul Innoship).</param>
/// <param name="CourierId">Curierul ales; null: îl alege Innoship.</param>
/// <param name="ServiceId">Serviciul (1 = standard).</param>
public sealed record InnoshipOptions(string Location, int? CourierId = null, int ServiceId = 1);
