using EgoGui.Core;
using EgoPro.Backend;
using Godot;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.GodotBridge.UI;

/// <summary>卡图导出、原图查找与离屏绘制生命周期。</summary>
public static partial class CyberProceduralCardRenderer
{
	// =========================================================================
	// 2. High-Resolution 720×1048 PNG Export (Full Procedural Card OR Raw Art)
	// =========================================================================

	public static void RequestSaveCardImage(
		EgoGuiCanvasHost host,
		ExternalDataMount? mount,
		string savesRoot,
		in CardRenderSpec spec,
		bool exportCompositeFullCard,
		Action<bool, string> onCompleted)
	{
		if (Engine.IsEditorHint())
		{
			onCompleted(false, ViewText.Get("ui.components.cyber_procedural_card_renderer.request_save_card_image.false"));
			return;
		}

		string exportDir = Path.Combine(
			string.IsNullOrWhiteSpace(savesRoot) ? OS.GetUserDataDir() : savesRoot,
			"exported_cards");
		try { Directory.CreateDirectory(exportDir); } catch { }

		string safeName = SanitizeFileName(string.IsNullOrWhiteSpace(spec.Name) ? $"card_{spec.Code}" : spec.Name);
		string suffix = exportCompositeFullCard ? "card" : "art";
		string defaultFileName = $"{spec.Code}_{safeName}_{suffix}.png";
		string fallbackPath = Path.Combine(exportDir, defaultFileName);

		CardRenderSpec capturedSpec = spec;
		if (DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			DisplayServer.FileDialogShow(
				exportCompositeFullCard ? ViewText.Get("ui.components.cyber_procedural_card_renderer.request_save_card_image.false.2") : ViewText.Get("ui.components.cyber_procedural_card_renderer.request_save_card_image.false.3"),
				exportDir,
				defaultFileName,
				false,
				DisplayServer.FileDialogMode.SaveFile,
				[ViewText.Get("ui.components.cyber_procedural_card_renderer.request_save_card_image.false.4")],
				Callable.From<bool, string[], int>((status, paths, _) =>
				{
					if (!status || paths.Length == 0 || string.IsNullOrWhiteSpace(paths[0]))
						return;
					string targetPath = paths[0].EndsWith(".png", StringComparison.OrdinalIgnoreCase)
						? paths[0]
						: paths[0] + ".png";
					Callable.From(() =>
						ExecuteExportToPath(host, mount, in capturedSpec, exportCompositeFullCard, targetPath, onCompleted)).CallDeferred();
				}));
			return;
		}

		ExecuteExportToPath(host, mount, in capturedSpec, exportCompositeFullCard, fallbackPath, onCompleted);
	}

	private static void ExecuteExportToPath(
		EgoGuiCanvasHost host,
		ExternalDataMount? mount,
		in CardRenderSpec spec,
		bool exportCompositeFullCard,
		string destPath,
		Action<bool, string> onCompleted)
	{
		try
		{
			string? parent = Path.GetDirectoryName(destPath);
			if (!string.IsNullOrEmpty(parent))
				Directory.CreateDirectory(parent);

			Image? artImage = LoadFullResArtworkImage(host, mount, in spec);

			if (!exportCompositeFullCard)
			{
				if (artImage is null || artImage.IsEmpty())
				{
					onCompleted(false, ViewText.Get("ui.components.cyber_procedural_card_renderer.execute_export_to_path.false"));
					return;
				}
				Error err = artImage.SavePng(destPath);
				onCompleted(err == Error.Ok, err == Error.Ok ? ViewText.Format("ui.components.cyber_procedural_card_renderer.execute_export_to_path", ("dest_path", destPath)) : ViewText.Format("ui.components.cyber_procedural_card_renderer.execute_export_to_path.2", ("err", err)));
				return;
			}

			// Render crisp 720×1048 Procedural Composite Full Card via transient offscreen SubViewport (1 GPU frame!)
			Texture2D? artTex = artImage is not null && !artImage.IsEmpty()
				? ImageTexture.CreateFromImage(artImage)
				: (host.TryGetRegisteredTexture(spec.ArtTextureId, out Texture2D? existingTex) ? existingTex : null);

			_ = ExportCompositeAsync(host, spec, artTex, destPath, onCompleted);
		}
		catch (Exception ex)
		{
			onCompleted(false, $"导出卡图异常：{ex.Message}");
		}
	}

