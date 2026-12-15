using EgoPro.Lobby;
using Godot;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

/// <summary>页面逐帧申报仍有读者的卡图。正号是缩图，负号是原图，先处理原图。</summary>
internal sealed class WorkshopArtQueue
{
    private const int Parallelism = 2;
    private readonly List<Decode> _active = new(Parallelism);

    // 仅允许页面申请挂载库内的卡。每帧最多上传两个结果，不再引用的像素直接释放。
    public Map Poll(FreeDecks decks, string path, int[] keys)
    {
        var images = new Map();
        for (int i = _active.Count - 1; i >= 0; i--)
        {
            var job = _active[i];
            bool wanted = keys.Contains(job.Key);
            if (!wanted) job.Cancel();
            if (!job.Work.IsCompleted) continue;
            _active.RemoveAt(i);
            bool deliver = wanted && !job.Cancelled;
            using var pixels = job.Take();
            if (!deliver) continue;
            if (pixels == null) images[job.Key] = default;
            else images[job.Key] = ImageTexture.CreateFromImage(pixels);
        }
        foreach (int key in keys)
        {
            if (_active.Count >= Parallelism) break;
            if (key is 0 or int.MinValue || images.ContainsKey(key) ||
                _active.Any(job => job.Key == key) || decks.LocalCard(Math.Abs(key)) == null) continue;
            _active.Add(new Decode(path, key));
        }
        return new Map { ["images"] = images, ["busy"] = _active.Count != 0 };
    }

    public void Cancel()
    {
        foreach (var job in _active) job.Cancel();
    }

    public void Close()
    {
        // 离开工坊只发取消信号。销毁宿主时才等待读取任务退出，保护 Godot 的卸载顺序。
        Cancel();
        foreach (var job in _active) job.Take()?.Dispose();
        _active.Clear();
    }

    private sealed class Decode
    {
        public int Key { get; }
        private readonly CancellationTokenSource _stop = new();
        private Image? _pixels;
        public bool Cancelled => _stop.IsCancellationRequested;
        public Task Work { get; }

        public Decode(string path, int key)
        {
            Key = key;
            Work = Task.Run(() =>
            {
                var decoded = LocalCardArt.Decode(path, Math.Abs(key), key > 0, _stop.Token);
                Interlocked.Exchange(ref _pixels, decoded);
                if (Cancelled) Release();
            });
        }

        public void Cancel()
        {
            if (Cancelled) return;
            _stop.Cancel();
            Release();
        }

        // 取消和解码完成可同时发生，只有取得图像所有权的一端负责释放。
        private void Release() => Interlocked.Exchange(ref _pixels, null)?.Dispose();

        public Image? Take()
        {
            try
            {
                Work.GetAwaiter().GetResult();
                return Interlocked.Exchange(ref _pixels, null);
            }
            finally { _stop.Dispose(); }
        }
    }
}
