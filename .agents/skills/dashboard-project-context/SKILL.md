---
name: dashboard-project-context
description: >-
  Complete architectural and implementation reference for the Dashboard Avalonia/.NET 10 project.
  Read this skill FIRST on every task in this repository to understand the project structure,
  data flows, configuration, services, ViewModels, Views, and conventions without re-scanning the codebase.
---

# Dashboard — Project Architecture & Developer Reference

> **Purpose:** Use this document as the single source of truth for how the `Dashboard` repository works. Avoid re-scanning the entire codebase unless you are editing a specific file or need exact line numbers. **Update this skill whenever files, models, services, or architectural flows change.**

---

## 1. Overview & Tech Stack

**Dashboard** is a dark-themed Linux-oriented desktop monitoring application built with **Avalonia UI** on **.NET 10**. It displays:
1. **Two RTSP IP Cameras** (live decoding via `ffmpeg`, dual-view or expanded fullscreen with automatic main/sub-stream switching and seamless reconnect).
2. **Weather & Alerts** (`OpenMeteo` default/fallback or `OpenWeather`, using local `Meteocons` PNG assets).
3. **SolisCloud Solar Generation** (inverter telemetry, intraday power curve via `LiveChartsCore`, daily target progress, and local **SQLite** history for past days).
4. **Local Host System Monitor** (per-core CPU, RAM, Swap, CPU temperature via `/sys`, disk usage + physical drive resolution + S.M.A.R.T. temperature/health via `smartctl`).
5. **Display Protection & Power Management** (periodic OLED/LCD burn-in protection flashes + scheduled X11 DPMS monitor standby via `xset`).
6. **Duolingo Profiles** (tracks up to 3 configured users and target courses via public Duolingo endpoint, displaying streak length, course XP, and daily XP delta vs yesterday persisted in SQLite).

### Packages & Target (`Dashboard.csproj`)
- **Target Framework:** `net10.0`, `OutputType=WinExe`, `Nullable=enable`
- **UI Framework:** `Avalonia` / `Avalonia.Desktop` / `Avalonia.Themes.Fluent` / `Avalonia.Fonts.Inter` (`12.1.0`), `AvaloniaUI.DiagnosticsSupport` (`2.2.3`, Debug only)
- **MVVM:** `CommunityToolkit.Mvvm` (`8.4.2`)
- **Charts:** `LiveChartsCore.SkiaSharpView.Avalonia` (`2.1.0-dev-798`)
- **Persistence:** `Microsoft.EntityFrameworkCore.Sqlite` (`10.0.10`)
- **Configuration:** `Microsoft.Extensions.Configuration.Json` & `.Binder` (`10.0.10`)

### External OS / Runtime Dependencies (Linux)
- `ffmpeg` in `PATH`: required by `CameraStreamService` for RTSP -> raw BGRA video streaming.
- `smartctl` (`smartmontools`): required by `SystemMonitorService` for disk temperatures and S.M.A.R.T. health (`smartctl -j -A -H <device>`). Requires non-interactive permissions (`setcap` or restricted `sudoers` helper — see `README.md`).
- `xset`: required by `DisplayPowerManagementService` for X11 DPMS (`xset dpms force on|off`).

### Build & Run
```bash
dotnet build Dashboard.csproj
dotnet run --project Dashboard.csproj
```

---

## 2. File & Responsibility Map

### Root
- `Dashboard.csproj` / `Dashboard.slnx`: Project & solution files. Copies `appsettings.json` to output (`PreserveNewest`) and embeds `Assets\**` as `AvaloniaResource`.
- `Program.cs`: Avalonia bootstrap (`UsePlatformDetect()`, `WithInterFont()`, `#if DEBUG WithDeveloperTools()`).
- `App.axaml` / `App.axaml.cs`: Sets `RequestedThemeVariant="Dark"`, registers `ViewLocator`, defines `ProgressBar.critical` flashing animation (`0.35s` opacity pulse), creates `MainWindow` with `new MainWindowViewModel()`, and calls `viewModel.Dispose()` on desktop exit.
- `ViewLocator.cs`: Standard Avalonia `IDataTemplate` matching `ViewModelBase` subclasses (`*ViewModel` -> `*View`). Note: `MainWindowViewModel` inherits `ObservableObject` directly, not `ViewModelBase`.
- `appsettings.json` *(gitignored)*: Runtime configuration loaded from `AppContext.BaseDirectory` (fallback: `Directory.GetCurrentDirectory()`). Schema matches `Dashboard.Models.AppConfig`.

