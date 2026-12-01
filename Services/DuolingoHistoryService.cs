using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Dashboard.Models;
using Microsoft.EntityFrameworkCore;

namespace Dashboard.Services;

public readonly record struct DuolingoXpComparison(
    long DailyXpDiff,
    bool HasYesterdayBaseline,
    long? YesterdayXp,
    long? YesterdayXpDiff);

/// <summary>
/// Persiste o XP diário dos perfis Duolingo no SQLite (solar_history.db) para calcular a diferença entre ontem e hoje.
/// </summary>
public class DuolingoHistoryService
{
    private readonly Func<SolarDbContext> _contextFactory;

    public DuolingoHistoryService()
    {
        _contextFactory = () => new SolarDbContext();
        InitDatabase();
    }

    public DuolingoHistoryService(Func<SolarDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
        InitDatabase();
    }

    private void InitDatabase()
    {
        try
        {
            using var db = _contextFactory();
            db.Database.EnsureCreated();

            // Garante criação da tabela em bancos SQLite pré-existentes (onde EnsureCreated não altera o schema).
            db.Database.ExecuteSqlRaw("""
                CREATE TABLE IF NOT EXISTS "DuolingoHistoryRecords" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_DuolingoHistoryRecords" PRIMARY KEY,
                    "Username" TEXT NOT NULL,
                    "CourseTitle" TEXT NOT NULL,
                    "Date" TEXT NOT NULL,
                    "FirstSeenXp" INTEGER NOT NULL,
                    "LatestXp" INTEGER NOT NULL,
                    "StreakLength" INTEGER NOT NULL,
                    "LastSyncedAt" TEXT NOT NULL
                );
                """);

            db.Database.ExecuteSqlRaw("""
                CREATE INDEX IF NOT EXISTS "IX_DuolingoHistoryRecords_Username_CourseTitle_Date"
                ON "DuolingoHistoryRecords" ("Username", "CourseTitle", "Date");
                """);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Erro ao inicializar tabela Duolingo no SQLite: {ex.Message}");
        }
    }

    public async Task<DuolingoXpComparison> SaveTodayAndCompareAsync(
        DateOnly today,
        string username,
        string courseTitle,
        long currentXp,
        int streakLength)
    {
        string normalizedUser = username.Trim().ToLowerInvariant();
        string normalizedCourse = courseTitle.Trim().ToLowerInvariant();
        string todayKey = today.ToString("yyyy-MM-dd");
        string yesterdayKey = today.AddDays(-1).ToString("yyyy-MM-dd");
        string dayBeforeYesterdayKey = today.AddDays(-2).ToString("yyyy-MM-dd");

        string todayId = BuildId(normalizedUser, normalizedCourse, todayKey);
        string yesterdayId = BuildId(normalizedUser, normalizedCourse, yesterdayKey);
        string dayBeforeYesterdayId = BuildId(normalizedUser, normalizedCourse, dayBeforeYesterdayKey);

        using var db = _contextFactory();

        var yesterdayRecord = await db.DuolingoHistoryRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == yesterdayId);

        var dayBeforeYesterdayRecord = await db.DuolingoHistoryRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == dayBeforeYesterdayId);

        var todayRecord = await db.DuolingoHistoryRecords
            .FirstOrDefaultAsync(r => r.Id == todayId);

        if (todayRecord == null)
        {
            todayRecord = new DuolingoHistoryRecord
            {
                Id = todayId,
                Username = normalizedUser,
                CourseTitle = courseTitle.Trim(),
                Date = todayKey,
                FirstSeenXp = currentXp,
                LatestXp = currentXp,
                StreakLength = streakLength,
                LastSyncedAt = DateTime.Now
            };
            await db.DuolingoHistoryRecords.AddAsync(todayRecord);
        }
        else
        {
            todayRecord.CourseTitle = courseTitle.Trim();
            todayRecord.LatestXp = currentXp;
            todayRecord.StreakLength = streakLength;
            todayRecord.LastSyncedAt = DateTime.Now;
        }

        await db.SaveChangesAsync();

        long? yesterdayXpDiff = (yesterdayRecord != null && dayBeforeYesterdayRecord != null)
            ? yesterdayRecord.LatestXp - dayBeforeYesterdayRecord.LatestXp
            : null;

        if (yesterdayRecord != null)
        {
            return new DuolingoXpComparison(
                DailyXpDiff: currentXp - yesterdayRecord.LatestXp,
                HasYesterdayBaseline: true,
                YesterdayXp: yesterdayRecord.LatestXp,
                YesterdayXpDiff: yesterdayXpDiff);
        }

        return new DuolingoXpComparison(
            DailyXpDiff: currentXp - todayRecord.FirstSeenXp,
            HasYesterdayBaseline: false,
            YesterdayXp: null,
            YesterdayXpDiff: null);
    }

    private static string BuildId(string normalizedUser, string normalizedCourse, string dateKey) =>
        $"{normalizedUser}|{normalizedCourse}|{dateKey}";
}
