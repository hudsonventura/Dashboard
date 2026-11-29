using System;
using System.ComponentModel.DataAnnotations;

namespace Dashboard.Models;

/// <summary>
/// Registro diário de XP e ofensiva (streak) de um usuário e curso específico do Duolingo no SQLite.
/// </summary>
public class DuolingoHistoryRecord
{
    [Key]
    public string Id { get; set; } = string.Empty; // "{username_lower}|{course_lower}|{yyyy-MM-dd}"

    public string Username { get; set; } = string.Empty;

    public string CourseTitle { get; set; } = string.Empty;

    public string Date { get; set; } = string.Empty; // "yyyy-MM-dd"

    public long FirstSeenXp { get; set; }

    public long LatestXp { get; set; }

    public int StreakLength { get; set; }

    public DateTime LastSyncedAt { get; set; }
}
