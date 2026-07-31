using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Overlaid.App.Capture;
using Overlaid.App.Monitoring;
using Overlaid.App.Ocr;
using Overlaid.App.Services;
using Overlaid.Core.Models;
using Overlaid.Core.Services;

namespace Overlaid.App.Views;

[SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "WPF Window lifetime is closed asynchronously and disposes the coordinator in OnClosing.")]
public partial class MainWindow : Window
{
    private readonly AppSettingsStore _settingsStore = new();
    private readonly ObservableCollection<string> _eventLogs = [];
    private readonly ObservableCollection<RegionStatusLine> _regionStatuses = [];
    private AppSettings _settings;
    private RaidProfile _activeProfile;
    private MonitoringCoordinator? _coordinator;
    private OverlayWindow? _overlay;
    private bool _closing;

    public MainWindow()
    {
        InitializeComponent();

        _settings = _settingsStore.Load();
        if (_settings.Profiles.Count == 0)
        {
            _settings = DefaultSettingsFactory.Create();
        }

        _activeProfile = ResolveActiveProfile();
        DataContext = this;

        Loaded += OnLoaded;
        Closing += OnClosing;
        Closed += OnClosed;
    }

    public Array MetricFormats { get; } = Enum.GetValues<MetricFormat>();

    public Array ThresholdModes { get; } = Enum.GetValues<ThresholdMode>();

    public Array ThresholdDirections { get; } = Enum.GetValues<ThresholdDirection>();

    public ObservableCollection<string> EventLogs => _eventLogs;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ProfileComboBox.ItemsSource = _settings.Profiles;
        ProfileComboBox.SelectedItem = _activeProfile;
        RegionStatusList.ItemsSource = _regionStatuses;

        OverlayLeftTextBox.Text = _settings.OverlayLeft.ToString(CultureInfo.InvariantCulture);
        OverlayTopTextBox.Text = _settings.OverlayTop.ToString(CultureInfo.InvariantCulture);
        OverlayDurationTextBox.Text = _settings.OverlayDurationMilliseconds.ToString(CultureInfo.InvariantCulture);
        LowImpactCheckBox.IsChecked = _settings.LowImpactMode;

        _overlay = new OverlayWindow
        {
            Left = _settings.OverlayLeft,
            Top = _settings.OverlayTop
        };