### `Models/`
- `Models/AppConfig.cs`: Configuration POCOs bound from `appsettings.json`:
  - `AppConfig` -> `Solis` (`SolisSettings`), `Weather` (`WeatherSettings`), `Cameras` (`CameraSettings`), `DisplayPower` (`DisplayPowerSettings`), `Duolingo` (`DuolingoSettings`).
  - `SolisSettings`: `ApiUrl`, `KeyId`, `KeySecret`, `InverterSn`, `InverterModel`, `TimeZone` (default `-3`), `Currency` (default `"BRL"`).
  - `WeatherSettings`: `Latitude`, `Longitude`, `Timezone`, `Provider` (`"OpenMeteo"` or `"OpenWeather"`), `OpenWeather` (`ApiKey`, `Units`, `Lang`).
  - `CameraSettings`: `Enabled` (bool), `Primary` (`CameraItem`, default height `410`), `Secondary` (`CameraItem`, default height `180`). `CameraItem` has `Name`, `Height`, `RtspUrl`, `SubStreamRtspUrl`.
  - `DisplayPowerSettings`: `Enabled`, `StandbyStartHour` (default `23`), `StandbyEndHour` (default `6`).
  - `DuolingoSettings`: `Enabled` (bool), `RefreshMinutes` (default `60`), `EveningRefreshMinutes` (default `10`), `EveningStartHour` (default `18`), `Users` (`List<DuolingoUserSettings>` with `Username` and `CourseTitle`).
- `Models/DuolingoModels.cs`: Duolingo API DTOs (`DuolingoUsersResponse`, `DuolingoUserDto`, `DuolingoStreakDataDto`, `DuolingoCurrentStreakDto`, `DuolingoCourseDto`) and resolved `DuolingoUserSnapshot`.
- `Models/DuolingoHistoryRecord.cs`: EF Core SQLite entity keyed by `Id` (`"{username_lower}|{course_lower}|{yyyy-MM-dd}"`), storing `FirstSeenXp`, `LatestXp`, `StreakLength`, and `LastSyncedAt`.
- `Models/SolisModels.cs`: SolisCloud JSON DTOs: `SolisApiResponse<T>`, `InverterListItem`, `InverterDetail` (power, energy today, AC current, PV1/PV2 V/I/W, inverter temp, IGBT `temp`, `state`), `InverterDayPoint` (`timeStr`, `pac`).
- `Models/SolarHistoryRecord.cs`: EF Core SQLite entity keyed by `Date` (`"yyyy-MM-dd"`). Stores daily inverter snapshot fields plus `DayPointsJson` (JSON array of `InverterDayPoint`) and `LastSyncedAt`.
- `Models/WeatherData.cs`: `WeatherData`, `CurrentWeather`, `DailyForecast`, `WeatherAlert`, and `WeatherAlertEvaluator.EvaluateAlerts(...)`:
  - Wind >= 25 km/h (`Warning`) / >= 45 km/h (`Danger`) -> `wind-alert`
  - Next 24h precip >= 60% (`Warning`) / >= 80% (`Danger`) or condition contains `"Thunderstorm"` / `"Rain"` -> `weather-alert`
  - `TodayTempMax > 40` or `TodayTempMin < 20` (`<= 10` = `Danger`) -> `thermometer-alert`
  - `Humidity <= 25` (`<= 15` = `Danger`) -> `code-orange`
