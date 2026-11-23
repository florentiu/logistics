using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore.Query;

namespace Logistics.Infrastructure.Data;

/// <summary>
/// Căutarea în text a aplicației, în LINQ către bază, la fel pe orice server: fără să conteze
/// literele mari, cu textul căutat ca atare (<c>%</c> și <c>_</c> nu sunt caractere speciale).
/// </summary>
/// <remarks>
/// Pe toate serverele, EF Core traduce doar <c>ToUpper()</c>, <c>Contains(string)</c> și
/// <c>StartsWith(string)</c> (<c>UPPER</c>, căutarea în text, <c>LIKE 'x%'</c>). Variantele cu
/// cultură, cu <see cref="StringComparison"/> sau cu un caracter, pe care analizoarele le cer
/// pentru textul din memorie, nu se pot traduce (sau nu pe toate serverele). De aceea condițiile se
/// construiesc aici, o singură dată, iar repository-urile spun doar în ce coloane se caută.
/// </remarks>
internal static class TextSearch
{
    private static readonly MethodInfo Upper = typeof(string).GetMethod(nameof(string.ToUpper), Type.EmptyTypes)!;
    private static readonly MethodInfo Contains = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
    private static readonly MethodInfo StartsWith = typeof(string).GetMethod(nameof(string.StartsWith), [typeof(string)])!;

    /// <summary>Condiția: măcar una dintre coloane conține textul, fără să conteze literele mari. O coloană goală (null) nu-l conține.</summary>
    public static Expression<Func<TRow, bool>> AnyContains<TRow>(string text, params IEnumerable<Expression<Func<TRow, string?>>> columns)
    {
        var row = Expression.Parameter(typeof(TRow), "row");
        var wanted = Value(text.ToUpperInvariant());

        return Expression.Lambda<Func<TRow, bool>>(
            columns
                .Select(column => On(column, row))
                .Select(value => (Expression)Expression.AndAlso(
                    Expression.NotEqual(value, Expression.Constant(null, typeof(string))),
                    Expression.Call(Expression.Call(value, Upper), Contains, wanted)))
                .Aggregate(Expression.OrElse),
            row);
    }

    /// <summary>Condiția: coloana începe cu unul dintre prefixe, literă cu literă.</summary>
    public static Expression<Func<TRow, bool>> StartsWithAny<TRow>(Expression<Func<TRow, string>> column, params IEnumerable<string> prefixes) =>
        Expression.Lambda<Func<TRow, bool>>(
            prefixes.Select(prefix => (Expression)Expression.Call(column.Body, StartsWith, Value(prefix))).Aggregate(Expression.OrElse),
            column.Parameters);

    /// <summary>Cheia de sortare „întâi exact textul”: 0 unde coloana e chiar textul (fără să conteze literele mari), 1 în rest.</summary>
    public static Expression<Func<TRow, int>> ExactFirst<TRow>(string text, Expression<Func<TRow, string>> column) =>
        Expression.Lambda<Func<TRow, int>>(
            Expression.Condition(
                Expression.Equal(Expression.Call(column.Body, Upper), Value(text.ToUpperInvariant())),
                Expression.Constant(0),
                Expression.Constant(1)),
            column.Parameters);

    /// <summary>Condiția: una sau alta.</summary>
    public static Expression<Func<TRow, bool>> Or<TRow>(this Expression<Func<TRow, bool>> first, Expression<Func<TRow, bool>> second) =>
        Expression.Lambda<Func<TRow, bool>>(Expression.OrElse(first.Body, On(second, first.Parameters[0])), first.Parameters);

    /// <summary>Corpul expresiei, pe rândul dat.</summary>
    private static Expression On(LambdaExpression column, ParameterExpression row) => ReplacingExpressionVisitor.Replace(column.Parameters[0], row, column.Body);

    /// <summary>Textul ca valoare din afara interogării: EF Core îl trimite ca parametru, nu în SQL.</summary>
    private static Expression Value(string text) => ((Expression<Func<string>>)(() => text)).Body;
}
