using Microsoft.EntityFrameworkCore;

namespace TaskForge.Api.Data;

/// <summary>
/// EnsureCreated şemayı yalnızca ilk kurulumda oluşturur; sonradan eklenen kolonlar için
/// var olan SQLite veritabanlarını ALTER TABLE ile yükseltir (veri korunur).
/// </summary>
public static class SchemaMigrator
{
    public static async Task EnsureColumnsAsync(AppDbContext db)
    {
        await AddColumnIfMissingAsync(db, "Users", "Avatar", "TEXT");
    }

    private static async Task AddColumnIfMissingAsync(AppDbContext db, string table, string column, string type)
    {
        var connection = db.Database.GetDbConnection();
        var openedHere = connection.State != System.Data.ConnectionState.Open;
        if (openedHere) await connection.OpenAsync();
        try
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name='{column}'";
            var exists = Convert.ToInt64(await checkCmd.ExecuteScalarAsync()) > 0;
            if (exists) return;

            await using var alterCmd = connection.CreateCommand();
            alterCmd.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {type}";
            await alterCmd.ExecuteNonQueryAsync();
        }
        finally
        {
            if (openedHere) await connection.CloseAsync();
        }
    }
}