- `Models/SystemMetrics.cs`: `SystemMetricsSnapshot` (per-core CPU %, RAM/Swap bytes, CPU temp °C, `List<DiskUsage>`) and `DiskUsage` (`Name`, `MountPoint`, `Device`, `UsedBytes`, `TotalBytes`, `TemperatureCelsius`, `SmartStatus`, `HasSmartErrors`).
- `Models/MeteoconAssets.cs`: Thread-safe `ConcurrentDictionary<string, Bitmap>` cache reading `avares://Dashboard/Assets/Meteocons/png/{name}.png`. Also provides `ResolveWeatherIconName(baseIconName, isNight)` and `ResolveTimeIconName(hour)`.

### `Services/`
- `Services/CameraStreamService.cs`:
  - Runs an async loop launching `ffmpeg -loglevel warning -rtsp_transport tcp -analyzeduration 2000000 -probesize 2000000 -fflags nobuffer -flags low_delay -i "<url>" -an -vf scale=<w>:<h> -f rawvideo -pix_fmt bgra -`.
  - Reads raw BGRA frames into double-buffered `WriteableBitmap`s, copying pixels on `Dispatcher.UIThread` (`DispatcherPriority.Render`), emitting `OnFrameReceived`, `OnStatusChanged`, and `OnFpsUpdated`.
  - Auto-reconnects on stream exit/error (2s–3s delay). `Dispose()` cancels CTS and kills process tree (`proc.Kill(true)`).
- `Services/SolisApiClient.cs` & `Services/SolisAuthHelper.cs`:
  - Implements SolisCloud HMAC-SHA1 request signing (`Authorization: API <KeyId>:<Base64(HMACSHA1(stringToSign))>`, `Content-MD5`, GMT `Date`).
  - **Auth quirk:** HTTP header `Content-Type` is `application/json;charset=UTF-8`, whereas the signed string uses `application/json`.
  - Endpoints: `/v1/api/inverterList` (auto-resolves SN by `InverterModel` if `InverterSn` is empty), `/v1/api/inverterDetail`, `/v1/api/inverterDay`.
- `Services/SolarDbContext.cs` & `Services/SolarHistoryService.cs`:
  - SQLite database file: `Path.Combine(AppContext.BaseDirectory, "solar_history.db")`.
  - Hosts `DbSet<SolarHistoryRecord>` and `DbSet<DuolingoHistoryRecord>`.
  - Calls `db.Database.EnsureCreated()` on initialization (no EF migrations).
  - `SaveOrUpdateTodayRecordAsync`: upserts the row for `"yyyy-MM-dd"`. `GetRecordByDateAsync` / `GetStoredDatesAsync` read history.
- `Services/DuolingoApiClient.cs` & `Services/DuolingoHistoryService.cs`:
  - Queries `https://www.duolingo.com/2017-06-30/users?username={username}`, matches configured `CourseTitle` against `courses[].title` (case-insensitive), and extracts `streakData.currentStreak.length` (fallback `streak`), course XP, and profile `picture` URL (cached in-memory `Bitmap` via `GetAvatarBitmapAsync` probing `/large`, `/medium`, or direct URL).
  - `DuolingoHistoryService` creates `DuolingoHistoryRecords` via `CREATE TABLE IF NOT EXISTS` (safe for pre-existing `solar_history.db`), saves today's `FirstSeenXp`/`LatestXp`, and computes both today's XP (`currentXp - yesterday.LatestXp`, falling back to `currentXp - today.FirstSeenXp` on Day 1) and yesterday's XP (`yesterday.LatestXp - dayBeforeYesterday.LatestXp`, or `null` if either day is missing).
