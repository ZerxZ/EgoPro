using System.Collections.Concurrent;
using EgoGui.Spine;
using EgoPro.Backend.Spine;
using Godot;

namespace EgoPro.GodotBridge.Spine;

/// <summary>
/// Shared process-wide texture registry for Spine atlas pages using a dedicated non-colliding
/// high-bit <c>ulong</c> ID namespace (<c>0x5350_0000_0000_0000</c>), enabling any <see cref="UI.EgoGuiCanvasHost"/>,
/// <see cref="GodotSpineCanvasNode"/>, or <see cref="GodotSpineStage3D"/> to render any loaded Spine asset automatically.
/// </summary>
public static class GodotSpineTextureRegistry
{
    public const ulong SpineTextureTagPrefix = 0x5350_0000_0000_0000UL;
    private const ulong TagMask = 0xFFFF_0000_0000_0000UL;

    private static readonly object s_lock = new();
    private static readonly Dictionary<ulong, Texture2D> s_textures = new(64);
    private static ulong s_nextCounter = 1;

    public static bool IsSpineTextureId(ulong id) => (id & TagMask) == SpineTextureTagPrefix;

    public static ulong Register(Texture2D texture)
    {
        lock (s_lock)
        {
            ulong id = SpineTextureTagPrefix | s_nextCounter++;
            s_textures[id] = texture;
            return id;
        }
    }

    public static bool TryGet(ulong id, out Texture2D? texture)
    {
        if (!IsSpineTextureId(id))
        {
            texture = null;
            return false;
        }
        lock (s_lock)
        {
            return s_textures.TryGetValue(id, out texture);
        }
    }

    public static void Release(ulong id)
    {
        if (!IsSpineTextureId(id))
            return;
        lock (s_lock)
        {
            s_textures.Remove(id);
        }
    }
}

/// <summary>
/// Asynchronous BYOD Spine asset loader &amp; bounded LRU cache for Godot 4.7.2:
/// <para>
/// • Performs all disk I/O (<c>.json</c>/<c>.skel</c>/<c>.atlas</c>) and CPU image decoding (<c>.webp</c>/<c>.png</c>) off-thread.<br/>
/// • Uploads decoded <see cref="Image"/>s to <see cref="ImageTexture"/> on the main thread under a per-frame budget.<br/>
/// • Guards against rapid-summon race conditions via monotonic <c>generation</c> tokens (YGOPro3 pattern).<br/>
/// • Evicts least-recently-used skeletons cleanly to keep desktop &amp; Android VRAM strictly bounded.
/// </para>
/// </summary>
public sealed class GodotSpineAssetService : IDisposable
{
    private sealed class DecodedPage(string atlasPageName, Image image)
    {
        public string AtlasPageName { get; } = atlasPageName;
        public Image Image { get; } = image;
    }

    private sealed class DecodedPayload
    {
        public required SpineAssetDescriptor Descriptor { get; init; }
        public byte[]? SkeletonBytes { get; init; }
        public string? AtlasText { get; init; }
        public List<DecodedPage> Pages { get; init; } = [];
        public string? Error { get; init; }
    }

    private sealed class PendingRequest(int generation, Action<ISpineSkeletonAsset?, string?> callback)
    {
        public int Generation { get; } = generation;
        public Action<ISpineSkeletonAsset?, string?> Callback { get; } = callback;
    }

    private sealed class CachedEntry(string key, ISpineSkeletonAsset asset)
    {
        public string Key { get; } = key;
        public ISpineSkeletonAsset Asset { get; } = asset;
    }

    private readonly SpineAssetCatalog _catalog;
    private readonly int _maxCachedAssets;
    private readonly Dictionary<string, LinkedListNode<CachedEntry>> _cacheMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<CachedEntry> _lruList = new();
    private readonly Dictionary<string, List<PendingRequest>> _inFlight = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentQueue<DecodedPayload> _readyQueue = new();
    private bool _disposed;

