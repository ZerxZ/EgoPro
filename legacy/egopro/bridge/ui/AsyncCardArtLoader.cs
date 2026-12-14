using System.Diagnostics;
using EgoPro.Backend;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 后台仅执行卡图读取与占位像素生成。主线程按帧预算解码和上传，只处理最近一次渲染仍请求的卡片。
/// </summary>
public sealed class AsyncCardArtLoader : IDisposable
{
	private sealed record ArtRequest(string Key, int Code, int Alias, int CardType, int Attribute, int MaxDim)
	{
		public ulong LastVisibleFrame;
	}
	private readonly record struct LoadedArtBytes(ArtRequest Request, byte[] Bytes, string Ext);

	private readonly object _stackLock = new();
	private readonly List<ArtRequest> _lifoStack = new(128);
	private readonly Dictionary<string, ArtRequest> _queuedOrInFlight = new(StringComparer.Ordinal);
	private readonly Queue<LoadedArtBytes> _readyForUpload = new();
	private readonly Dictionary<int, string> _textureKeys = new();
	private readonly SemaphoreSlim _signal = new(0);
	private readonly CancellationTokenSource _cts = new();
	private readonly Task[] _workers;
	private readonly int _lruCapacity;
	private readonly int _readyCapacity;
	private readonly bool _isMobile;
	private ulong _lastRequestFrame;
	private long _artGeneration;

	private volatile ExternalDataMount? _mount;
	private volatile bool _disposed;

	public AsyncCardArtLoader(ExternalDataMount? mount, bool isMobile)
	{
		_mount = mount;
		_isMobile = isMobile;
		_workers = new Task[isMobile ? 1 : 2];
		_lruCapacity = isMobile ? 256 : 512;
		_readyCapacity = isMobile ? 8 : 20;

		for (int i = 0; i < _workers.Length; i++)
			_workers[i] = Task.Run(WorkerLoopAsync);
	}

	public void UpdateMount(ExternalDataMount? mount)
	{
		if (ReferenceEquals(_mount, mount)) return;
		_mount = mount;
		ClearPendingQueue();
	}

	public static string MakeTextureKey(int code, bool highRes) => highRes ? $"dk_hi:{code}" : $"dk_th:{code}";

	private string CachedKey(int code, bool highRes)
	{
		int slot = highRes ? -code : code;
		if (_textureKeys.TryGetValue(slot, out var key)) return key;
		if (_textureKeys.Count >= _lruCapacity * 2) _textureKeys.Clear();
		return _textureKeys[slot] = $"{MakeTextureKey(code, highRes)}:{_artGeneration}";
	}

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

		long generation = _mount?.ArtGeneration ?? 0;
		if (generation != _artGeneration)
		{
			ClearPendingQueue();
			_textureKeys.Clear();
			_artGeneration = generation;
		}
		_lastRequestFrame = host.RenderSerial;
		string key = CachedKey(code, highRes);
		ulong existing = host.TouchTextureLru(key);
		if (existing != 0UL)
			return existing;

		ulong fallbackThumb = highRes ? host.TouchTextureLru(CachedKey(code, false)) : 0UL;

		lock (_stackLock)
		{
			if (!_queuedOrInFlight.TryGetValue(key, out var req))
			{
				if (_lifoStack.Count >= 180)
				{
					ArtRequest dropped = _lifoStack[0];
					_lifoStack.RemoveAt(0);
					_queuedOrInFlight.Remove(dropped.Key);
				}

				int maxDim = highRes ? 420 : (_isMobile ? 180 : 220);
				req = new ArtRequest(key, code, alias, cardType, attribute, maxDim);
				_queuedOrInFlight.Add(key, req);
				_lifoStack.Add(req);
				WakeWorkerLocked();
			}
			req.LastVisibleFrame = _lastRequestFrame;
		}

