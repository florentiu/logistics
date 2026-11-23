using System.Data;
using Dapper;
using Logistics.Domain.Shared;

namespace Logistics.Infrastructure.Data;

/// <summary>
/// Cum trec valorile între .NET și PostgreSQL, în toate interogările Dapper: coloanele
/// (<c>received_at</c>) pe proprietățile record-urilor (<c>ReceivedAt</c>), zilele (<c>date</c>)
/// ca <see cref="DateOnly"/>, iar orele (<c>timestamptz</c>) ca <see cref="DateTimeOffset"/>:
/// scrise ca moment în UTC, citite în ora României (<see cref="RomanianClock"/>).
/// </summary>
/// <remarks>Dapper ține maparea static, pentru tot procesul: se pune o dată, de <see cref="Database"/>.</remarks>
internal static class DbMapping
{
    private static readonly Lock Gate = new();

    private static bool applied;

    public static void Apply()
    {
        lock (Gate)
        {
            if (applied)
            {
                return;
            }
            DefaultTypeMap.MatchNamesWithUnderscores = true;
            // fără maparea implicită a lui Dapper pentru DateTimeOffset, ca să treacă prin handler
            SqlMapper.RemoveTypeMap(typeof(DateTimeOffset));
            SqlMapper.AddTypeHandler(new MomentHandler());
            applied = true;
        }
    }

    /// <summary>Un moment: în bază, UTC (Npgsql nu primește alt decalaj); în aplicație, ora României.</summary>
    private sealed class MomentHandler : SqlMapper.TypeHandler<DateTimeOffset>
    {
        public override void SetValue(IDbDataParameter parameter, DateTimeOffset value)
        {
            parameter.DbType = DbType.DateTimeOffset;
            parameter.Value = value.ToUniversalTime();
        }

        public override DateTimeOffset Parse(object value) => value switch
        {
            DateTimeOffset moment => RomanianClock.Of(moment),
            DateTime { Kind: DateTimeKind.Utc } utc => RomanianClock.Of(new DateTimeOffset(utc)),
            _ => throw new InvalidCastException($"O oră din bază trebuie să fie timestamptz, nu {value.GetType().Name}."),
        };
    }
}