- `Services/IWeatherService.cs`, `Services/WeatherServiceFactory.cs`, `Services/OpenMeteoService.cs`, `Services/OpenWeatherService.cs`:
  - `WeatherServiceFactory.Create(settings)` returns `OpenWeatherService` when `Provider == "OpenWeather"`, otherwise `OpenMeteoService`.
  - Both fetch current weather + 3-day forecast + next 24h precipitation probability and run `WeatherAlertEvaluator.EvaluateAlerts`.
  - Note: `OpenMeteoService` sets `LocationName = "Cuiabá"` and checks night hours as `< 6 || >= 18`.
- `Services/SystemMonitorService.cs`:
  - **CPU %:** Delta calculation from `/proc/stat` (`cpu0`, `cpu1`, ...).
  - **Memory/Swap:** Parsed from `/proc/meminfo` (`MemTotal`, `MemAvailable`, `SwapTotal`, `SwapFree`).
  - **CPU Temp:** Scans `/sys/class/hwmon` and `/sys/class/thermal`, prioritizing CPU drivers (`coretemp`, `k10temp`, `zenpower`, etc.) and CPU labels (`package`, `core`, `tctl`, `tdie`, etc.), filtering out NVMe/GPU/WiFi/battery/`acpitz`/`pch`, and returning the maximum reading.
  - **Disks & S.M.A.R.T.:** Uses `DriveInfo.GetDrives()` (excluding `/sys`, `/snap`, `/var/lib/snapd`, `/dev`, `/run`, `/proc`), resolves mount points via `/proc/mounts` -> symlinks -> `loop` backing files -> `dm-*/mapper/` slaves -> physical block device (`/dev/nvme0n1`, `/dev/sda`, etc.), then executes `smartctl -j -A -H <device>` with a **5-minute per-device cache**.
- `Services/DisplayPowerManagementService.cs`:
  - On Linux only, once per hour transition, runs `xset dpms force off` during `[StandbyStartHour, StandbyEndHour)` (supports overnight wrap like `23` to `6`) and `xset dpms force on` at `StandbyEndHour`.

### `ViewModels/`
- `ViewModels/MainWindowViewModel.cs`:
  - Central ViewModel (`ObservableObject`, `IDisposable`). Holds all dashboard state, commands, collections (`WeatherAlerts`, `ForecastDays`, `CpuCores`, `SystemDisks`, `_solarGenerationValues`), and `LiveChartsCore` axes/series.
  - **5 `DispatcherTimer` loops:**
    1. `_clockTimer` (1s): updates `CurrentTimeText`, uptime/GC memory/thread count, `SystemMonitorService` snapshot, Solis local clock & time-of-day icon, `DisplayPowerManagementService`, and triggers burn-in protection when `now.Minute % 10 == 0` (3 repeats at `:00`, 1 repeat every other 10m mark).
    2. `_weatherTimer` (30m): calls `FetchWeatherAsync()` (falls back to `OpenMeteoService` on failure when configured with another provider; default fallback coordinates `-15.5989, -56.0949`).
    3. `_solisTimer` (5m): calls `RefreshSolisCoreAsync()` only when `IsSolisRefreshWindow()` (`06:00 <= localTime < 18:00`). Also runs once immediately on `LoadConfiguration()`. Saves today's data to SQLite and refreshes `_availableSolarDates`.
    4. `_duolingoTimer` (1m check against `_lastDuolingoRefreshAt`): calls `RefreshDuolingoAsync()` every `RefreshMinutes` (60m) before `EveningStartHour` (18h) and every `EveningRefreshMinutes` (10m) from 18h onward, persisting daily XP in SQLite.
    5. `_solarPulseTimer` (30ms): computes sinusoidal opacity for active solar bar (`IsSolarProgressAnimated` when `state == 1 && pac > 50`) and flashing red temperatures (`> 59°C` for CPU/inverter/disks; `> 80°C` for IGBT).
  - **Solar chart & progress constants:** `ChartStartHour = 6`, `ChartEndHour = 18`, `ChartMaxPowerWatts = 6000`, `SolarGenerationTargetKwh = 33`, `SolarGenerationDisplayMaxKwh = 40`. Tracks `SolisFirst6KwText` and `SolisLast6KwText`.
  - **History navigation:** `NavigatePreviousSolarDayCommand` / `NavigateNextSolarDayCommand` load past SQLite snapshots into the Solis panel and chart (`IsViewingHistoricalSolarData = true`).
  - **Burn-in protection (`ExecuteBurnInProtectionAsync`):** Reconnects enabled cameras seamlessly (`ReconnectSeamlessly()`), then cycles: 600ms color inversion overlay -> 400ms solid white -> 400ms solid black.
