using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace TaskForge.Api.Data;

/// <summary>Unicode-aware case folding shared by SQL (via <see cref="SqliteUnicodeFunctions"/>) and C#.</summary>
public static class TextFold
{
    /// <summary>
    /// Lower-cases with Unicode rules. .NET's invariant casing leaves the Turkish dotted capital İ unchanged
    /// and keeps dotless ı distinct from i, so both are folded to plain i (and a stray combining dot is
    /// dropped). Result: "İstanbul" matches "istanbul", and "ÇALIŞMA" matches "Çalışma".
    /// </summary>
    public static string? Fold(string? s) =>
        s?.ToLowerInvariant().Replace('\u0130', 'i').Replace('\u0131', 'i').Replace("\u0307", "");
}

/// <summary>
/// SQLite's built-in lower() only folds ASCII letters, so case-insensitive search missed Ç, Ğ, İ, Ö, Ş, Ü etc.
/// EF Core translates string.ToLower() to lower(); this interceptor replaces lower() on every connection
/// with <see cref="TextFold.Fold"/>, so existing LINQ queries become Unicode-aware.
/// </summary>
public sealed class SqliteUnicodeFunctions : DbConnectionInterceptor
{
    private static void Register(DbConnection connection)
    {
        if (connection is SqliteConnection sqlite)
            sqlite.CreateFunction<string?, string?>("lower", TextFold.Fold, isDeterministic: true);
    }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        => Register(connection);

    public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Register(connection);
        return Task.CompletedTask;
    }
}
