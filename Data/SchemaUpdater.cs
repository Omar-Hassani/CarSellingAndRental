using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Data;

/// <summary>
/// EnsureCreated only builds a database that doesn't exist yet: it never adds tables to an existing carhub.db.
/// This adds the tables introduced after the first release (online payments and notifications) to an existing
/// database, keeping all its data. The SQL is taken from EF's own create script, so it always matches the model.
/// </summary>
public static class SchemaUpdater
{
    private static readonly string[] NewTables = { "Payments", "Notifications", "RentalPayments" };

    public static async Task AddMissingTablesAsync(ApplicationDbContext db)
    {
        var script = db.Database.GenerateCreateScript();
        var statements = script.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var table in NewTables)
        {
            var creates = statements.Where(s =>
                Regex.IsMatch(s, $@"^CREATE TABLE ""{table}""") ||
                Regex.IsMatch(s, $@"^CREATE (UNIQUE )?INDEX ""\w+"" ON ""{table}"""));
            foreach (var sql in creates)
            {
                var safe = Regex.Replace(sql, @"^CREATE TABLE ", "CREATE TABLE IF NOT EXISTS ");
                safe = Regex.Replace(safe, @"^CREATE (UNIQUE )?INDEX ", m => m.Value + "IF NOT EXISTS ");
                await db.Database.ExecuteSqlRawAsync(safe);
            }
        }
    }
}
