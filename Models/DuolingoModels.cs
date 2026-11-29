using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Dashboard.Models;

public sealed class DuolingoUsersResponse
{
    [JsonPropertyName("users")]
    public List<DuolingoUserDto> Users { get; set; } = new();
}

public sealed class DuolingoUserDto
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("username")]
    public string? Username { get; set; }

    [JsonPropertyName("picture")]
    public string? Picture { get; set; }

    [JsonPropertyName("currentCourseId")]
    public string? CurrentCourseId { get; set; }

    [JsonPropertyName("streak")]
    public int Streak { get; set; }

    [JsonPropertyName("streakData")]
    public DuolingoStreakDataDto? StreakData { get; set; }

    [JsonPropertyName("totalXp")]
    public long TotalXp { get; set; }

    [JsonPropertyName("courses")]
    public List<DuolingoCourseDto> Courses { get; set; } = new();
}

public sealed class DuolingoStreakDataDto
{
    [JsonPropertyName("currentStreak")]
    public DuolingoCurrentStreakDto? CurrentStreak { get; set; }
}

public sealed class DuolingoCurrentStreakDto
{
    [JsonPropertyName("length")]
    public int Length { get; set; }

    [JsonPropertyName("startDate")]
    public string? StartDate { get; set; }

    [JsonPropertyName("endDate")]
    public string? EndDate { get; set; }
}

public sealed class DuolingoCourseDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("learningLanguage")]
    public string? LearningLanguage { get; set; }

    [JsonPropertyName("fromLanguage")]
    public string? FromLanguage { get; set; }

    [JsonPropertyName("xp")]
    public long Xp { get; set; }
}

public sealed class DuolingoUserSnapshot
{
    public string Username { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string PictureUrl { get; init; } = string.Empty;
    public string CourseTitle { get; init; } = string.Empty;
    public long CourseXp { get; init; }
    public long TotalXp { get; init; }
    public int StreakLength { get; init; }
    public string? StreakEndDate { get; init; }
}
