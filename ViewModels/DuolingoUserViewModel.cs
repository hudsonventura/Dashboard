using System;
using System.Globalization;
using System.Linq;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Dashboard.Models;
using Dashboard.Services;

namespace Dashboard.ViewModels;

public partial class DuolingoUserViewModel : ObservableObject
{
    public string ConfiguredUsername { get; }
    public string ConfiguredCourseTitle { get; }

    [ObservableProperty] private string _displayName = string.Empty;
    [ObservableProperty] private string _usernameText = string.Empty;
    [ObservableProperty] private string _initialsText = "?";
    [ObservableProperty] private Bitmap? _avatarBitmap;
    [ObservableProperty] private bool _hasAvatar;
    [ObservableProperty] private string _courseTitle = string.Empty;
    [ObservableProperty] private bool _isUsaFlag;
    [ObservableProperty] private bool _isSpainFlag;
    [ObservableProperty] private string _streakText = "--";
    [ObservableProperty] private string _streakColor = "#64748B";
    [ObservableProperty] private string _currentXpText = "--";
    [ObservableProperty] private string _dailyXpDiffText = "--";
    [ObservableProperty] private string _dailyXpSubtitle = "XP Hoje";
    [ObservableProperty] private string _dailyXpColor = "#94A3B8";
    [ObservableProperty] private string _yesterdayXpDiffText = "--";
    [ObservableProperty] private string _yesterdayXpSubtitle = "XP Ontem";
    [ObservableProperty] private string _yesterdayXpColor = "#94A3B8";
    [ObservableProperty] private string _errorMessage = string.Empty;
    [ObservableProperty] private bool _hasError;
    [ObservableProperty] private bool _isLoading = true;

    public DuolingoUserViewModel(string username, string courseTitle)
    {
        ConfiguredUsername = username.Trim();
        ConfiguredCourseTitle = courseTitle.Trim();
        _displayName = ConfiguredUsername;
        _usernameText = $"@{ConfiguredUsername}";
        _initialsText = BuildInitials(ConfiguredUsername);
        _courseTitle = string.IsNullOrWhiteSpace(ConfiguredCourseTitle) ? "Default" : ConfiguredCourseTitle;
        UpdateCourseFlag(_courseTitle);
    }

    public void ApplySnapshot(
        DuolingoUserSnapshot snapshot,
        DuolingoXpComparison comparison,
        DateOnly today,
        Bitmap? avatarBitmap = null)
    {
        var ptBr = CultureInfo.GetCultureInfo("pt-BR");

        DisplayName = snapshot.DisplayName;
        UsernameText = $"@{snapshot.Username}";
        InitialsText = BuildInitials(snapshot.DisplayName);
        if (avatarBitmap != null)
        {
            AvatarBitmap = avatarBitmap;
            HasAvatar = true;
        }
        CourseTitle = snapshot.CourseTitle;
        UpdateCourseFlag(snapshot.CourseTitle);
        StreakText = $"{snapshot.StreakLength.ToString("N0", ptBr)} d";
        CurrentXpText = snapshot.CourseXp.ToString("N0", ptBr);

        long diff = comparison.DailyXpDiff;
        DailyXpDiffText = FormatXpDelta(diff, ptBr);
        DailyXpSubtitle = comparison.HasYesterdayBaseline ? "XP Hoje" : "Hoje (1º)";
        DailyXpColor = GetDeltaColor(diff);

        if (comparison.YesterdayXpDiff is long yesterdayDiff)
        {
            YesterdayXpDiffText = FormatXpDelta(yesterdayDiff, ptBr);
            YesterdayXpSubtitle = "XP Ontem";
            YesterdayXpColor = GetDeltaColor(yesterdayDiff);
        }
        else
        {
            YesterdayXpDiffText = "--";
            YesterdayXpSubtitle = "XP Ontem";
            YesterdayXpColor = "#94A3B8";
        }

        string todayStr = today.ToString("yyyy-MM-dd");
        bool practicedToday = string.Equals(snapshot.StreakEndDate, todayStr, StringComparison.Ordinal) || diff > 0;
        StreakColor = snapshot.StreakLength <= 0
            ? "#64748B"
            : practicedToday ? "#FB923C" : "#FACC15";

        ErrorMessage = string.Empty;
        HasError = false;
        IsLoading = false;
    }

    public void ApplyError(string message)
    {
        ErrorMessage = message;
        HasError = !string.IsNullOrWhiteSpace(message);
        IsLoading = false;
    }

    private static string FormatXpDelta(long diff, CultureInfo culture) =>
        diff > 0 ? $"+{diff.ToString("N0", culture)}" : diff.ToString("N0", culture);

    private static string GetDeltaColor(long diff) =>
        diff > 0 ? "#4ADE80" : diff < 0 ? "#F87171" : "#94A3B8";

    private void UpdateCourseFlag(string? courseTitle)
    {
        string normalized = (courseTitle ?? string.Empty).Trim().ToLowerInvariant();
        IsUsaFlag = normalized is "english" or "inglês" or "ingles" or "en";
        IsSpainFlag = normalized is "spanish" or "espanhol" or "español" or "espanol" or "es";
    }

    private static string BuildInitials(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "?";

        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";

        return char.ToUpperInvariant(parts[0][0]).ToString();
    }
}
