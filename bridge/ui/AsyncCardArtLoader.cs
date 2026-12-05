using System.Collections.Concurrent;
using EgoPro.Backend;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 高性能异步卡图加载管线（专为卡组编辑器 15,000+ 卡池流畅滚屏设计，100% 线程安全零跨线程 Godot Object 分配）：
/// - <b>LIFO 优先栈</b>：最新滚入视口的卡片优先加载，快速滚屏自动淘汰旧请求；
/// - <b>纯 C# 工作线程 I/O</b>：在后台线程完成 <c>pics.zip</c>/<c>.ypk</c> 解包解析与原始图片字节读取（零 Godot C++ 跨线程调用）；
/// - <b>主线程预算解码 + 有界 LRU 显存回收</b>：每帧按配额（桌面 4 / 移动 2）解码缩放并上传 GPU，写入 LRU（桌面 512 / 移动 256），绝不泄漏显存。
/// </summary>
public sealed class AsyncCardArtLoader : IDisposable
{
	private readonly record struct ArtRequest(string Key, int Code, int Alias, int CardType, int Attribute, int MaxDim);
	private readonly record struct LoadedArtBytes(string Key, int Code, int CardType, int Attribute, int MaxDim, byte[]? Bytes, string Ext);

	private readonly object _stackLock = new();
	private readonly List<ArtRequest> _lifoStack = new(128);
	private readonly HashSet<string> _queuedOrInFlight = new(StringComparer.Ordinal);
	private readonly ConcurrentQueue<LoadedArtBytes> _readyForUpload = new();
	private readonly SemaphoreSlim _signal = new(0);
	private readonly CancellationTokenSource _cts = new();
	private readonly int _workerCount;
	private readonly int _lruCapacity;

	private volatile ExternalDataMount? _mount;
	private volatile bool _disposed;

	public AsyncCardArtLoader(ExternalDataMount? mount, bool isMobile)
	{
		_mount = mount;
		_workerCount = isMobile ? 1 : 2;
		_lruCapacity = isMobile ? 256 : 512;

		for (int i = 0; i < _workerCount; i++)
			_ = Task.Run(WorkerLoopAsync);
	}

	public void UpdateMount(ExternalDataMount? mount) => _mount = mount;

	public static string MakeTextureKey(int code, bool highRes) => highRes ? $"dk_hi:{code}" : $"dk_th:{code}";

	/// <summary>
	/// 查询卡图纹理 ID；若已在 GPU LRU 缓存中则零延迟命中，否则压入 LIFO 后台读取栈并返回 0（前端自动渲染卡框占位色）。
	/// </summary>
	public ulong RequestOrGetTextureId(
		EgoGuiCanvasHost host,
		int code,
		int alias,
		int cardType,
		int attribute,
		bool highRes = false)
	{
		if (code <= 0 || _disposed)
			return 0UL;

		string key = MakeTextureKey(code, highRes);
		ulong existing = host.TouchTextureLru(key);
		if (existing != 0UL)
			return existing;

		ulong fallbackThumb = highRes ? host.TouchTextureLru(MakeTextureKey(code, false)) : 0UL;

		lock (_stackLock)
		{
			if (_queuedOrInFlight.Add(key))
			{
				if (_lifoStack.Count >= 180)
				{
					ArtRequest dropped = _lifoStack[0];
					_lifoStack.RemoveAt(0);
					_queuedOrInFlight.Remove(dropped.Key);
				}

				int maxDim = highRes ? 420 : (EgoGuiCanvasHost.IsMobilePlatform ? 180 : 220);
				_lifoStack.Add(new ArtRequest(key, code, alias, cardType, attribute, maxDim));
				_signal.Release();
			}
		}

		return fallbackThumb;
	}

	/// <summary>切换卡组或搜索条件变化时立即丢弃尚未开始的旧排队请求（参考 YGOPro2 clearUnloaded）。</summary>
	public void ClearPendingQueue()
	{
		lock (_stackLock)
		{
			foreach (ArtRequest req in _lifoStack)
				_queuedOrInFlight.Remove(req.Key);
			_lifoStack.Clear();
		}
	}

	/// <summary>主线程每帧按预算解码并上传少量纹理到 GPU 并写入 LRU 缓存，彻底杜绝掉帧与跨线程安全隐患。</summary>
	public bool PumpGpuUploads(EgoGuiCanvasHost host, int maxPerFrame = 4)
	{
		if (_disposed)
			return false;

		bool uploadedAny = false;
		int count = 0;
		while (count < maxPerFrame && _readyForUpload.TryDequeue(out LoadedArtBytes item))
		{
			try
			{
				Image img = DecodeImageOnMainThread(item);
				ImageTexture tex = ImageTexture.CreateFromImage(img);
				host.RegisterTextureLru(item.Key, tex, _lruCapacity);
				uploadedAny = true;
			}
			catch
			{
			}
			finally
			{
				lock (_stackLock)
					_queuedOrInFlight.Remove(item.Key);
			}
			count++;
		}
		return uploadedAny;
	}