	private static async Task ExportCompositeAsync(
		EgoGuiCanvasHost host, CardRenderSpec spec, Texture2D? artTex, string destPath,
		Action<bool, string> onCompleted)
	{
		SubViewport? vp = null;
		try
		{
			// 离屏画布只绘制一次，首次导出也要等到卡面字体就绪。
			await host.CardSkin.Fonts.PrepareForExportAsync(spec.Name);
			if (!GodotObject.IsInstanceValid(host) || host.IsQueuedForDeletion())
				return;
			if (!host.IsInsideTree() || host.GetTree() is not { } tree)
			{
				onCompleted(false, ViewText.Get("ui.components.cyber_procedural_card_renderer.execute_export_to_path.false.2"));
				return;
			}

			vp = new SubViewport
			{
				Size = new Vector2I(ExportWidth, ExportHeight),
				TransparentBg = true,
				Disable3D = true,
				RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
				RenderTargetClearMode = SubViewport.ClearMode.Always,
			};

			var drawer = new ExportCardCanvasControl(spec, artTex, host);
			drawer.Size = new Vector2(ExportWidth, ExportHeight);
			vp.AddChild(drawer);
			host.AddChild(vp);
			drawer.QueueRedraw();

			await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
			await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

			if (!GodotObject.IsInstanceValid(vp) || !GodotObject.IsInstanceValid(host) || host.IsQueuedForDeletion())
				return;

			using Image? img = vp.GetTexture()?.GetImage();
			if (img is null || img.IsEmpty())
			{
				onCompleted(false, ViewText.Get("ui.components.cyber_procedural_card_renderer.capture_sub_viewport_after_frame_async.false"));
				return;
			}

			Error err = img.SavePng(destPath);
			onCompleted(err == Error.Ok, err == Error.Ok ? ViewText.Format("ui.components.cyber_procedural_card_renderer.capture_sub_viewport_after_frame_async", ("dest_path", destPath)) : ViewText.Format("ui.components.cyber_procedural_card_renderer.capture_sub_viewport_after_frame_async.2", ("err", err)));
		}
		catch (Exception ex)
		{
			if (GodotObject.IsInstanceValid(host) && !host.IsQueuedForDeletion())
				onCompleted(false, $"导出卡图异常：{ex.Message}");
		}
		finally
		{
			if (vp is not null && GodotObject.IsInstanceValid(vp))
				vp.QueueFree();
		}
	}

	private static Image? LoadFullResArtworkImage(EgoGuiCanvasHost host, ExternalDataMount? mount, in CardRenderSpec spec)
	{
		if (mount is not null && spec.Code > 0)
		{
			try
			{
				string? path = mount.ResolveCardArtPath(spec.Code, spec.Alias);
				if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
				{
					byte[] bytes = File.ReadAllBytes(path);
					if (bytes.Length > 16)
					{
						var img = new Image();
						string ext = Path.GetExtension(path).ToLowerInvariant();
						Error err = ext switch
						{
							".png" => img.LoadPngFromBuffer(bytes),
							".webp" => img.LoadWebpFromBuffer(bytes),
							".bmp" => img.LoadBmpFromBuffer(bytes),
							_ => img.LoadJpgFromBuffer(bytes),
						};
						if (err != Error.Ok || img.IsEmpty())
							err = img.LoadPngFromBuffer(bytes);
						if (err != Error.Ok || img.IsEmpty())
							err = img.LoadJpgFromBuffer(bytes);
						if (err == Error.Ok && !img.IsEmpty())
							return img;
					}
				}
			}
			catch
			{
			}
		}

		if (host.TryGetRegisteredTexture(spec.ArtTextureId, out Texture2D? tex) && tex is not null)
		{
			Image? fallback = tex.GetImage();
			if (fallback is not null && !fallback.IsEmpty())
				return fallback;
		}
		return null;
	}

	private static string SanitizeFileName(string raw)
	{
		char[] invalid = Path.GetInvalidFileNameChars();
		Span<char> buf = stackalloc char[Math.Min(48, raw.Length)];
		int len = 0;
		for (int i = 0; i < raw.Length && len < buf.Length; i++)
		{
			char ch = raw[i];
			buf[len++] = Array.IndexOf(invalid, ch) >= 0 || char.IsWhiteSpace(ch) ? '_' : ch;
		}
		return len > 0 ? new string(buf[..len]) : "card";
	}
}
