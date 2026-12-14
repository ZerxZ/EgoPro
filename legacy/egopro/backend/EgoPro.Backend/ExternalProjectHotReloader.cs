namespace EgoPro.Backend;

public sealed record ExternalProjectReloadResult(
    bool Success,
    int ReloadNumber,
    IReadOnlyList<string> ChangedFiles,
    int ScriptsCount,
    int DataCount,
    int PackageCount,
    int ModsCount,
    string ErrorMessage = "",
    int LocalizationCount = 0,
    int LocalizationZipCount = 0,
    int LocalizationEntryCount = 0);

/// <summary>
/// 纯 C# 外部工程实时热重载器（零 Godot 依赖）：
/// 监听 <c>scripts/</c>（EraScript）、<c>data/</c>（数据）、<c>localization/</c>（本地化含 <c>.zip</c>）、<c>mods/</c>（模组）与 <c>package/</c>（.pck），
/// 具备防抖合并、异常保护与手动触发能力，让改脚本/改数据/改翻译/放 .zip 无需重启决斗或编辑器即可即时生效。
/// </summary>
public sealed class ExternalProjectHotReloader : IDisposable
{
    private static readonly HashSet<string> s_watchedExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ers", ".erk", ".erc", ".json", ".po", ".csv", ".tsv", ".zip", ".lua", ".pck", ".egox",
    };

    private readonly EgoProWorkspaceLocator _workspace;
    private readonly Func<IReadOnlyList<string>, ExternalProjectReloadResult> _reloadHandler;
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly object _sync = new();
    private readonly HashSet<string> _pendingChanges = new(StringComparer.OrdinalIgnoreCase);
    private readonly int _debounceMs;

    private Timer? _debounceTimer;
    private bool _enabled;
    private bool _disposed;
    private int _reloadCount;

    public event Action<ExternalProjectReloadResult>? Reloaded;

    public ExternalProjectHotReloader(
        EgoProWorkspaceLocator workspace,
        Func<IReadOnlyList<string>, ExternalProjectReloadResult> reloadHandler,
        int debounceMs = 180,
        bool startImmediately = true)
    {
        _workspace = workspace;
        _reloadHandler = reloadHandler;
        _debounceMs = Math.Clamp(debounceMs, 40, 2000);
        _enabled = startImmediately;

        if (startImmediately)
            StartWatching();
    }

    public bool IsEnabled => _enabled && !_disposed;
    public int ReloadCount => Volatile.Read(ref _reloadCount);
    public ExternalProjectReloadResult? LastResult { get; private set; }

    public void SetEnabled(bool enabled)
    {
        lock (_sync)
        {
            if (_disposed || _enabled == enabled)
                return;
            _enabled = enabled;
            if (enabled)
                StartWatchingLocked();
            else
                StopWatchersLocked();
        }
    }

    public void StartWatching()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _enabled = true;
            StartWatchingLocked();
        }
    }

    public ExternalProjectReloadResult TriggerManualReload(IReadOnlyList<string>? changedFiles = null)
    {
        lock (_sync)
        {
            if (!_disposed && _enabled)
                StartWatchingLocked();
        }
        IReadOnlyList<string> files = changedFiles ?? ["<manual>"];
        return ExecuteReload(files);
    }

    private void StartWatchingLocked()
    {
        StopWatchersLocked();

        // Android FUSE/scoped storage 上 FileSystemWatcher inotify 不可靠且易触发权限/句柄异常，移动端改为手动点击热重载
        if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())
            return;

        string[] dirs =
        [
            _workspace.ScriptsRoot,
            _workspace.DataRoot,
            _workspace.LocalizationRoot,
            _workspace.ModsRoot,
            _workspace.PackageRoot,
        ];

        foreach (string dir in dirs)
        {
            if (!Directory.Exists(dir))
                continue;
            try
            {
                var fsw = new FileSystemWatcher(dir)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.Size,
                    EnableRaisingEvents = true,
                };
                fsw.Changed += OnFileEvent;
                fsw.Created += OnFileEvent;
                fsw.Deleted += OnFileEvent;
                fsw.Renamed += OnRenamedEvent;
                _watchers.Add(fsw);
            }
            catch
            {
                // 忽略不可监听目录（如权限受限或网络卷），仍支持手动 F5 热载
            }
        }
    }

    private void StopWatchersLocked()
    {
        foreach (FileSystemWatcher w in _watchers)
        {
            try
            {
                w.EnableRaisingEvents = false;
                w.Dispose();
            }
            catch
            {
            }
        }
        _watchers.Clear();
        _debounceTimer?.Dispose();
        _debounceTimer = null;
        _pendingChanges.Clear();
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e) => RecordChange(e.FullPath);
    private void OnRenamedEvent(object sender, RenamedEventArgs e)
    {
        RecordChange(e.OldFullPath);
        RecordChange(e.FullPath);
    }

    private void RecordChange(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
            return;

        string ext = Path.GetExtension(fullPath);
        if (!s_watchedExts.Contains(ext) && !WorkspaceCardArt.IsCardImage(fullPath))
            return;

        lock (_sync)
        {
            if (_disposed || !_enabled)
                return;

            string rel = Path.GetRelativePath(_workspace.GameRoot, fullPath).Replace('\\', '/');
            _pendingChanges.Add(rel);
            _debounceTimer?.Dispose();
            _debounceTimer = new Timer(OnDebounceElapsed, null, _debounceMs, Timeout.Infinite);
        }
    }

    private void OnDebounceElapsed(object? state)
    {
        List<string> snapshot;
        lock (_sync)
        {
            if (_disposed || !_enabled || _pendingChanges.Count == 0)
                return;
            snapshot = _pendingChanges.OrderBy(static s => s, StringComparer.OrdinalIgnoreCase).ToList();
            _pendingChanges.Clear();
        }

        ExecuteReload(snapshot);
    }

    private ExternalProjectReloadResult ExecuteReload(IReadOnlyList<string> changedFiles)
    {
        ExternalProjectReloadResult res;
        try
        {
            res = _reloadHandler(changedFiles);
        }
        catch (Exception ex)
        {
            res = new ExternalProjectReloadResult(
                Success: false,
                ReloadNumber: Volatile.Read(ref _reloadCount),
                ChangedFiles: changedFiles,
                ScriptsCount: 0,
                DataCount: 0,
                PackageCount: 0,
                ModsCount: 0,
                ErrorMessage: ex.Message);
        }

        if (res.Success)
            Interlocked.Increment(ref _reloadCount);

        res = res with { ReloadNumber = Volatile.Read(ref _reloadCount) };
        LastResult = res;
        Reloaded?.Invoke(res);
        return res;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _enabled = false;
            StopWatchersLocked();
        }
    }
}