	private async Task WorkerLoopAsync()
	{
		CancellationToken ct = _cts.Token;
		while (!ct.IsCancellationRequested)
		{
			try
			{
				await _signal.WaitAsync(ct).ConfigureAwait(false);
			}
			catch (OperationCanceledException)
			{
				break;
			}

			ArtRequest req;
			lock (_stackLock)
			{
				if (_lifoStack.Count == 0)
					continue;
				int last = _lifoStack.Count - 1;
				req = _lifoStack[last];
				_lifoStack.RemoveAt(last);
			}

			try
			{
				(byte[]? bytes, string ext) = ReadCardBytesOnWorker(req);
				if (!ct.IsCancellationRequested)
					_readyForUpload.Enqueue(new LoadedArtBytes(req.Key, req.Code, req.CardType, req.Attribute, req.MaxDim, bytes, ext));
				else
					lock (_stackLock) _queuedOrInFlight.Remove(req.Key);
			}
			catch
			{
				lock (_stackLock) _queuedOrInFlight.Remove(req.Key);
			}
		}
	}

	private (byte[]? Bytes, string Ext) ReadCardBytesOnWorker(ArtRequest req)
	{
		ExternalDataMount? mount = _mount;
		string? path = null;
		if (mount is not null)
		{
			try { path = mount.ResolveCardArtPath(req.Code, req.Alias); }
			catch { path = null; }
		}

		if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
		{
			try
			{
				byte[] bytes = File.ReadAllBytes(path);
				if (bytes.Length > 16)
					return (bytes, Path.GetExtension(path).ToLowerInvariant());
			}
			catch
			{
			}
		}

		return (null, "");
	}

	private static Image DecodeImageOnMainThread(LoadedArtBytes item)
	{
		if (item.Bytes is { Length: > 16 } data)
		{
			var img = new Image();
			Error err = item.Ext switch
			{
				".png" => img.LoadPngFromBuffer(data),
				".webp" => img.LoadWebpFromBuffer(data),
				".bmp" => img.LoadBmpFromBuffer(data),
				_ => img.LoadJpgFromBuffer(data),
			};
			if (err != Error.Ok || img.IsEmpty())
			{
				// 兜底自动尝试常见格式（处理扩展名与内容不一致的外部卡图包）
				err = img.LoadJpgFromBuffer(data);
				if (err != Error.Ok || img.IsEmpty())
					err = img.LoadPngFromBuffer(data);
				if (err != Error.Ok || img.IsEmpty())
					err = img.LoadWebpFromBuffer(data);
			}
			if (err == Error.Ok && !img.IsEmpty())
			{
				int maxSide = Math.Max(img.GetWidth(), img.GetHeight());
				if (maxSide > item.MaxDim && item.MaxDim > 32)
				{
					float ratio = (float)item.MaxDim / maxSide;
					int nw = Math.Max(1, (int)MathF.Round(img.GetWidth() * ratio));
					int nh = Math.Max(1, (int)MathF.Round(img.GetHeight() * ratio));
					img.Resize(nw, nh, Image.Interpolation.Bilinear);
				}
				return img;
			}
		}

		return GenerateProceduralCardImage(item.Code, item.CardType, item.Attribute);
	}

	private static Image GenerateProceduralCardImage(int code, int cardType, int attribute)
	{
		const int w = 72;
		const int h = 104;
		Image img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);

		Color baseCol = ResolveAttributeColor(attribute, cardType);
		Color dark = baseCol.Darkened(0.62f);
		Color glow = baseCol.Lightened(0.38f);
		int seed = Math.Abs((code * 1103515245 + 12345) & 0x7FFFFFFF);

		for (int y = 0; y < h; y++)
		{
			float ty = (float)y / (h - 1);
			for (int x = 0; x < w; x++)
			{
				float tx = (float)x / (w - 1);
				float dx = tx - 0.5f;
				float dy = ty - 0.44f;
				float dist = MathF.Sqrt(dx * dx + dy * dy);
				Color col = dark.Lerp(baseCol, Math.Clamp(1f - dist * 1.35f, 0f, 1f));

				int gx = (int)(MathF.Abs(x - 36f) / 3f);
				int gy = (int)(y / 3f);
				if (gx <= 7 && gy >= 5 && gy <= 23)
				{
					int hbit = ((seed >> ((gx + gy * 3) % 24)) ^ (gx * 7 + gy * 13)) & 3;
					if (hbit == 0 && dist < 0.38f) col = glow;
					else if (hbit == 1 && dist < 0.32f) col = baseCol.Lightened(0.18f);
				}

				if (x < 2 || x >= w - 2 || y < 2 || y >= h - 2)
					col = glow;

				img.SetPixel(x, y, col);
			}
		}

		return img;
	}

	private static Color ResolveAttributeColor(int attribute, int cardType)
	{
		if ((cardType & 0x2) != 0) return new Color(0.16f, 0.68f, 0.56f);
		if ((cardType & 0x4) != 0) return new Color(0.74f, 0.24f, 0.56f);
		return attribute switch
		{
			0x01 => new Color(0.68f, 0.52f, 0.28f),
			0x02 => new Color(0.20f, 0.54f, 0.88f),
			0x04 => new Color(0.88f, 0.30f, 0.20f),
			0x08 => new Color(0.24f, 0.74f, 0.48f),
			0x10 => new Color(0.90f, 0.76f, 0.30f),
			0x20 => new Color(0.52f, 0.28f, 0.82f),
			0x40 => new Color(0.95f, 0.84f, 0.42f),
			_ => new Color(0.38f, 0.62f, 0.86f),
		};
	}

	public void Dispose()
	{
		if (_disposed) return;
		_disposed = true;
		try { _cts.Cancel(); } catch { }
		try { _cts.Dispose(); } catch { }
		try { _signal.Dispose(); } catch { }
		while (_readyForUpload.TryDequeue(out _)) { }
	}
}