- `ViewModels/CameraViewModel.cs`:
  - Wraps `CameraStreamService`. Computes `TargetWidth` from `TargetHeight * 16 / 9` (rounded to even dimensions, min width 320) and dynamically updates `ViewWidth` from received frame aspect ratio when in dual view.
  - **Dual vs Fullscreen stream switching (`UpdateViewHeight(bool isDualView)`):**
    - Dual view -> uses `SubStreamUrl` (resolves `subtype=1` or `/102`) at `TargetWidth x TargetHeight`.
    - Expanded/Fullscreen view -> uses `MainStreamUrl` (resolves `subtype=0` or `/101`) at `1920 x 1080`.
  - **Seamless reconnect (`ReconnectSeamlessly()`):** Starts a second `CameraStreamService` in parallel and only disposes the old stream once the new stream delivers its first frame (15s timeout).
  - Commands: `TogglePlayCommand`, `ReconnectCommand`, `ToggleExpandCommand`, `SaveSnapshotCommand` (saves PNG to `SpecialFolder.MyPictures`).
- `ViewModels/SystemMetricViewModels.cs`: `CpuUsageViewModel` and `DiskUsageViewModel`.
- `ViewModels/DuolingoUserViewModel.cs`: Observable card state per configured Duolingo profile (`DisplayName`, `UsernameText`, `InitialsText`, `AvatarBitmap`, `HasAvatar`, `CourseTitle`, `IsUsaFlag`, `IsSpainFlag`, `StreakText`, `StreakColor`, `CurrentXpText`, `DailyXpDiffText`, `DailyXpSubtitle`, `DailyXpColor`, `YesterdayXpDiffText`, `YesterdayXpSubtitle`, `YesterdayXpColor`, error state).
- `ViewModels/UsageBarPalette.cs`:
  - `UsageBarPalette`: `<=20` Blue (`#38BDF8`), `<=40` Green (`#4ADE80`), `<=60` Yellow (`#FACC15`), `<=80` Orange (`#F97316`), `>80` Red (`#EF4444`); `IsCritical >= 91`.
  - `TemperaturePalette`: Normal (`<=30` Blue, `<=39` Green, `<=45` Yellow, `<=52` Orange, `>52` Red, flashing `>59`); IGBT (`<=50` Green, `<=60` Yellow, `>60` Red, flashing `>80`).
- `ViewModels/ViewModelBase.cs` & `ViewModels/MainViewModel.cs`: Unused Avalonia template artifacts.

### `Views/`
- `Views/MainWindow.axaml`:
  - Window `1280x720` (`MinWidth=900`, `MinHeight=600`, tuned to fit 720p screens without vertical overflow), background `#0B0E14`.
  - **Dual View (`IsDualView == true`):** `7*, 6, 3*` grid:
    - Left (70%): Top row has `PrimaryCamera` (`CameraView`) + Weather panel (`Height` bound to `PrimaryCamera.ViewHeight`, shows °F primary + °C secondary, Feels Like, Wind, Humidity, Rain 24h, Today High/Low, 3-day `UniformGrid`, Alert banner). Middle has Solar Data panel (KPIs, dual-layer 0–40 kWh `ProgressBar`, PV1/PV2/AC/IGBT cards, `1st/Last >= 6 kW`, date navigator `<` `>`, compact local date/time, `LiveChartsCore` `CartesianChart` with `MinHeight="168"`). Bottom has Duolingo Profiles panel (`IsDuolingoVisible`, up to 3 compact user cards in `UniformGrid`, showing 24px avatar, country flag, streak, course XP, today's XP, and yesterday's XP in a single 4-column row).
    - Right (30%): `SecondaryCamera` (`CameraView`) + System Monitor panel (CPU temp + per-core bars, Memory, Swap, Disks list with temperature & S.M.A.R.T. status).
  - **Expanded View (`IsDualView == false`):** Full-area `CameraView` bound to `FocusedCamera`.
  - **Top Z-Index Overlays (`9998`, `9999`):** Burn-in inversion (`#EEFFFFFF`) and solid flash (`BurnInOverlayColor`).
