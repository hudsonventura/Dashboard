using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dashboard.Models;
using Dashboard.Services;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Extensions.Configuration;
using SkiaSharp;

namespace Dashboard.ViewModels;

public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private const double ChartStartHour = 6;
    private const double ChartEndHour = 18;
    private const double ChartMaxPowerWatts = 6000;
    private const int SolarGenerationTargetKwh = 33;
    private const int SolarGenerationDisplayMaxKwh = 40;
    private static readonly SKColor SolarAccent = SKColor.Parse("#F59E0B");
    private static readonly SKColor ChartGrid = SKColor.Parse("#334155");
    [ObservableProperty]
    private string _title = "RTSP Camera Monitor & Dashboard";

    [ObservableProperty]
    private CameraViewModel? _primaryCamera;

    [ObservableProperty]
    private CameraViewModel? _secondaryCamera;

    [ObservableProperty]
    private CameraViewModel? _focusedCamera;

    [ObservableProperty]
    private bool _isDualView = true;

    [ObservableProperty]
    private string _currentTimeText = string.Empty;

    [ObservableProperty]
    private bool _isCamerasEnabled = true;

    [ObservableProperty]
    private string _configStatusMessage = string.Empty;

    // SOLIS PANEL PROPERTIES (70% Left Field)
    [ObservableProperty]
    private string _solisApiUrlText = "https://www.soliscloud.com:13333";

    [ObservableProperty]
    private string _solisKeyIdText = "1300386381677723412";

    [ObservableProperty]
    private string _solisInverterModelText = "S6-GR1P6K-S";

    [ObservableProperty]
    private string _solisCurrencyText = "BRL (R$)";

    [ObservableProperty]
    private string _solisTimeZoneText = "GMT -3";

    [ObservableProperty]
    private string _solisInverterSnText = "-";

    [ObservableProperty]
    private string _solisStateText = "Not checked";

    [ObservableProperty]
    private string _solisEnergyTodayText = "-";

    [ObservableProperty]
    private string _solisGenerationProgressText = "Target: 33 kWh (100%)";

    [ObservableProperty]
    private string _solisPowerText = "-";

    [ObservableProperty]
    private string _solisTemperatureText = "-";

    [ObservableProperty]
    private string _solisTemperatureColor = "#94A3B8";

    [ObservableProperty]
    private double _solisTemperatureOpacity = 1.0;

    [ObservableProperty]
    private double? _rawSolisTemperatureCelsius;

    [ObservableProperty]
    private string _solisPv1PowerText = "-";

    [ObservableProperty]
    private string _solisPv1DetailText = "-";

    [ObservableProperty]
    private string _solisPv2PowerText = "-";

    [ObservableProperty]
    private string _solisPv2DetailText = "-";

    [ObservableProperty]
    private string _solisAcCurrentText = "-";

    [ObservableProperty]
    private string _solisIgbtTemperatureText = "-";

    [ObservableProperty]
    private string _solisIgbtTemperatureColor = "#94A3B8";

    [ObservableProperty]
    private double _solisIgbtTemperatureOpacity = 1.0;

    [ObservableProperty]
    private double? _rawSolisIgbtTemperatureCelsius;

    [ObservableProperty]
    private string _solisLastUpdatedText = "-";

    [ObservableProperty]
    private string _solisErrorMessage = string.Empty;

    [ObservableProperty]
    private bool _isSolisLoading;

    // SOLAR HISTORY / MEMORY PROPERTIES
    private readonly SolarHistoryService _solarHistoryService = new();

    [ObservableProperty]
    private string _solisSelectedDateText = DateTime.Now.ToString("dd/MM/yyyy");

    [ObservableProperty]
    private string _currentSolarDateKey = DateTime.Now.ToString("yyyy-MM-dd");

    [ObservableProperty]
    private bool _canNavigatePreviousSolarDay;

    [ObservableProperty]
    private bool _canNavigateNextSolarDay;

    [ObservableProperty]
    private bool _isViewingHistoricalSolarData;

    private List<string> _availableSolarDates = new();

    [ObservableProperty]
    private string _solisFirst6KwText = "—";

    [ObservableProperty]
    private string _solisLast6KwText = "—";

    [ObservableProperty]
    private string _solisLocalDateText = "-";

    [ObservableProperty]
    private string _solisLocalTimeText = "-";

    // WEATHER PANEL PROPERTIES (30% Right Field - Middle)
    [ObservableProperty]
    private string _weatherProviderText = "OpenMeteo";

    [ObservableProperty]
    private string _weatherLocationText = "Cuiabá - MT";

    [ObservableProperty]
    private string _weatherCurrentTempText = "-- °C";

    [ObservableProperty]
    private string _weatherCurrentTempFahrenheitText = "-- °F";

    [ObservableProperty]
    private string _weatherCurrentTempCelsiusText = "(-- °C)";

    [ObservableProperty]
    private string _weatherFeelsLikeText = "-- °F (-- °C)";

    [ObservableProperty]
    private string _weatherFeelsLikeFahrenheitText = "-- °F";

    [ObservableProperty]
    private string _weatherFeelsLikeCelsiusText = "(-- °C)";

    [ObservableProperty]
    private string _weatherWindSpeedText = "-- km/h";

    [ObservableProperty]
    private string _weatherCurrentHumidityText = "-- %";

    [ObservableProperty]
    private string _weatherTodayMaxText = "-- °C";

    [ObservableProperty]
    private string _weatherTodayMinText = "-- °C";

    [ObservableProperty]
    private string _weatherPrecipitationProbabilityText = "-- %";

    [ObservableProperty]
    private string _weatherConditionText = "Loading...";

    [ObservableProperty]
    private Bitmap _weatherIcon = MeteoconAssets.GetBitmap("clear-day");

    [ObservableProperty]
    private Bitmap _solisTimeIcon = MeteoconAssets.GetBitmap("time-morning");

    [ObservableProperty]
    private string _weatherLastUpdatedText = "Updating...";

    [ObservableProperty]
    private string _weatherErrorMessage = string.Empty;

    [ObservableProperty]
    private bool _isWeatherLoading;

    [ObservableProperty]
    private bool _hasWeatherAlerts;

    [ObservableProperty]
    private WeatherAlert? _primaryWeatherAlert;

    [ObservableProperty]
    private bool _isBurnInOverlayVisible;

    [ObservableProperty]
    private string _burnInOverlayColor = "#FFFFFF";

    [ObservableProperty]
    private bool _isColorsInverted;

    [ObservableProperty]
    private double _solarGreenProgressValue;

    [ObservableProperty]
    private double _solarTotalProgressValue;

    [ObservableProperty]
    private bool _isSolarProgressAnimated;

    [ObservableProperty]
    private double _solarProgressOpacity = 1.0;

    public double WeatherPanelIconSize => 50;
    public double WeatherHeaderIconSize => 18;
    public double WeatherForecastIconSize => 22;
    public double WeatherInfoIconSize => 24;
    public double SolisTimeIconSize => 22;

    public ObservableCollection<WeatherAlert> WeatherAlerts { get; } = new();
    public ObservableCollection<DailyForecast> ForecastDays { get; } = new();

    // SYSTEM MONITOR PROPERTIES (30% Right Field - Bottom)
    [ObservableProperty]
    private string _sysMemoryText = "0 MB";

    [ObservableProperty]
    private string _sysUptimeText = "00:00:00";

    [ObservableProperty]
    private string _sysThreadsText = "0 Threads";

    [ObservableProperty]
    private string _sysMemoryUsageText = "--";

    [ObservableProperty]
    private double _sysMemoryUsage;

    [ObservableProperty]
    private string _sysMemoryBarColor = UsageBarPalette.Blue;

    [ObservableProperty]
    private bool _isMemoryCritical;

    [ObservableProperty]
    private string _sysSwapUsageText = "--";

    [ObservableProperty]
    private double _sysSwapUsage;

    [ObservableProperty]
    private string _sysCpuTemperatureText = "N/D";

    [ObservableProperty]
    private string _sysCpuTemperatureColor = "#38BDF8";

    [ObservableProperty]
    private double _sysCpuTemperatureOpacity = 1.0;

    [ObservableProperty]
    private double? _rawCpuTemperatureCelsius;

    [ObservableProperty]
    private double _flashingTempOpacity = 1.0;

    public ObservableCollection<CpuUsageViewModel> CpuCores { get; } = new();
    public ObservableCollection<DiskUsageViewModel> SystemDisks { get; } = new();

    // DUOLINGO PANEL PROPERTIES
    [ObservableProperty]
    private bool _isDuolingoVisible;

    [ObservableProperty]
    private bool _isDuolingoLoading;

    [ObservableProperty]
    private string _duolingoLastUpdatedText = "-";

    [ObservableProperty]
    private string _duolingoErrorMessage = string.Empty;

    [ObservableProperty]
    private int _duolingoColumnCount = 1;

    public ObservableCollection<DuolingoUserViewModel> DuolingoUsers { get; } = new();

    private WeatherSettings _weatherSettings = new();
    private DisplayPowerSettings _displayPowerSettings = new();
    private DuolingoSettings _duolingoSettings = new();
    private readonly SystemMonitorService _systemMonitorService = new();
    private readonly DisplayPowerManagementService _displayPowerService = new();
    private readonly DuolingoHistoryService _duolingoHistoryService = new();
    private readonly DuolingoApiClient _duolingoClient = new();
    private SolisSettings _solisSettings = new();
    private SolisApiClient? _solisClient;
    private string? _inverterSn;
    private readonly ObservableCollection<ObservablePoint> _solarGenerationValues = new();

    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _weatherTimer;
    private readonly DispatcherTimer _solisTimer;
    private readonly DispatcherTimer _duolingoTimer;
    private readonly DispatcherTimer _solarPulseTimer;
    private readonly DateTime _startTime = DateTime.Now;
    private DateTime _lastBurnInTriggerTime = DateTime.MinValue;
    private DateTime _lastDuolingoRefreshAt = DateTime.MinValue;
    private bool _isExecutingBurnIn;

    public MainWindowViewModel()
    {


        // Clock timer (updates time & system metrics every 1s)
        _clockTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _clockTimer.Tick += OnClockTick;
        _clockTimer.Start();

        // Weather timer (updates weather every 30 minutes)
        _weatherTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(30)
        };
        _weatherTimer.Tick += async (s, e) => await FetchWeatherAsync();

        _solisTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(5)
        };
        _solisTimer.Tick += async (s, e) =>
        {
            if (IsSolisRefreshWindow())
                await RefreshSolisCoreAsync();
        };

        _duolingoTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(1)
        };
        _duolingoTimer.Tick += async (s, e) =>
        {
            if (!IsDuolingoVisible || IsDuolingoLoading)
                return;

            DateTime now = DateTime.Now;
            if (now - _lastDuolingoRefreshAt >= GetDuolingoRefreshInterval(now))
                await RefreshDuolingoAsync();
        };

        // Run anti-burn-in action immediately upon app startup
        Dispatcher.UIThread.Post(async () => await ExecuteBurnInProtectionAsync(1));

        // Fast pulse timer for solar generation progress animation and high temp flashing (> 59 °C)
        _solarPulseTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(30)
        };
        _solarPulseTimer.Tick += (s, e) =>
        {
            double timeMs = DateTime.Now.TimeOfDay.TotalMilliseconds;

            if (IsSolarProgressAnimated)
            {
                double phase = (timeMs / 400.0) % (2 * Math.PI);
                SolarProgressOpacity = 0.625 + 0.375 * Math.Sin(phase);
            }
            else
            {
                SolarProgressOpacity = 1.0;
            }

            // High temperature flashing red pulse (> 59 °C)
            double tempPhase = (timeMs / 200.0) % (2 * Math.PI);
            FlashingTempOpacity = 0.625 + 0.375 * Math.Sin(tempPhase);

            SysCpuTemperatureOpacity = TemperaturePalette.IsFlashing(RawCpuTemperatureCelsius) ? FlashingTempOpacity : 1.0;
            SolisTemperatureOpacity = TemperaturePalette.IsFlashing(RawSolisTemperatureCelsius) ? FlashingTempOpacity : 1.0;
            SolisIgbtTemperatureOpacity = TemperaturePalette.IsIgbtFlashing(RawSolisIgbtTemperatureCelsius) ? FlashingTempOpacity : 1.0;

            foreach (var disk in SystemDisks)
            {
                disk.TemperatureOpacity = TemperaturePalette.IsFlashing(disk.RawTemperatureCelsius) ? FlashingTempOpacity : 1.0;
            }
        };
        _solarPulseTimer.Start();

        SolarChartSeries =
        [
            new LineSeries<ObservablePoint>
            {
                Name = "Potência",
                Values = _solarGenerationValues,
                Fill = new SolidColorPaint(SolarAccent.WithAlpha(72)),
                Stroke = new SolidColorPaint(SolarAccent, 1f),
                GeometrySize = 0,
                GeometryStroke = null,
                GeometryFill = null,
                LineSmoothness = 0.25
            }
        ];
        SolarChartXAxes =
        [
            new Axis
            {
                MinLimit = ChartStartHour,
                MaxLimit = ChartEndHour,
                MinStep = 1,
                Labeler = value => $"{value:0}h",
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#94A3B8")),
                SeparatorsPaint = new SolidColorPaint(ChartGrid),
                TextSize = 10
            }
        ];
        SolarChartYAxes =
        [
            new Axis
            {
                MinLimit = 0,
                MaxLimit = ChartMaxPowerWatts,
                MinStep = 1000,
                Labeler = value => value == 0 ? "0 W" : $"{value / 1000d:0} kW",
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#94A3B8")),
                SeparatorsPaint = new SolidColorPaint(ChartGrid),
                TextSize = 10
            }
        ];
        ApplySolarGenerationProgress(0, 0, 0);

        LoadConfiguration();
        _ = InitializeSolarHistoryAsync();
    }

    public ISeries[] SolarChartSeries { get; }
    public Axis[] SolarChartXAxes { get; }
    public Axis[] SolarChartYAxes { get; }
    public ObservableCollection<SolarProgressSegment> SolarGenerationProgressSegments { get; } = new();

    private void OnClockTick(object? sender, EventArgs e)
    {
        DateTime now = DateTime.Now;
        CurrentTimeText = now.ToString("HH:mm:ss - dd/MM/yyyy");

        // Synchronize burn-in protection with system clock (0, 10, 20, 30, 40, 50 mins)
        CheckAndTriggerBurnIn(now);

        // Update real system monitor metrics
        TimeSpan uptime = now - _startTime;
        SysUptimeText = $"{uptime.Hours:D2}:{uptime.Minutes:D2}:{uptime.Seconds:D2}";

        long memoryBytes = GC.GetTotalMemory(false);
        SysMemoryText = $"{memoryBytes / (1024.0 * 1024.0):F1} MB";

        using (var process = Process.GetCurrentProcess())
        {
            SysThreadsText = $"{process.Threads.Count} Threads";
        }

        UpdateSystemMetrics();
        UpdateSolisClock();
        _displayPowerService.ProcessSchedule(_displayPowerSettings, now);
    }

    private void CheckAndTriggerBurnIn(DateTime now)
    {
        if (now.Minute % 10 == 0)
        {
            if (_lastBurnInTriggerTime.Hour != now.Hour || _lastBurnInTriggerTime.Minute != now.Minute)
            {
                _lastBurnInTriggerTime = now;
                int repeatCount = (now.Minute == 0) ? 3 : 1;
                _ = ExecuteBurnInProtectionAsync(repeatCount);
            }
        }
    }

    private void UpdateSystemMetrics()
    {
        try
        {
            SystemMetricsSnapshot snapshot = _systemMonitorService.GetSnapshot();
            UpdateCpuCores(snapshot);

            SysMemoryUsage = ToPercentage(snapshot.MemoryUsedBytes, snapshot.MemoryTotalBytes);
            SysMemoryUsageText = FormatUsage(snapshot.MemoryUsedBytes, snapshot.MemoryTotalBytes);
            SysMemoryBarColor = UsageBarPalette.ForPercent(SysMemoryUsage);
            IsMemoryCritical = UsageBarPalette.IsCritical(SysMemoryUsage);
            SysSwapUsage = ToPercentage(snapshot.SwapUsedBytes, snapshot.SwapTotalBytes);
            SysSwapUsageText = FormatUsage(snapshot.SwapUsedBytes, snapshot.SwapTotalBytes);
            RawCpuTemperatureCelsius = snapshot.CpuTemperatureCelsius;
            if (snapshot.CpuTemperatureCelsius is double temperature)
            {
                SysCpuTemperatureText = $"{temperature:F1} °C";
                SysCpuTemperatureColor = TemperaturePalette.ForCelsius(temperature);
            }
            else
            {
                SysCpuTemperatureText = "N/D";
                SysCpuTemperatureColor = "#94A3B8";
            }

            while (SystemDisks.Count < snapshot.Disks.Count)
                SystemDisks.Add(new DiskUsageViewModel());

            while (SystemDisks.Count > snapshot.Disks.Count)
                SystemDisks.RemoveAt(SystemDisks.Count - 1);

            for (var index = 0; index < snapshot.Disks.Count; index++)
            {
                DiskUsage disk = snapshot.Disks[index];
                DiskUsageViewModel item = SystemDisks[index];
                var usage = ToPercentage(disk.UsedBytes, disk.TotalBytes);

                item.MountPoint = disk.MountPoint;
                item.Device = disk.Device;
                string mountPath = string.IsNullOrWhiteSpace(disk.Name) ? disk.MountPoint : disk.Name;
                item.Name = !string.IsNullOrWhiteSpace(disk.Device) ? $"{mountPath} ({disk.Device})" : mountPath;
                item.Usage = usage;
                item.UsageText = FormatUsage(disk.UsedBytes, disk.TotalBytes);
                item.BarColor = UsageBarPalette.ForPercent(usage);
                item.IsCritical = UsageBarPalette.IsCritical(usage);
                item.RawTemperatureCelsius = disk.TemperatureCelsius;
                item.TemperatureText = disk.TemperatureCelsius is double diskTemperature ? $"Temp. {diskTemperature:F0} °C" : "Temp. N/D";
                item.TemperatureColor = TemperaturePalette.ForCelsius(disk.TemperatureCelsius);
                item.SmartStatusText = disk.SmartStatus;
                item.SmartStatusColor = disk.HasSmartErrors ? "#FB7185" :
                    disk.SmartStatus == "S.M.A.R.T. OK" ? "#4ADE80" : "#94A3B8";
            }
        }
        catch
        {
            // Métricas do host não devem interromper o dashboard.
        }
    }

    private void UpdateCpuCores(SystemMetricsSnapshot snapshot)
    {
        while (CpuCores.Count < snapshot.CpuUsagePercentages.Count)
            CpuCores.Add(new CpuUsageViewModel($"CPU {CpuCores.Count}"));

        while (CpuCores.Count > snapshot.CpuUsagePercentages.Count)
            CpuCores.RemoveAt(CpuCores.Count - 1);

        for (int index = 0; index < snapshot.CpuUsagePercentages.Count; index++)
            CpuCores[index].Update(snapshot.CpuUsagePercentages[index]);
    }

    private static double ToPercentage(long used, long total) => total > 0 ? Math.Clamp(used * 100d / total, 0, 100) : 0;

    private static string FormatUsage(long used, long total) => total > 0
        ? $"{FormatBytes(used)} / {FormatBytes(total)} ({ToPercentage(used, total):F0}%)"
        : "N/A";

    private static string FormatBytes(long bytes) => bytes >= 1024L * 1024 * 1024
        ? $"{bytes / (1024d * 1024 * 1024):F2} GiB"
        : $"{bytes / (1024d * 1024):F0} MiB";

    [RelayCommand]
    public void LoadConfiguration()
    {
        try
        {
            string basePath = AppContext.BaseDirectory;
            string configPath = Path.Combine(basePath, "appsettings.json");

            if (!File.Exists(configPath))
            {
                configPath = Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");
            }

            if (!File.Exists(configPath))
            {
                ConfigStatusMessage = "appsettings.json file not found!";
                return;
            }

            var builder = new ConfigurationBuilder()
                .SetBasePath(Path.GetDirectoryName(configPath)!)
                .AddJsonFile(Path.GetFileName(configPath), optional: false, reloadOnChange: true);

            var configRoot = builder.Build();
            var appConfig = new AppConfig();
            configRoot.Bind(appConfig);

            IsCamerasEnabled = appConfig.Cameras.Enabled;
            _weatherSettings = appConfig.Weather;
            _displayPowerSettings = appConfig.DisplayPower;
            _solisSettings = appConfig.Solis;
            UpdateSolisClock();

            // Load Solis details
            SolisApiUrlText = string.IsNullOrEmpty(appConfig.Solis.ApiUrl) ? "https://www.soliscloud.com:13333" : appConfig.Solis.ApiUrl;
            SolisKeyIdText = string.IsNullOrEmpty(appConfig.Solis.KeyId) ? "1300386381677723412" : appConfig.Solis.KeyId;
            SolisInverterModelText = string.IsNullOrEmpty(appConfig.Solis.InverterModel) ? "S6-GR1P6K-S" : appConfig.Solis.InverterModel;
            SolisCurrencyText = string.IsNullOrEmpty(appConfig.Solis.Currency) ? "BRL" : appConfig.Solis.Currency;
            SolisTimeZoneText = $"GMT {appConfig.Solis.TimeZone}";

            _solisTimer.Stop();
            _solisClient?.Dispose();
            _solisClient = null;
            _inverterSn = null;
            SolisErrorMessage = string.Empty;
            if (string.IsNullOrWhiteSpace(_solisSettings.ApiUrl) ||
                string.IsNullOrWhiteSpace(_solisSettings.KeyId) ||
                string.IsNullOrWhiteSpace(_solisSettings.KeySecret))
            {
                SolisStateText = "Incomplete configuration";
            }
            else
            {
                _solisClient = new SolisApiClient(_solisSettings);
                _solisTimer.Start();
                _ = RefreshSolisCoreAsync(); // Uma consulta inicial, inclusive fora da janela de geração.
            }

            // Load Weather settings
            WeatherProviderText = string.IsNullOrEmpty(appConfig.Weather.Provider) ? "OpenMeteo" : appConfig.Weather.Provider;
            WeatherLocationText = string.IsNullOrEmpty(appConfig.Weather.Timezone) ? "America/Cuiaba" : appConfig.Weather.Timezone;

            // Dispose existing camera stream services if reloading
            PrimaryCamera?.Dispose();
            SecondaryCamera?.Dispose();

            // Initialize Primary Camera (70% width left column, height 410px)
            var primaryItem = appConfig.Cameras.Primary;
            PrimaryCamera = new CameraViewModel(
                string.IsNullOrEmpty(primaryItem.Name) ? "Primary Camera" : primaryItem.Name,
                primaryItem.RtspUrl,
                primaryItem.Height > 0 ? primaryItem.Height : 410,
                primaryItem.SubStreamRtspUrl);

            PrimaryCamera.OnToggleExpandRequested += HandleCameraExpandRequested;

            // Initialize Secondary Camera (30% width right column, height 180px)
            var secondaryItem = appConfig.Cameras.Secondary;
            SecondaryCamera = new CameraViewModel(
                string.IsNullOrEmpty(secondaryItem.Name) ? "Secondary Camera" : secondaryItem.Name,
                secondaryItem.RtspUrl,
                secondaryItem.Height > 0 ? secondaryItem.Height : 180,
                secondaryItem.SubStreamRtspUrl);

            SecondaryCamera.OnToggleExpandRequested += HandleCameraExpandRequested;

            ConfigStatusMessage = "Configuration loaded successfully.";

            if (IsCamerasEnabled)
            {
                PrimaryCamera.StartStream();
                SecondaryCamera.StartStream();
            }

            // Fetch initial weather data & start 30-minute timer
            _weatherTimer.Stop();
            _weatherTimer.Start();
            _ = FetchWeatherAsync();

            // Load Duolingo settings & start refresh timer
            _duolingoSettings = appConfig.Duolingo ?? new DuolingoSettings();
            _duolingoTimer.Stop();
            DuolingoUsers.Clear();
            DuolingoErrorMessage = string.Empty;

            var configuredUsers = _duolingoSettings.Users
                .Where(u => !string.IsNullOrWhiteSpace(u.Username))
                .Take(3)
                .ToList();

            foreach (var userConfig in configuredUsers)
            {
                DuolingoUsers.Add(new DuolingoUserViewModel(userConfig.Username, userConfig.CourseTitle));
            }

            DuolingoColumnCount = Math.Clamp(DuolingoUsers.Count, 1, 3);
            IsDuolingoVisible = _duolingoSettings.Enabled && DuolingoUsers.Count > 0;

            if (IsDuolingoVisible)
            {
                _duolingoTimer.Interval = TimeSpan.FromMinutes(1);
                _duolingoTimer.Start();
                _ = RefreshDuolingoAsync();
            }
        }
        catch (Exception ex)
        {
            ConfigStatusMessage = $"Erro ao carregar appsettings.json: {ex.Message}";
        }
    }

    [RelayCommand]
    public async Task FetchWeatherAsync()
    {
        IsWeatherLoading = true;
        WeatherErrorMessage = string.Empty;

        try
        {
            IWeatherService weatherService = WeatherServiceFactory.Create(_weatherSettings);
            WeatherData data = await weatherService.GetWeatherAsync(
                _weatherSettings.Latitude != 0 ? _weatherSettings.Latitude : -15.5989,
                _weatherSettings.Longitude != 0 ? _weatherSettings.Longitude : -56.0949,
                _weatherSettings.Timezone);

            ApplyWeatherData(data, isFallback: false);
        }
        catch (Exception ex)
        {
            // If primary provider (e.g. OpenWeather without key) fails, attempt fallback to OpenMeteo
            if (!_weatherSettings.Provider.Equals("OpenMeteo", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var fallbackService = new OpenMeteoService();
                    WeatherData fallbackData = await fallbackService.GetWeatherAsync(
                        _weatherSettings.Latitude != 0 ? _weatherSettings.Latitude : -15.5989,
                        _weatherSettings.Longitude != 0 ? _weatherSettings.Longitude : -56.0949,
                        _weatherSettings.Timezone);

                    ApplyWeatherData(fallbackData, isFallback: true);
                    return;
                }
                catch { }
            }

            WeatherErrorMessage = $"Error fetching weather: {ex.Message}";
        }
        finally
        {
            IsWeatherLoading = false;
        }
    }

    private void ApplyWeatherData(WeatherData data, bool isFallback)
    {
        WeatherProviderText = isFallback ? $"{data.ProviderName} (Fallback)" : data.ProviderName;
        WeatherLocationText = data.LocationName;

        double tempC = data.Current.Temperature;
        double tempF = (tempC * 1.8) + 32.0;

        double feelsC = data.Current.FeelsLike;
        double feelsF = (feelsC * 1.8) + 32.0;

        WeatherCurrentTempText = $"{tempC:F1} °C";
        WeatherCurrentTempFahrenheitText = $"{tempF:F1}°F";
        WeatherCurrentTempCelsiusText = $"{tempC:F1} °C";
        WeatherFeelsLikeFahrenheitText = $"{feelsF:F1}°F";
        WeatherFeelsLikeCelsiusText = $"{feelsC:F1} °C";
        WeatherFeelsLikeText = $"{feelsF:F1}°F ({feelsC:F1} °C)";
        WeatherWindSpeedText = $"{data.Current.WindSpeedKmH:F0} km/h";
        WeatherCurrentHumidityText = $"{data.Current.Humidity}%";
        WeatherTodayMaxText = $"{data.TodayTempMax:F0} °C";
        WeatherTodayMinText = $"{data.TodayTempMin:F0} °C";
        WeatherPrecipitationProbabilityText = $"{data.MaxPrecipitationProbabilityNext24Hours}%";
        WeatherConditionText = data.Current.ConditionText;
        WeatherIcon = data.Current.Icon;
        WeatherLastUpdatedText = isFallback ? $"{data.LastUpdated:HH:mm} (Fallback)" : $"{data.LastUpdated:HH:mm}";

        ForecastDays.Clear();
        foreach (var day in data.Forecast)
        {
            ForecastDays.Add(day);
        }

        WeatherAlerts.Clear();
        foreach (var alert in data.Alerts)
        {
            WeatherAlerts.Add(alert);
        }

        HasWeatherAlerts = WeatherAlerts.Count > 0;
        PrimaryWeatherAlert = WeatherAlerts.FirstOrDefault();
    }

    [RelayCommand]
    public async Task TriggerBurnInProtectionAsync()
    {
        await ExecuteBurnInProtectionAsync(1);
    }

    public async Task ExecuteBurnInProtectionAsync(int repeatCount = 1)
    {
        if (_isExecutingBurnIn) return;
        _isExecutingBurnIn = true;

        try
        {
            // Reconnect cameras seamlessly when burn-in protection triggers
            if (IsCamerasEnabled)
            {
                PrimaryCamera?.ReconnectSeamlessly();
                SecondaryCamera?.ReconnectSeamlessly();
            }

            for (int i = 0; i < repeatCount; i++)
            {
                // Phase 1: Invert app colors for 600ms
                IsColorsInverted = true;
                await Task.Delay(600);

                // Phase 2: Flash solid White for 400ms
                IsColorsInverted = false;
                BurnInOverlayColor = "#FFFFFF";
                IsBurnInOverlayVisible = true;
                await Task.Delay(400);

                // Phase 3: Flash solid Black for 400ms
                BurnInOverlayColor = "#000000";
                await Task.Delay(400);

                // Phase 4: Restore normal display
                IsBurnInOverlayVisible = false;

                if (i < repeatCount - 1)
                {
                    await Task.Delay(200);
                }
            }
        }
        finally
        {
            _isExecutingBurnIn = false;
        }
    }

    [RelayCommand]
    public Task RefreshSolisAsync() => RefreshSolisCoreAsync();

    private async Task RefreshSolisCoreAsync()
    {
        if (_solisClient is null || IsSolisLoading)
            return;

        IsSolisLoading = true;
        SolisErrorMessage = string.Empty;
        SolisStateText = "Connecting to SolisCloud...";

        try
        {
            _inverterSn ??= await _solisClient.ResolveInverterSnAsync();
            var localNow = GetSolisLocalNow();
            var detailTask = _solisClient.GetInverterDetailAsync(_inverterSn);
            var dayTask = _solisClient.GetInverterDayAsync(
                _inverterSn,
                DateOnly.FromDateTime(localNow),
                _solisSettings.TimeZone);
            await Task.WhenAll(detailTask, dayTask);
            var detail = await detailTask;
            var dayPoints = await dayTask;

            SolisInverterSnText = _inverterSn;
            SolisInverterModelText = detail.ProductModel ?? detail.Model ?? SolisInverterModelText;
            SolisStateText = detail.State switch
            {
                1 => "Online",
                2 => "Offline",
                3 => "Alarm",
                _ => detail.State?.ToString() ?? "No status"
            };
            SolisEnergyTodayText = FormatUnit(detail.EToday, detail.ETodayStr ?? "kWh");
            ApplySolarGenerationProgress(detail.EToday, detail.Pac, detail.State);
            SolisPowerText = FormatUnit(detail.Pac, detail.PacStr ?? "W");
            SolisAcCurrentText = FormatUnit(detail.IAc1, detail.IAc1Str ?? "A");
            RawSolisTemperatureCelsius = detail.InverterTemperature;
            SolisTemperatureText = FormatUnit(detail.InverterTemperature, detail.InverterTemperatureUnit ?? "°C");
            SolisTemperatureColor = TemperaturePalette.ForCelsius(detail.InverterTemperature);

            var igbtTemp = GetIgbtTemperatureCelsius(detail);
            RawSolisIgbtTemperatureCelsius = igbtTemp;
            SolisIgbtTemperatureText = FormatUnit(igbtTemp, detail.InverterTemperatureUnit ?? "°C");
            SolisIgbtTemperatureColor = TemperaturePalette.ForIgbtCelsius(igbtTemp);
            SolisPv1PowerText = FormatUnit(detail.Pow1, detail.Pow1Str ?? "W");
            SolisPv1DetailText = $"{FormatUnit(detail.UPv1, detail.UPv1Str ?? "V")} · {FormatUnit(detail.IPv1, detail.IPv1Str ?? "A")}";
            SolisPv2PowerText = FormatUnit(detail.Pow2, detail.Pow2Str ?? "W");
            SolisPv2DetailText = $"{FormatUnit(detail.UPv2, detail.UPv2Str ?? "V")} · {FormatUnit(detail.IPv2, detail.IPv2Str ?? "A")}";
            SolisLastUpdatedText = detail.TimeStr ?? DateTime.Now.ToString("HH:mm:ss");
            ApplySolarDayPoints(dayPoints);

            // Salva/Atualiza o registro do dia de hoje no SQLite via Entity Framework
            var localTodayDate = DateOnly.FromDateTime(localNow);
            await _solarHistoryService.SaveOrUpdateTodayRecordAsync(
                localTodayDate,
                detail,
                dayPoints,
                SolisFirst6KwText,
                SolisLast6KwText,
                SolisStateText);

            await UpdateAvailableSolarDatesAsync();

            if (IsViewingHistoricalSolarData)
            {
                await LoadSolarDateAsync(CurrentSolarDateKey);
            }
        }
        catch (Exception ex)
        {
            SolisStateText = "Query error";
            SolisErrorMessage = $"Solis: {ex.Message}";
            IsSolarProgressAnimated = false;
        }
        finally
        {
            IsSolisLoading = false;
        }
    }

    [RelayCommand]
    public async Task NavigatePreviousSolarDayAsync()
    {
        int index = _availableSolarDates.IndexOf(CurrentSolarDateKey);
        if (index > 0)
        {
            string targetDateKey = _availableSolarDates[index - 1];
            await LoadSolarDateAsync(targetDateKey);
        }
    }

    [RelayCommand]
    public async Task NavigateNextSolarDayAsync()
    {
        int index = _availableSolarDates.IndexOf(CurrentSolarDateKey);
        if (index >= 0 && index < _availableSolarDates.Count - 1)
        {
            string targetDateKey = _availableSolarDates[index + 1];
            await LoadSolarDateAsync(targetDateKey);
        }
    }

    private async Task InitializeSolarHistoryAsync()
    {
        await UpdateAvailableSolarDatesAsync();
        string todayKey = DateOnly.FromDateTime(GetSolisLocalNow()).ToString("yyyy-MM-dd");
        CurrentSolarDateKey = todayKey;
        SolisSelectedDateText = FormatDateKeyForDisplay(todayKey);

        var todayRecord = await _solarHistoryService.GetRecordByDateAsync(todayKey);
        if (todayRecord != null)
        {
            await LoadSolarDateAsync(todayKey);
        }
        else
        {
            UpdateSolarNavigationState();
        }
    }

    private async Task UpdateAvailableSolarDatesAsync()
    {
        var stored = await _solarHistoryService.GetStoredDatesAsync();
        var localTodayKey = DateOnly.FromDateTime(GetSolisLocalNow()).ToString("yyyy-MM-dd");

        if (!stored.Contains(localTodayKey))
        {
            stored.Add(localTodayKey);
        }

        _availableSolarDates = stored.OrderBy(d => d).Distinct().ToList();
        UpdateSolarNavigationState();
    }

    private void UpdateSolarNavigationState()
    {
        int index = _availableSolarDates.IndexOf(CurrentSolarDateKey);
        if (index < 0 && _availableSolarDates.Count > 0)
        {
            CurrentSolarDateKey = _availableSolarDates[^1];
            index = _availableSolarDates.Count - 1;
        }

        CanNavigatePreviousSolarDay = index > 0;
        CanNavigateNextSolarDay = index >= 0 && index < _availableSolarDates.Count - 1;
    }

    private async Task LoadSolarDateAsync(string dateKey)
    {
        CurrentSolarDateKey = dateKey;
        SolisSelectedDateText = FormatDateKeyForDisplay(dateKey);

        string todayKey = DateOnly.FromDateTime(GetSolisLocalNow()).ToString("yyyy-MM-dd");
        IsViewingHistoricalSolarData = (dateKey != todayKey);

        var record = await _solarHistoryService.GetRecordByDateAsync(dateKey);
        if (record != null)
        {
            SolisEnergyTodayText = FormatUnit(record.EToday, record.ETodayStr ?? "kWh");
            SolisPowerText = IsViewingHistoricalSolarData ? "0 W" : FormatUnit(record.Pac, record.PacStr ?? "W");
            SolisAcCurrentText = FormatUnit(record.IAc1, record.IAc1Str ?? "A");

            RawSolisTemperatureCelsius = record.InverterTemperature;
            SolisTemperatureText = FormatUnit(record.InverterTemperature, record.InverterTemperatureUnit ?? "°C");
            SolisTemperatureColor = TemperaturePalette.ForCelsius(record.InverterTemperature);

            RawSolisIgbtTemperatureCelsius = record.IgbtTemperature;
            SolisIgbtTemperatureText = FormatUnit(record.IgbtTemperature, record.InverterTemperatureUnit ?? "°C");
            SolisIgbtTemperatureColor = TemperaturePalette.ForIgbtCelsius(record.IgbtTemperature);

            SolisPv1PowerText = FormatUnit(record.Pow1, record.Pow1Str ?? "W");
            SolisPv1DetailText = $"{FormatUnit(record.UPv1, record.UPv1Str ?? "V")} · {FormatUnit(record.IPv1, record.IPv1Str ?? "A")}";
            SolisPv2PowerText = FormatUnit(record.Pow2, record.Pow2Str ?? "W");
            SolisPv2DetailText = $"{FormatUnit(record.UPv2, record.UPv2Str ?? "V")} · {FormatUnit(record.IPv2, record.IPv2Str ?? "A")}";

            SolisStateText = IsViewingHistoricalSolarData
                ? (record.StateText != null ? $"{record.StateText} (Histórico)" : "Histórico")
                : (record.StateText ?? "Offline");
            SolisLastUpdatedText = record.LastUpdatedText ?? "-";

            List<InverterDayPoint> points = [];
            try
            {
                if (!string.IsNullOrWhiteSpace(record.DayPointsJson))
                {
                    points = System.Text.Json.JsonSerializer.Deserialize<List<InverterDayPoint>>(record.DayPointsJson) ?? [];
                }
            }
            catch { }

            ApplySolarDayPoints(points);
            ApplySolarGenerationProgress(record.EToday, IsViewingHistoricalSolarData ? 0 : record.Pac, IsViewingHistoricalSolarData ? 0 : record.State);
        }

        UpdateSolarNavigationState();
    }

    private static string FormatDateKeyForDisplay(string dateKey)
    {
        if (DateOnly.TryParse(dateKey, out var parsed))
            return parsed.ToString("dd/MM/yyyy");
        return dateKey;
    }

    private static string FormatUnit(double? value, string unit) =>
        value is null ? "-" : $"{value.Value:0.##} {unit}";

    private void ApplySolarGenerationProgress(double? energyToday, double? currentPowerWatts = 0, int? inverterState = 0)
    {
        var generatedKwh = Math.Max(0, energyToday ?? 0);
        var targetPercent = generatedKwh / SolarGenerationTargetKwh * 100d;
        SolisGenerationProgressText =
            $"{targetPercent:0}% of target ({SolarGenerationTargetKwh} kWh)";

        SolarGreenProgressValue = Math.Min(SolarGenerationTargetKwh, generatedKwh);
        SolarTotalProgressValue = Math.Min(SolarGenerationDisplayMaxKwh, generatedKwh);

        bool isOnline = inverterState == 1;
        double power = currentPowerWatts ?? 0;
        IsSolarProgressAnimated = isOnline && power > 50;
    }

    private void ApplySolarDayPoints(IEnumerable<InverterDayPoint> dayPoints)
    {
        var points = dayPoints
            .Where(point => point.Pac is not null && TryParseHourDecimal(ExtractHour(point.TimeStr), out var hour) &&
                            hour >= ChartStartHour && hour <= ChartEndHour)
            .Select(point => new
            {
                Time = ExtractHour(point.TimeStr),
                Hour = ParseHourDecimal(ExtractHour(point.TimeStr)),
                PowerWatts = Math.Max(0, point.Pac!.Value)
            })
            .OrderBy(point => point.Hour)
            .ToList();

        _solarGenerationValues.Clear();
        foreach (var point in points)
            _solarGenerationValues.Add(new ObservablePoint(point.Hour, Math.Min(ChartMaxPowerWatts, point.PowerWatts)));


        var atOrAbove6Kw = points.Where(point => point.PowerWatts >= ChartMaxPowerWatts).ToList();
        SolisFirst6KwText = atOrAbove6Kw.Count == 0 ? "—" : atOrAbove6Kw[0].Time;
        SolisLast6KwText = atOrAbove6Kw.Count == 0 ? "—" : atOrAbove6Kw[^1].Time;
    }

    private bool IsSolisRefreshWindow()
    {
        var currentTime = GetSolisLocalNow().TimeOfDay;
        return currentTime >= TimeSpan.FromHours(ChartStartHour) && currentTime < TimeSpan.FromHours(ChartEndHour);
    }

    private DateTime GetSolisLocalNow() => DateTime.UtcNow.AddHours(_solisSettings.TimeZone);

    private void UpdateSolisClock()
    {
        var localNow = GetSolisLocalNow();
        SolisLocalDateText = localNow.ToString("yyyy-MM-dd");
        SolisLocalTimeText = localNow.ToString("HH:mm:ss");
        SolisTimeIcon = MeteoconAssets.GetBitmap(MeteoconAssets.ResolveTimeIconName(localNow.Hour));
    }

    private static double? GetIgbtTemperatureCelsius(InverterDetail detail)
    {
        if (detail.IgbtTemperatureLimit.HasValue && detail.IgbtTemperatureLimit.Value < 85 && detail.IgbtTemperatureLimit.Value > -50)
        {
            return detail.IgbtTemperatureLimit.Value;
        }

        return detail.InverterTemperature;
    }

    private static string ExtractHour(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var time = parts.Length > 1 ? parts[^1] : parts[0];
        return time.Length >= 5 ? time[..5] : time;
    }

    private static bool TryParseHourDecimal(string value, out double hour)
    {
        hour = 0;
        if (!TimeOnly.TryParse(value, out var time))
            return false;

        hour = time.Hour + time.Minute / 60d + time.Second / 3600d;
        return true;
    }

    private static double ParseHourDecimal(string value)
    {
        return TryParseHourDecimal(value, out var hour) ? hour : 0;
    }

    private void HandleCameraExpandRequested(CameraViewModel camera)
    {
        if (camera.IsExpanded)
        {
            FocusedCamera = camera;
            IsDualView = false;

            PrimaryCamera?.UpdateViewHeight(false);
            SecondaryCamera?.UpdateViewHeight(false);

            if (camera == PrimaryCamera && SecondaryCamera != null)
                SecondaryCamera.IsExpanded = false;
            else if (camera == SecondaryCamera && PrimaryCamera != null)
                PrimaryCamera.IsExpanded = false;
        }
        else
        {
            FocusedCamera = null;
            IsDualView = true;

            PrimaryCamera?.UpdateViewHeight(true);
            SecondaryCamera?.UpdateViewHeight(true);
        }
    }

    [RelayCommand]
    public void RestoreDualView()
    {
        if (PrimaryCamera != null) PrimaryCamera.IsExpanded = false;
        if (SecondaryCamera != null) SecondaryCamera.IsExpanded = false;

        PrimaryCamera?.UpdateViewHeight(true);
        SecondaryCamera?.UpdateViewHeight(true);

        FocusedCamera = null;
        IsDualView = true;
    }

    [RelayCommand]
    public async Task RefreshDuolingoAsync()
    {
        if (!IsDuolingoVisible || IsDuolingoLoading || DuolingoUsers.Count == 0)
            return;

        IsDuolingoLoading = true;
        DuolingoErrorMessage = string.Empty;

        try
        {
            DateOnly today = DateOnly.FromDateTime(DateTime.Now);
            int errorCount = 0;

            foreach (var userVm in DuolingoUsers.ToList())
            {
                userVm.IsLoading = true;
                try
                {
                    var snapshot = await _duolingoClient.GetUserAsync(
                        userVm.ConfiguredUsername,
                        userVm.ConfiguredCourseTitle);

                    var avatarTask = _duolingoClient.GetAvatarBitmapAsync(snapshot.PictureUrl);
                    var comparisonTask = _duolingoHistoryService.SaveTodayAndCompareAsync(
                        today,
                        userVm.ConfiguredUsername,
                        snapshot.CourseTitle,
                        snapshot.CourseXp,
                        snapshot.StreakLength);

                    await Task.WhenAll(avatarTask, comparisonTask);
                    userVm.ApplySnapshot(snapshot, await comparisonTask, today, await avatarTask);
                }
                catch (Exception ex)
                {
                    errorCount++;
                    userVm.ApplyError(ex.Message);
                }
            }

            DuolingoLastUpdatedText = DateTime.Now.ToString("HH:mm");
            if (errorCount > 0)
            {
                DuolingoErrorMessage = $"{errorCount} perfil(is) com erro na atualização";
            }
        }
        finally
        {
            _lastDuolingoRefreshAt = DateTime.Now;
            IsDuolingoLoading = false;
        }
    }

    private TimeSpan GetDuolingoRefreshInterval(DateTime now)
    {
        int eveningStartHour = Math.Clamp(_duolingoSettings.EveningStartHour, 0, 23);
        int dayMinutes = _duolingoSettings.RefreshMinutes > 0 ? _duolingoSettings.RefreshMinutes : 60;
        int eveningMinutes = _duolingoSettings.EveningRefreshMinutes > 0 ? _duolingoSettings.EveningRefreshMinutes : 10;

        int intervalMinutes = now.Hour >= eveningStartHour ? eveningMinutes : dayMinutes;
        return TimeSpan.FromMinutes(intervalMinutes);
    }

    public void Dispose()
    {
        _clockTimer.Stop();
        _weatherTimer.Stop();
        _solisTimer.Stop();
        _duolingoTimer.Stop();
        _solisClient?.Dispose();
        _duolingoClient.Dispose();
        PrimaryCamera?.Dispose();
        SecondaryCamera?.Dispose();
    }
}

public sealed class SolarProgressSegment
{
    public SolarProgressSegment(string color, bool isTargetMarker)
    {
        Fill = new SolidColorBrush(Color.Parse(color));
        Border = isTargetMarker
            ? new SolidColorBrush(Color.Parse("#F59E0B"))
            : Brushes.Transparent;
        BorderThickness = isTargetMarker ? new Thickness(1.5) : new Thickness(0);
    }

    public IBrush Fill { get; }
    public IBrush Border { get; }
    public Thickness BorderThickness { get; }
}
