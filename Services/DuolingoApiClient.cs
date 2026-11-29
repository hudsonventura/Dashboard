using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Dashboard.Models;

namespace Dashboard.Services;

/// <summary>Cliente HTTP para consulta de perfis públicos do Duolingo.</summary>
public sealed class DuolingoApiClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, Bitmap> _avatarCache = new(StringComparer.OrdinalIgnoreCase);

    public DuolingoApiClient()
    {
        _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (X11; Linux x86_64) Dashboard/1.0");
    }

    public async Task<DuolingoUserSnapshot> GetUserAsync(
        string username,
        string? configuredCourseTitle,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username))
            throw new ArgumentException("Nome de usuário do Duolingo não informado.", nameof(username));

        string trimmedUsername = username.Trim();
        string url = $"https://www.duolingo.com/2017-06-30/users?username={Uri.EscapeDataString(trimmedUsername)}";

        using var response = await _http.GetAsync(url, cancellationToken);
        string raw = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"HTTP {(int)response.StatusCode} ao consultar Duolingo ({trimmedUsername}).");

        var payload = JsonSerializer.Deserialize<DuolingoUsersResponse>(raw, JsonOptions)
            ?? throw new InvalidOperationException($"Resposta inválida do Duolingo para '{trimmedUsername}'.");

        var user = payload.Users.FirstOrDefault()
            ?? throw new InvalidOperationException($"Usuário '{trimmedUsername}' não encontrado no Duolingo.");

        DuolingoCourseDto? selectedCourse = ResolveCourse(user, configuredCourseTitle);

        int streakLength = user.StreakData?.CurrentStreak?.Length is int currentStreak && currentStreak > 0
            ? currentStreak
            : user.Streak;

        return new DuolingoUserSnapshot
        {
            Username = string.IsNullOrWhiteSpace(user.Username) ? trimmedUsername : user.Username,
            DisplayName = string.IsNullOrWhiteSpace(user.Name) ? (user.Username ?? trimmedUsername) : user.Name,
            PictureUrl = NormalizePictureUrl(user.Picture),
            CourseTitle = selectedCourse?.Title ?? (string.IsNullOrWhiteSpace(configuredCourseTitle) ? "Total" : configuredCourseTitle.Trim()),
            CourseXp = selectedCourse?.Xp ?? user.TotalXp,
            TotalXp = user.TotalXp,
            StreakLength = streakLength,
            StreakEndDate = user.StreakData?.CurrentStreak?.EndDate
        };
    }

    public async Task<Bitmap?> GetAvatarBitmapAsync(string? pictureUrl, CancellationToken cancellationToken = default)
    {
        string normalized = NormalizePictureUrl(pictureUrl);
        if (string.IsNullOrEmpty(normalized))
            return null;

        if (_avatarCache.TryGetValue(normalized, out var cached))
            return cached;

        string[] candidates = BuildAvatarCandidates(normalized);
        foreach (string candidate in candidates)
        {
            try
            {
                using var response = await _http.GetAsync(candidate, cancellationToken);
                if (!response.IsSuccessStatusCode)
                    continue;

                string? mediaType = response.Content.Headers.ContentType?.MediaType;
                if (mediaType != null && mediaType.Contains("svg", StringComparison.OrdinalIgnoreCase))
                    continue;

                byte[] bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                if (bytes.Length == 0)
                    continue;

                using var ms = new MemoryStream(bytes);
                var bitmap = new Bitmap(ms);
                _avatarCache[normalized] = bitmap;
                return bitmap;
            }
            catch
            {
                // Tenta o próximo formato/sufixo de avatar ou cai no fallback sem imagem.
            }
        }

        return null;
    }

    private static string NormalizePictureUrl(string? pictureUrl)
    {
        if (string.IsNullOrWhiteSpace(pictureUrl))
            return string.Empty;

        string trimmed = pictureUrl.Trim();
        if (trimmed.StartsWith("//", StringComparison.Ordinal))
            return $"https:{trimmed}";

        if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return $"https://{trimmed.TrimStart('/')}";
        }

        return trimmed;
    }

    private static string[] BuildAvatarCandidates(string normalizedUrl)
    {
        string trimmed = normalizedUrl.TrimEnd('/');
        if (trimmed.EndsWith("/large", StringComparison.OrdinalIgnoreCase) ||
            trimmed.EndsWith("/xlarge", StringComparison.OrdinalIgnoreCase) ||
            trimmed.EndsWith("/medium", StringComparison.OrdinalIgnoreCase) ||
            trimmed.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
            trimmed.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
            trimmed.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
            trimmed.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
        {
            return [trimmed];
        }

        return
        [
            $"{trimmed}/large",
            $"{trimmed}/medium",
            trimmed
        ];
    }

    private static DuolingoCourseDto? ResolveCourse(DuolingoUserDto user, string? configuredCourseTitle)
    {
        if (!string.IsNullOrWhiteSpace(configuredCourseTitle))
        {
            string target = configuredCourseTitle.Trim();
            var exact = user.Courses.FirstOrDefault(c =>
                string.Equals(c.Title, target, StringComparison.OrdinalIgnoreCase));
            if (exact != null)
                return exact;

            var partial = user.Courses.FirstOrDefault(c =>
                !string.IsNullOrWhiteSpace(c.Title) &&
                c.Title.Contains(target, StringComparison.OrdinalIgnoreCase));
            if (partial != null)
                return partial;

            throw new InvalidOperationException(
                $"Curso '{target}' não encontrado para '{user.Username ?? "usuário"}'.");
        }

        if (!string.IsNullOrWhiteSpace(user.CurrentCourseId))
        {
            var current = user.Courses.FirstOrDefault(c =>
                string.Equals(c.Id, user.CurrentCourseId, StringComparison.OrdinalIgnoreCase));
            if (current != null)
                return current;
        }

        return user.Courses.FirstOrDefault();
    }

    public void Dispose()
    {
        _http.Dispose();
        foreach (var bitmap in _avatarCache.Values)
            bitmap.Dispose();
        _avatarCache.Clear();
    }
}