        RefreshProfileEditors();
        AddLog("프로그램을 시작했습니다.");
    }

    private async void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_closing)
        {
            return;
        }

        e.Cancel = true;
        _closing = true;
        IsEnabled = false;

        ReadGeneralSettings();
        _settingsStore.Save(_settings);
        await StopMonitoringAsync();

        _overlay?.CloseOverlay();
        _overlay = null;
        Close();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _overlay?.CloseOverlay();
    }

    private RaidProfile ResolveActiveProfile()
    {
        var profile = _settings.Profiles.FirstOrDefault(
            candidate => candidate.Id == _settings.ActiveProfileId);
        return profile ?? _settings.Profiles[0];
    }

    private void OnProfileSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ProfileComboBox.SelectedItem is not RaidProfile selected ||
            selected == _activeProfile)
        {
            return;
        }

        if (_coordinator is { IsRunning: true })
        {
            ProfileComboBox.SelectedItem = _activeProfile;
            MessageBox.Show(
                "모니터링을 중지한 뒤 프로필을 변경해 주세요.",
                "프로필 변경",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        _activeProfile = selected;
        _settings.ActiveProfileId = selected.Id;
        RefreshProfileEditors();
        SaveSettings();
    }

    private void OnAddProfileClick(object sender, RoutedEventArgs e)
    {
        var profile = new RaidProfile
        {
            Name = $"레이드 프로필 {_settings.Profiles.Count + 1}"
        };
        _settings.Profiles.Add(profile);
        ProfileComboBox.Items.Refresh();
        ProfileComboBox.SelectedItem = profile;
    }

    private void OnDeleteProfileClick(object sender, RoutedEventArgs e)
    {
        if (_settings.Profiles.Count <= 1)
        {
            MessageBox.Show(
                "프로필은 최소 한 개가 필요합니다.",
                "프로필 삭제",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show(
                $"'{_activeProfile.Name}' 프로필을 삭제할까요?",
                "프로필 삭제",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        _settings.Profiles.Remove(_activeProfile);
        _activeProfile = _settings.Profiles[0];
        _settings.ActiveProfileId = _activeProfile.Id;
        ProfileComboBox.Items.Refresh();
        ProfileComboBox.SelectedItem = _activeProfile;
        RefreshProfileEditors();
        SaveSettings();
    }

    private void RefreshProfileEditors()
    {
        RegionsList.ItemsSource = null;
        RegionsList.ItemsSource = _activeProfile.Regions;
        RulesList.ItemsSource = null;
        RulesList.ItemsSource = _activeProfile.Rules;
        RuleRegionComboBox.ItemsSource = _activeProfile.Regions;

        RegionsList.SelectedIndex = _activeProfile.Regions.Count > 0 ? 0 : -1;
        RulesList.SelectedIndex = _activeProfile.Rules.Count > 0 ? 0 : -1;
        RefreshRegionStatuses();
    }

    private void RefreshRegionStatuses()
    {
        _regionStatuses.Clear();
        foreach (var region in _activeProfile.Regions.Where(region => region.Enabled))
        {
            _regionStatuses.Add(new RegionStatusLine(region.Id, region.Name, "—", "대기 중", "—"));
        }
    }

    private void OnRegionSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RegionEditor.DataContext = RegionsList.SelectedItem;
        RefreshBoundsText();
        RegionTestResultText.Text = string.Empty;
    }

    private void OnRuleSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RuleEditor.DataContext = RulesList.SelectedItem;
    }

    private void OnAddHealthRegionClick(object sender, RoutedEventArgs e) =>
        AddRegion(MetricFormat.Percent, "보스 체력", 200, 100m);

    private void OnAddTimerRegionClick(object sender, RoutedEventArgs e) =>
        AddRegion(MetricFormat.Duration, "레이드 시간", 500, 86_400m);

    private void AddRegion(MetricFormat format, string name, int interval, decimal maximum)
    {
        var region = new CaptureRegion
        {
            Name = name,
            Format = format,
            IntervalMilliseconds = interval,
            MaximumValue = maximum
        };
        _activeProfile.Regions.Add(region);
        RegionsList.Items.Refresh();
        RuleRegionComboBox.Items.Refresh();
        RegionsList.SelectedItem = region;
        SaveSettings();
    }

    private void OnDeleteRegionClick(object sender, RoutedEventArgs e)
    {
        if (RegionsList.SelectedItem is not CaptureRegion region)
        {
            return;
        }

        var linkedRules = _activeProfile.Rules.Count(rule => rule.RegionId == region.Id);
        var message = linkedRules > 0
            ? $"'{region.Name}' 영역과 연결된 기믹 {linkedRules}개를 함께 삭제할까요?"
            : $"'{region.Name}' 영역을 삭제할까요?";

        if (MessageBox.Show(
                message,
                "OCR 영역 삭제",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        _activeProfile.Rules.RemoveAll(rule => rule.RegionId == region.Id);
        _activeProfile.Regions.Remove(region);
        RegionsList.Items.Refresh();
        RulesList.Items.Refresh();
        RuleRegionComboBox.Items.Refresh();
        SaveSettings();
    }

    private void OnSelectBoundsClick(object sender, RoutedEventArgs e)
    {
        if (RegionsList.SelectedItem is not CaptureRegion region)
        {
            return;
        }

        var selector = new RegionSelectionWindow();
        if (selector.ShowDialog() == true && selector.SelectedBounds is { } bounds)
        {
            region.Bounds = bounds;
            region.Enabled = true;
            RefreshBoundsText();
            RegionsList.Items.Refresh();
            SaveSettings();
        }
    }

    private async void OnTestRegionClick(object sender, RoutedEventArgs e)
    {
        if (RegionsList.SelectedItem is not CaptureRegion region || region.Bounds.IsEmpty)
        {
            MessageBox.Show(
                "먼저 화면에서 OCR 영역을 선택해 주세요.",
                "OCR 테스트",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        RegionTestResultText.Text = "테스트 중…";
        try
        {
            var result = await Task.Run(() => TestRegion(region));
            RegionTestResultText.Text = result;
        }
        catch (Exception exception) when (
            exception is CaptureException or
            IOException or
            InvalidOperationException or
            SharpGen.Runtime.SharpGenException)
        {
            RegionTestResultText.Text = $"실패: {exception.Message}";
        }
    }

    private static string TestRegion(CaptureRegion region)
    {
        using var capture = CreateCaptureSource();
        using var ocr = CreateOcrEngine();
        var frame = capture.Capture(region.Bounds) ??
            throw new CaptureException("새 화면 프레임이 없습니다. 다시 시도해 주세요.");
        var processed = ImagePreprocessor.Process(frame, region.Processing);
        var result = ocr.Recognize(processed);

        var parsed = OcrTextParser.TryParse(
            result.Text,
            region.Format,
            out var value,
            out var normalized);
        var confidence = result.Confidence.ToString("P0", CultureInfo.InvariantCulture);
        return parsed
            ? $"OCR \"{normalized}\" → {value.ToString(CultureInfo.InvariantCulture)} ({confidence})"
            : $"OCR \"{result.Text}\" · 값 변환 실패 ({confidence})";
    }

    private void OnAddRuleClick(object sender, RoutedEventArgs e)
    {
        var region = RegionsList.SelectedItem as CaptureRegion ?? _activeProfile.Regions.FirstOrDefault();
        if (region is null)
        {
            MessageBox.Show(
                "기믹보다 먼저 OCR 영역을 추가해 주세요.",
                "기믹 추가",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var rule = new MechanicRule
        {
            Name = "새 기믹",
            RegionId = region.Id,
            Direction = region.Format == MetricFormat.Duration
                ? ThresholdDirection.AtOrAbove
                : ThresholdDirection.AtOrBelow,
            Threshold = region.Format == MetricFormat.Percent ? 50m : 300m,
            Message = "기믹을 준비하세요"
        };
        _activeProfile.Rules.Add(rule);
        RulesList.Items.Refresh();
        RulesList.SelectedItem = rule;
        SaveSettings();
    }

    private void OnDeleteRuleClick(object sender, RoutedEventArgs e)
    {
        if (RulesList.SelectedItem is not MechanicRule rule)
        {
            return;
        }

        _activeProfile.Rules.Remove(rule);
        RulesList.Items.Refresh();
        SaveSettings();
    }

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        if (_coordinator is { IsRunning: true })
        {
            return;
        }

        Keyboard.ClearFocus();
        SaveSettings();

        var errors = ProfileValidator.Validate(_activeProfile).ToList();
        if (!_activeProfile.Regions.Any(region => region.Enabled))
        {
            errors.Add("사용할 OCR 영역을 하나 이상 설정해 주세요.");
        }

        if (errors.Count > 0)
        {
            MessageBox.Show(
                string.Join(Environment.NewLine, errors),
                "설정을 확인해 주세요",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        try
        {
            var capture = CreateCaptureSource();
            var ocr = CreateOcrEngine();
            _coordinator = new MonitoringCoordinator(
                _activeProfile,
                capture,
                ocr,
                _settings.LowImpactMode);
            _coordinator.ObservationReceived += OnObservationReceived;
            _coordinator.AlertRaised += OnAlertRaised;
            _coordinator.Faulted += OnMonitoringFaulted;
            _coordinator.Start();

            StartButton.IsEnabled = false;
            StopButton.IsEnabled = true;
            ProfileComboBox.IsEnabled = false;
            MonitorStatusText.Text = "모니터링 중";
            CaptureEngineText.Text = $"화면 캡처: {_coordinator.CaptureSourceName} · OCR: Tesseract 숫자 전용";
            RefreshRegionStatuses();
            AddLog("모니터링을 시작했습니다.");
        }
        catch (Exception exception) when (
            exception is CaptureException or
            IOException or
            InvalidOperationException or
            SharpGen.Runtime.SharpGenException)
        {
            await StopMonitoringAsync();
            MessageBox.Show(
                exception.Message,
                "모니터링 시작 실패",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void OnStopClick(object sender, RoutedEventArgs e) =>
        await StopMonitoringAsync();

    private async Task StopMonitoringAsync()
    {
        if (_coordinator is not null)
        {
            _coordinator.ObservationReceived -= OnObservationReceived;
            _coordinator.AlertRaised -= OnAlertRaised;
            _coordinator.Faulted -= OnMonitoringFaulted;
            await _coordinator.DisposeAsync();
            _coordinator = null;
        }

        StartButton.IsEnabled = true;
        StopButton.IsEnabled = false;
        ProfileComboBox.IsEnabled = true;
        MonitorStatusText.Text = "대기 중";
        CaptureEngineText.Text = "인식 영역을 설정한 뒤 시작하세요.";
        AddLog("모니터링을 중지했습니다.");
    }

    private void OnObservationReceived(object? sender, RegionObservation observation)
    {
        _ = Dispatcher.InvokeAsync(() =>
        {
            var value = observation.ParsedValue?.ToString(CultureInfo.InvariantCulture) ?? "인식 실패";
            var confidence = observation.Confidence.ToString("P0", CultureInfo.InvariantCulture);
            var line = new RegionStatusLine(
                observation.Region.Id,
                observation.Region.Name,
                value,
                observation.RawText,
                observation.Accepted ? confidence : $"{confidence} · 제외");

            var index = -1;
            for (var candidate = 0; candidate < _regionStatuses.Count; candidate++)
            {
                if (_regionStatuses[candidate].RegionId == observation.Region.Id)
                {
                    index = candidate;
                    break;
                }
            }

            if (index >= 0)
            {
                _regionStatuses[index] = line;
            }
            else
            {
                _regionStatuses.Add(line);
            }
        });
    }

    private void OnAlertRaised(object? sender, MechanicAlert alert)
    {
        _ = Dispatcher.InvokeAsync(() =>
        {
            _overlay?.Enqueue(alert, _settings.OverlayDurationMilliseconds);
            AddLog($"알림: {alert.RuleName} · OCR {alert.Reading.RawText}");
        });
    }

    private void OnMonitoringFaulted(object? sender, string message)
    {
        _ = Dispatcher.InvokeAsync(() =>
        {
            AddLog($"오류: {message}");
            FooterText.Text = message;
        });
    }

    private void OnTestOverlayClick(object sender, RoutedEventArgs e)
    {
        var reading = new MetricReading(
            Guid.Empty,
            50m,
            "50%",
            0.99f,
            DateTimeOffset.UtcNow);
        var alert = new MechanicAlert(
            Guid.Empty,
            "알림 테스트",
            "곧 기믹이 시작됩니다",
            "#FF7A45",
            reading);
        _overlay?.Enqueue(alert, _settings.OverlayDurationMilliseconds);
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        ReadGeneralSettings();
        SaveSettings();

        if (_overlay is not null)
        {
            _overlay.Left = _settings.OverlayLeft;
            _overlay.Top = _settings.OverlayTop;
        }

        AddLog("설정을 저장했습니다.");
    }

    private void ReadGeneralSettings()
    {
        if (double.TryParse(
                OverlayLeftTextBox.Text,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var left))
        {
            _settings.OverlayLeft = left;
        }

        if (double.TryParse(
                OverlayTopTextBox.Text,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var top))
        {
            _settings.OverlayTop = top;
        }

        if (int.TryParse(
                OverlayDurationTextBox.Text,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var duration))
        {
            _settings.OverlayDurationMilliseconds = Math.Clamp(duration, 750, 15_000);
        }

        _settings.LowImpactMode = LowImpactCheckBox.IsChecked != false;
    }

    private void SaveSettings()
    {
        Keyboard.ClearFocus();
        _settings.ActiveProfileId = _activeProfile.Id;
        _settingsStore.Save(_settings);
    }

    private static TesseractOcrEngine CreateOcrEngine()
    {
        var trainedData = Path.Combine(AppContext.BaseDirectory, "tessdata", "eng.traineddata");
        if (!File.Exists(trainedData))
        {
            throw new FileNotFoundException(
                "OCR 데이터 파일(tessdata/eng.traineddata)이 없습니다. 프로그램을 다시 설치해 주세요.",
                trainedData);
        }

        try
        {
            return new TesseractOcrEngine(AppContext.BaseDirectory);
        }
        catch (Exception exception) when (
            exception is DllNotFoundException or
            BadImageFormatException or
            EntryPointNotFoundException or
            TesseractOCR.Exceptions.TesseractException)
        {
            throw new InvalidOperationException(
                "OCR 엔진을 시작하지 못했습니다. Microsoft Visual C++ 2015–2022 " +
                "재배포 가능 패키지(x64)가 설치되어 있는지 확인해 주세요.",
                exception);
        }
    }

    private static IRegionCaptureSource CreateCaptureSource()
    {
        var arguments = Environment.GetCommandLineArgs();
        for (var index = 1; index < arguments.Length - 1; index++)
        {
            if (arguments[index].Equals("--replay-directory", StringComparison.OrdinalIgnoreCase))
            {
                return new ReplayCaptureSource(arguments[index + 1]);
            }
        }

        return new HybridCaptureSource();
    }

    private void RefreshBoundsText()
    {
        if (RegionsList.SelectedItem is not CaptureRegion region || region.Bounds.IsEmpty)
        {
            BoundsText.Text = "선택되지 않음";
            return;
        }

        BoundsText.Text =
            $"X {region.Bounds.X}, Y {region.Bounds.Y}, " +
            $"{region.Bounds.Width} × {region.Bounds.Height} px";
    }

    private void AddLog(string message)
    {
        _eventLogs.Insert(0, $"{DateTime.Now:HH:mm:ss}  {message}");
        while (_eventLogs.Count > 100)
        {
            _eventLogs.RemoveAt(_eventLogs.Count - 1);
        }
    }

    private sealed record RegionStatusLine(
        Guid RegionId,
        string RegionName,
        string ValueText,
        string RawText,
        string ConfidenceText);
}