		return fallbackThumb;
	}

	/// <summary>清除队列并作废未完成的读取，防止切换搜索条件或卡图包后旧图覆盖新图。</summary>
	public void ClearPendingQueue()
	{
		lock (_stackLock)
		{
			_queuedOrInFlight.Clear();
			_lifoStack.Clear();
			_readyForUpload.Clear();
		}
	}

	private void WakeWorkerLocked()
	{
		if (!_disposed && _lifoStack.Count > 0 && _readyForUpload.Count < _readyCapacity &&
			_signal.CurrentCount < _workers.Length)
			_signal.Release();
	}

	private bool TryTakeVisible(out LoadedArtBytes item)
	{
		lock (_stackLock)
		{
			while (_readyForUpload.TryDequeue(out item))
			{
				WakeWorkerLocked();
				_queuedOrInFlight.Remove(item.Request.Key);
				if (item.Request.LastVisibleFrame == _lastRequestFrame) return true;
			}
			return false;
		}
	}

	/// <summary>单张解码不能中断，超过时间预算后其余卡片留到下一帧。</summary>
	public bool PumpGpuUploads(EgoGuiCanvasHost host, int maxPerFrame = 4)
	{
		if (_disposed)
			return false;

		long start = Stopwatch.GetTimestamp();
		double budgetMs = _isMobile ? 1.5 : 2.5;
		if (host.IsTouchScrolling) maxPerFrame = Math.Min(maxPerFrame, _isMobile ? 1 : 2);
		bool uploadedAny = false;
		int count = 0;
		while (count < maxPerFrame && TryTakeVisible(out LoadedArtBytes item))
		{
			try
			{
				using Image img = DecodeImageOnMainThread(item);
				ImageTexture tex = ImageTexture.CreateFromImage(img);
				host.RegisterTextureLru(item.Request.Key, tex, _lruCapacity);
				uploadedAny = true;
			}
			catch
			{
			}
			count++;
			if (Stopwatch.GetElapsedTime(start).TotalMilliseconds >= budgetMs) break;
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
				if (_lifoStack.Count == 0 || _readyForUpload.Count >= _readyCapacity)
					continue;
				int last = _lifoStack.Count - 1;
				req = _lifoStack[last];
				_lifoStack.RemoveAt(last);
			}

			(byte[]? bytes, string ext) = ReadCardBytesOnWorker(req);
			bytes ??= GenerateProceduralPixels(req.Code, req.CardType, req.Attribute);
			lock (_stackLock)
			{
				if (!_disposed && ReferenceEquals(_queuedOrInFlight.GetValueOrDefault(req.Key), req))
					_readyForUpload.Enqueue(new LoadedArtBytes(req, bytes, ext));
				WakeWorkerLocked();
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
					return (bytes, Path.HasExtension(path) ? Path.GetExtension(path).ToLowerInvariant() : ".jpg");
			}
			catch
			{
			}
		}

		return (null, "");
	}

	private static Image DecodeImageOnMainThread(LoadedArtBytes item)
	{
		var req = item.Request;
		if (item.Ext.Length > 0)
		{
			byte[] data = item.Bytes;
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
				if (maxSide > req.MaxDim && req.MaxDim > 32)
				{
					float ratio = (float)req.MaxDim / maxSide;
					int nw = Math.Max(1, (int)MathF.Round(img.GetWidth() * ratio));
					int nh = Math.Max(1, (int)MathF.Round(img.GetHeight() * ratio));
					img.Resize(nw, nh, Image.Interpolation.Bilinear);
				}
				return img;
			}
			img.Dispose();
		}

		byte[] fallback = item.Ext.Length == 0 ? item.Bytes : GenerateProceduralPixels(req.Code, req.CardType, req.Attribute);
		return Image.CreateFromData(PlaceholderWidth, PlaceholderHeight, false, Image.Format.Rgba8, fallback);
	}

	private const int PlaceholderWidth = 72;
	private const int PlaceholderHeight = 104;

	private static byte[] GenerateProceduralPixels(int code, int cardType, int attribute)
	{
		const int w = PlaceholderWidth;
		const int h = PlaceholderHeight;
		var pixels = new byte[w * h * 4];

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

				int offset = (y * w + x) * 4;
				pixels[offset] = (byte)(col.R * 255f);
				pixels[offset + 1] = (byte)(col.G * 255f);
				pixels[offset + 2] = (byte)(col.B * 255f);
				pixels[offset + 3] = 255;
			}
		}

		return pixels;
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
		ClearPendingQueue();
		_cts.Cancel();
		_ = DisposeWorkersAsync();
	}

	private async Task DisposeWorkersAsync()
	{
		try { await Task.WhenAll(_workers).ConfigureAwait(false); }
		finally
		{
			_signal.Dispose();
			_cts.Dispose();
		}
	}
}