    public GodotSpineAssetService(SpineAssetCatalog catalog, bool isMobilePlatform)
    {
        _catalog = catalog ?? SpineAssetCatalog.Empty;
        _maxCachedAssets = isMobilePlatform ? 6 : 24;
    }

    public SpineAssetCatalog Catalog => _catalog;
    public int CachedCount => _cacheMap.Count;
    public bool HasPendingUploads => !_readyQueue.IsEmpty;

    public bool TryGetCachedByKey(string key, out ISpineSkeletonAsset? asset)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            asset = null;
            return false;
        }
        if (_cacheMap.TryGetValue(key.Trim(), out LinkedListNode<CachedEntry>? node))
        {
            TouchNode(node);
            asset = node.Value.Asset;
            return true;
        }
        asset = null;
        return false;
    }

    public bool TryGetCachedByCardId(int cardId, int alias, out ISpineSkeletonAsset? asset)
    {
        if (_catalog.TryGetByCardId(cardId, alias, out SpineAssetDescriptor? desc) && desc is not null)
            return TryGetCachedByKey(desc.Key, out asset);
        asset = null;
        return false;
    }

    public void PrewarmCard(int cardId, int alias = 0)
    {
        if (_disposed) return;
        if (_catalog.TryGetByCardId(cardId, alias, out SpineAssetDescriptor? desc) && desc is not null)
            RequestDescriptor(desc, generation: 0, onReady: null);
    }

    public bool RequestByCardId(
        int cardId,
        int alias,
        int generation,
        Action<ISpineSkeletonAsset?, string?> onReady)
    {
        if (_disposed || !_catalog.TryGetByCardId(cardId, alias, out SpineAssetDescriptor? desc) || desc is null)
            return false;

        RequestDescriptor(desc, generation, onReady);
        return true;
    }

    public bool RequestByKey(
        string key,
        int generation,
        Action<ISpineSkeletonAsset?, string?> onReady)
    {
        if (_disposed || !_catalog.TryGetByKey(key, out SpineAssetDescriptor? desc) || desc is null)
            return false;

        RequestDescriptor(desc, generation, onReady);
        return true;
    }

    public void RequestDescriptor(
        SpineAssetDescriptor descriptor,
        int generation,
        Action<ISpineSkeletonAsset?, string?>? onReady)
    {
        if (_disposed)
            return;

        if (TryGetCachedByKey(descriptor.Key, out ISpineSkeletonAsset? cached) && cached is not null)
        {
            onReady?.Invoke(cached, null);
            return;
        }

        if (_inFlight.TryGetValue(descriptor.Key, out List<PendingRequest>? waiters))
        {
            if (onReady is not null)
                waiters.Add(new PendingRequest(generation, onReady));
            return;
        }

        var list = new List<PendingRequest>(2);
        if (onReady is not null)
            list.Add(new PendingRequest(generation, onReady));
        _inFlight[descriptor.Key] = list;

        _ = Task.Run(() => DecodeAssetOffThread(descriptor));
    }

    /// <summary>
    /// Synchronous convenience loader for standalone <see cref="GodotSpineCanvasNode"/> / <see cref="GodotSpineStage3D"/>
    /// or Godot <c>[Tool]</c> editor preview.
    /// </summary>
    public static ISpineSkeletonAsset? LoadDirectSync(
        string skeletonPath,
        string atlasPath,
        IReadOnlyDictionary<string, string>? imageRemap = null,
        float scale = 1.0f)
    {
        if (!File.Exists(skeletonPath) || !File.Exists(atlasPath))
            return null;

        var desc = new SpineAssetDescriptor(
            Key: Path.GetFileNameWithoutExtension(skeletonPath),
            CardId: null,
            SkeletonPath: Path.GetFullPath(skeletonPath),
            AtlasPath: Path.GetFullPath(atlasPath),
            TexturesBaseDirectory: Path.GetDirectoryName(Path.GetFullPath(atlasPath)) ?? string.Empty,
            IsBinary: skeletonPath.EndsWith(".skel", StringComparison.OrdinalIgnoreCase)
                || skeletonPath.EndsWith(".bytes", StringComparison.OrdinalIgnoreCase),
            ImageRemap: imageRemap ?? new Dictionary<string, string>(),
            SourceKind: "direct",
            Scale: scale);

        DecodedPayload payload = DecodePayloadCore(desc);
        if (payload.Error is not null || payload.SkeletonBytes is null || payload.AtlasText is null)
            return null;

        return UploadPayloadOnMainThread(payload, out _);
    }

    /// <summary>
    /// Must be called from Godot's main thread (<c>_Process</c>). Uploads decoded textures to GPU and finalizes ready skeletons.
    /// Returns <c>true</c> if at least one asset finished uploading this frame.
    /// </summary>
    public bool PumpMainThreadUploads(int maxAssetsPerFrame = 2)
    {
        if (_disposed)
            return false;

        int budget = Math.Max(1, maxAssetsPerFrame);
        int processed = 0;

        while (processed < budget && _readyQueue.TryDequeue(out DecodedPayload? payload))
        {
            processed++;
            string key = payload.Descriptor.Key;
            _inFlight.TryGetValue(key, out List<PendingRequest>? waiters);
            _inFlight.Remove(key);

            ISpineSkeletonAsset? asset = null;
            string? error = payload.Error;
            if (error is null && payload.SkeletonBytes is not null && payload.AtlasText is not null)
            {
                asset = UploadPayloadOnMainThread(payload, out error);
                if (asset is not null)
                    StoreInCache(key, asset);
            }

            // Dispose CPU-side Godot.Image instances after GPU upload
            for (int i = 0; i < payload.Pages.Count; i++)
                payload.Pages[i].Image.Dispose();

            if (waiters is not null)
            {
                for (int i = 0; i < waiters.Count; i++)
                    waiters[i].Callback(asset, error);
            }
        }

        return processed > 0;
    }

    private void DecodeAssetOffThread(SpineAssetDescriptor descriptor)
    {
        DecodedPayload payload = DecodePayloadCore(descriptor);
        if (_disposed)
        {
            for (int i = 0; i < payload.Pages.Count; i++)
                payload.Pages[i].Image.Dispose();
            return;
        }
        _readyQueue.Enqueue(payload);
    }

    private static DecodedPayload DecodePayloadCore(SpineAssetDescriptor descriptor)
    {
        try
        {
            if (!File.Exists(descriptor.SkeletonPath))
                return new DecodedPayload { Descriptor = descriptor, Error = $"Skeleton file not found: {descriptor.SkeletonPath}" };
            if (!File.Exists(descriptor.AtlasPath))
                return new DecodedPayload { Descriptor = descriptor, Error = $"Atlas file not found: {descriptor.AtlasPath}" };

            byte[] skelBytes = File.ReadAllBytes(descriptor.SkeletonPath);
            string atlasText = File.ReadAllText(descriptor.AtlasPath);
            List<string> pageNames = ParseAtlasPageNames(atlasText);
            var decodedPages = new List<DecodedPage>(pageNames.Count);

            foreach (string pageName in pageNames)
            {
                string? imagePath = descriptor.ResolveImageFilePath(pageName);
                if (imagePath is null || !File.Exists(imagePath))
                    continue;

                Image? img = LoadImageOffThread(imagePath);
                if (img is not null)
                    decodedPages.Add(new DecodedPage(pageName, img));
            }

            return new DecodedPayload
            {
                Descriptor = descriptor,
                SkeletonBytes = skelBytes,
                AtlasText = atlasText,
                Pages = decodedPages,
            };
        }
        catch (Exception ex)
        {
            return new DecodedPayload { Descriptor = descriptor, Error = ex.Message };
        }
    }

    private static ISpineSkeletonAsset? UploadPayloadOnMainThread(DecodedPayload payload, out string? error)
    {
        error = null;
        var pageMap = new Dictionary<string, ImageTexture>(StringComparer.OrdinalIgnoreCase);

        try
        {
            for (int i = 0; i < payload.Pages.Count; i++)
            {
                DecodedPage p = payload.Pages[i];
                ImageTexture tex = ImageTexture.CreateFromImage(p.Image);
                pageMap[p.AtlasPageName] = tex;
            }

            var resolver = new MainThreadTextureResolver(pageMap);
            return SpineRuntimeRouter.Shared.LoadFromMemory(
                payload.Descriptor.Key,
                payload.SkeletonBytes!,
                payload.Descriptor.IsBinary,
                payload.AtlasText!,
                resolver,
                new SpineLoadOptions(
                    Scale: payload.Descriptor.Scale,
                    ImageRemap: payload.Descriptor.ImageRemap));
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }

    private void StoreInCache(string key, ISpineSkeletonAsset asset)
    {
        if (_cacheMap.TryGetValue(key, out LinkedListNode<CachedEntry>? existing))
        {
            existing.Value.Asset.Dispose();
            _lruList.Remove(existing);
            _cacheMap.Remove(key);
        }

        var node = _lruList.AddLast(new CachedEntry(key, asset));
        _cacheMap[key] = node;

        while (_lruList.Count > _maxCachedAssets && _lruList.First is { } oldest)
        {
            _lruList.RemoveFirst();
            _cacheMap.Remove(oldest.Value.Key);
            oldest.Value.Asset.Dispose();
        }
    }

    private void TouchNode(LinkedListNode<CachedEntry> node)
    {
        if (node != _lruList.Last)
        {
            _lruList.Remove(node);
            _lruList.AddLast(node);
        }
    }

    private static List<string> ParseAtlasPageNames(string atlasText)
    {
        var pages = new List<string>(2);
        using var sr = new StringReader(atlasText);
        string? line;
        bool expectPageHeader = true;
        while ((line = sr.ReadLine()) is not null)
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                expectPageHeader = true;
                continue;
            }
            if (expectPageHeader)
            {
                if (!trimmed.Contains(':'))
                    pages.Add(trimmed);
                expectPageHeader = false;
            }
        }
        return pages;
    }

    private static Image? LoadImageOffThread(string path)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            var img = new Image();
            string ext = Path.GetExtension(path);
            Error err = ext.ToLowerInvariant() switch
            {
                ".webp" => img.LoadWebpFromBuffer(bytes),
                ".png" => img.LoadPngFromBuffer(bytes),
                ".jpg" or ".jpeg" => img.LoadJpgFromBuffer(bytes),
                _ => img.Load(path),
            };
            if (err != Error.Ok || img.GetWidth() <= 0 || img.GetHeight() <= 0)
            {
                img.Dispose();
                return null;
            }
            return img;
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        while (_readyQueue.TryDequeue(out DecodedPayload? p))
        {
            for (int i = 0; i < p.Pages.Count; i++)
                p.Pages[i].Image.Dispose();
        }

        foreach (CachedEntry entry in _lruList)
            entry.Asset.Dispose();
        _lruList.Clear();
        _cacheMap.Clear();
        _inFlight.Clear();
    }

    private sealed class MainThreadTextureResolver(Dictionary<string, ImageTexture> pageMap) : ISpineTextureResolver
    {
        public bool TryResolvePage(
            string atlasPageName,
            bool atlasDeclaredPma,
            IReadOnlyDictionary<string, string>? imageRemap,
            out SpinePageTextureInfo info)
        {
            if (!pageMap.TryGetValue(atlasPageName, out ImageTexture? tex))
            {
                string fileOnly = Path.GetFileName(atlasPageName);
                pageMap.TryGetValue(fileOnly, out tex);
            }

            if (tex is null)
            {
                info = default;
                return false;
            }

            ulong id = GodotSpineTextureRegistry.Register(tex);
            info = new SpinePageTextureInfo(id, tex.GetWidth(), tex.GetHeight(), atlasDeclaredPma);
            return true;
        }

        public void ReleaseTexture(ulong textureId) => GodotSpineTextureRegistry.Release(textureId);
    }
}