- `Views/MainWindow.axaml.cs`: Global tunnel input handlers:
  - `Alt + Enter` or Double-Click: toggle window `FullScreen`.
  - Right-Click or single `ESC`: exit `FullScreen`.
  - Double `ESC` (within `1000ms`): close window.
- `Views/CameraView.axaml` / `CameraView.axaml.cs`: Renders `CurrentFrame` (or offline/error placeholder with `ReconnectCommand`) and a hover-revealed bottom-right "Full Screen" button (`ToggleExpandCommand`).

---

## 3. Key Architectural Conventions & Gotchas

1. **Always check `MainWindowViewModel` first for logic changes:** Almost all timers, bindings, formatting, and orchestration live in `ViewModels/MainWindowViewModel.cs`.
2. **Thread safety with Avalonia UI:** Background loops (`CameraStreamService`, timers/tasks) must marshal UI updates onto `Dispatcher.UIThread` (`Post` or `InvokeAsync`).
3. **SQLite schema changes:** `SolarDbContext` uses `Database.EnsureCreated()`, NOT EF Core Migrations. Adding or altering columns on `SolarHistoryRecord` requires either deleting `solar_history.db` or adding explicit `ALTER TABLE` SQL.
4. **MVVM Source Generators:** ViewModels use `CommunityToolkit.Mvvm` `[ObservableProperty]` and `[RelayCommand]`. Note `MainWindowViewModel` uses private `_camelCase` backing fields, whereas `MainViewModel` uses partial properties.
5. **Dual-stream RTSP URL rewriting:** `CameraViewModel` automatically converts Dahua (`subtype=0/1`) and Hikvision (`/101`, `/102`) URLs unless `SubStreamRtspUrl` is explicitly set in `appsettings.json`.
6. **Hardcoded domain defaults:**
   - Solar target: `33 kWh` (`SolarGenerationTargetKwh`), chart max `6000 W` (`ChartMaxPowerWatts`), window `6h–18h`.
   - Weather default fallback location: `Cuiabá` (`-15.5989, -56.0949`).
   - UI language is mixed English (panel labels) and Portuguese (some status texts, tooltips, `README.md`, comments).

---

## 4. Common Modification Guides

- **Add a new configuration key:** Add property to `Models/AppConfig.cs` -> read it in `MainWindowViewModel.LoadConfiguration()` -> document in `appsettings.json` (do not commit secrets).
- **Change weather alerts or providers:** Edit `WeatherAlertEvaluator.EvaluateAlerts` in `Models/WeatherData.cs` or implement `IWeatherService` and wire it in `Services/WeatherServiceFactory.cs`.
- **Adjust solar targets, chart range, or polling window:** Update constants `ChartStartHour`, `ChartEndHour`, `ChartMaxPowerWatts`, `SolarGenerationTargetKwh`, `SolarGenerationDisplayMaxKwh` in `ViewModels/MainWindowViewModel.cs` (and `Maximum="40"` in `Views/MainWindow.axaml` if `SolarGenerationDisplayMaxKwh` changes).
- **Adjust temperature/usage thresholds:** Edit `ViewModels/UsageBarPalette.cs`.
- **Keep this skill current:** Whenever you add/rename/delete files, change models, alter timers, or add dependencies, update `.agents/skills/dashboard-project-context/SKILL.md` before finishing your task.
