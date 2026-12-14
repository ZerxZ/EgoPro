using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	private int MountWorkspacePackages(EgoProWorkspaceLocator ws)
	{
		if (Engine.IsEditorHint())
			return 0;

		int newlyMounted = 0;
		foreach (string pckPath in ws.EnumeratePackagePckFiles())
		{
			if (_mountedPckPaths.Contains(pckPath) || !System.IO.File.Exists(pckPath))
				continue;
			try
			{
				if (ProjectSettings.LoadResourcePack(pckPath, replaceFiles: true))
				{
					_mountedPckPaths.Add(pckPath);
					newlyMounted++;
				}
			}
			catch (Exception ex)
			{
				GD.PushWarning($"[BackendBridge] Failed to mount package .pck '{pckPath}': {ex.Message}");
			}
		}

		return newlyMounted;
	}

	/// <summary>
	/// 在 Android APK（或未附带散装外置目录的单包发行版）首次启动时，将包内 <c>res://data/</c>、<c>res://scripts/</c>、
	/// <c>res://localization/</c> 幂等释放到可写工作区目录（不覆盖用户已自定义修改的同名文件），
	/// 确保纯 C# 后端 <see cref="DuelBackendService"/> 在移动端沙箱下 100% 完整加载外置 <c>.erc</c>/<c>.ers</c>/<c>.erk</c>/<c>.lua</c>。
	/// </summary>
	private static void ExtractBundledCoreContentIfNeeded(EgoProWorkspaceLocator ws)
	{
		if (Engine.IsEditorHint() || ws.ResolutionSource is "godot_project" or "explicit" or "cli_arg" or "env_var")
			return;

		ExtractResDirectoryIfMissing("res://data", ws.DataRoot);
		ExtractResDirectoryIfMissing("res://scripts", ws.ScriptsRoot);
		ExtractResDirectoryIfMissing("res://localization", ws.LocalizationRoot);
		ExtractResDirectoryIfMissing("res://mods", ws.ModsRoot);
	}

	private static void ExtractResDirectoryIfMissing(string resRoot, string destRoot)
	{
		if (string.IsNullOrWhiteSpace(destRoot))
			return;

		using DirAccess? check = DirAccess.Open(resRoot);
		if (check is null)
			return;

		var relFiles = new List<string>();
		CollectBundledResFilesRecursive(resRoot, string.Empty, relFiles);
		if (relFiles.Count == 0)
			return;

		string fullDestRoot;
		try
		{
			fullDestRoot = System.IO.Path.GetFullPath(destRoot);
			System.IO.Directory.CreateDirectory(fullDestRoot);
		}
		catch
		{
			return;
		}

		string rootPrefix = fullDestRoot.EndsWith(System.IO.Path.DirectorySeparatorChar)
			? fullDestRoot
			: fullDestRoot + System.IO.Path.DirectorySeparatorChar;

		foreach (string rel in relFiles)
		{
			if (rel.EndsWith(".import", StringComparison.OrdinalIgnoreCase) ||
				rel.EndsWith(".uid", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			string destPath = System.IO.Path.GetFullPath(
				System.IO.Path.Combine(fullDestRoot, rel.Replace('/', System.IO.Path.DirectorySeparatorChar)));
			if (!destPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
				continue;

			// 幂等保护：用户已在开放目录编辑或放置的文件绝不覆盖
			if (System.IO.File.Exists(destPath))
				continue;

			try
			{
				using Godot.FileAccess? src = Godot.FileAccess.Open($"{resRoot}/{rel}", Godot.FileAccess.ModeFlags.Read);
				if (src is null)
					continue;

				string? parent = System.IO.Path.GetDirectoryName(destPath);
				if (!string.IsNullOrEmpty(parent))
					System.IO.Directory.CreateDirectory(parent);

				byte[] bytes = src.GetBuffer((long)src.GetLength());
				System.IO.File.WriteAllBytes(destPath, bytes);
			}
			catch (Exception ex)
			{
				GD.PushWarning($"[BackendBridge] Failed to extract core content '{resRoot}/{rel}': {ex.Message}");
			}
		}
	}

	private static void CollectBundledResFilesRecursive(string resDir, string relPrefix, List<string> output)
	{
		using DirAccess? dir = DirAccess.Open(resDir);
		if (dir is null)
			return;

		dir.ListDirBegin();
		while (true)
		{
			string entry = dir.GetNext();
			if (string.IsNullOrEmpty(entry))
				break;
			if (entry is "." or "..")
				continue;

			string childRes = $"{resDir}/{entry}";
			string childRel = string.IsNullOrEmpty(relPrefix) ? entry : $"{relPrefix}/{entry}";
			if (dir.CurrentIsDir())
			{
				CollectBundledResFilesRecursive(childRes, childRel, output);
			}
			else
			{
				string? norm = NormalizeRelativeByodPath(childRel);
				if (norm is not null)
					output.Add(norm);
			}
		}
		dir.ListDirEnd();
	}

	/// <summary>
	/// 若发行包（主要为可选 BYOD 私有构建的 Android APK）内嵌了 <c>res://byod_pack/</c>，
	/// 首次启动时按 256 KiB 分块流式释放到开放目录 <c>external_data/</c>，
	/// 后续启动按文件字节大小跳过已释放文件，避免重复拷贝与高内存峰值。
	/// 默认零版权公开发行包不含 <c>res://byod_pack/</c>，此方法直接 0 开销返回。
	/// </summary>
	private static void ExtractBundledByodPackIfPresent(string targetExternalDataRoot)
	{
		if (Engine.IsEditorHint() || string.IsNullOrWhiteSpace(targetExternalDataRoot))
			return;

		const string PackRoot = "res://byod_pack";
		const string ManifestResPath = PackRoot + "/byod_manifest.json";

		bool hasManifest = Godot.FileAccess.FileExists(ManifestResPath);
		bool hasPackDir = DirAccess.DirExistsAbsolute(PackRoot);
		if (!hasManifest && !hasPackDir)
			return;

		var relativeFiles = new List<string>();
		if (hasManifest)
		{
			try
			{
				string json = Godot.FileAccess.GetFileAsString(ManifestResPath);
				string[]? entries = System.Text.Json.JsonSerializer.Deserialize<string[]>(json);
				if (entries is not null)
				{
					foreach (string raw in entries)
					{
						string? norm = NormalizeRelativeByodPath(raw);
						if (norm is not null)
							relativeFiles.Add(norm);
					}
				}
			}
			catch (Exception ex)
			{
				GD.PushWarning($"[BackendBridge] Failed to parse '{ManifestResPath}': {ex.Message}");
			}
		}

		if (relativeFiles.Count == 0 && hasPackDir)
		{
			CollectBundledByodFilesRecursive(PackRoot, string.Empty, relativeFiles);
		}

		if (relativeFiles.Count == 0)
			return;

		string targetFullRoot = System.IO.Path.GetFullPath(targetExternalDataRoot);
		System.IO.Directory.CreateDirectory(targetFullRoot);

		int extractedCount = 0;
		const int ChunkSize = 256 * 1024;
		foreach (string relPath in relativeFiles.Distinct(StringComparer.Ordinal))
		{
			string resPath = $"{PackRoot}/{relPath}";
			string destPath = System.IO.Path.GetFullPath(
				System.IO.Path.Combine(targetFullRoot, relPath.Replace('/', System.IO.Path.DirectorySeparatorChar)));

			// 路径穿越防护：确保所有释放文件严格落在 external_data/ 目录内
			string rootPrefix = targetFullRoot.EndsWith(System.IO.Path.DirectorySeparatorChar)
				? targetFullRoot
				: targetFullRoot + System.IO.Path.DirectorySeparatorChar;
			if (!destPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
				continue;

			try
			{
				using Godot.FileAccess? src = Godot.FileAccess.Open(resPath, Godot.FileAccess.ModeFlags.Read);
				if (src is null)
					continue;

				ulong srcLength = src.GetLength();
				if (System.IO.File.Exists(destPath))
				{
					var existingInfo = new System.IO.FileInfo(destPath);
					if ((ulong)existingInfo.Length == srcLength)
						continue;
				}

				string? parentDir = System.IO.Path.GetDirectoryName(destPath);
				if (!string.IsNullOrEmpty(parentDir))
					System.IO.Directory.CreateDirectory(parentDir);

				string tempPath = destPath + ".extracting";
				using (var dst = new System.IO.FileStream(
					tempPath,
					System.IO.FileMode.Create,
					System.IO.FileAccess.Write,
					System.IO.FileShare.None,
					bufferSize: ChunkSize))
				{
					ulong remaining = srcLength;
					while (remaining > 0)
					{
						int toRead = (int)Math.Min((ulong)ChunkSize, remaining);
						byte[] chunk = src.GetBuffer(toRead);
						if (chunk.Length == 0)
							break;
						dst.Write(chunk, 0, chunk.Length);
						remaining -= (ulong)chunk.Length;
					}
				}

				System.IO.File.Move(tempPath, destPath, overwrite: true);
				extractedCount++;
			}
			catch (Exception ex)
			{
				GD.PushWarning($"[BackendBridge] Failed to extract bundled BYOD file '{resPath}': {ex.Message}");
			}
		}

		if (extractedCount > 0)
			GD.Print($"[BackendBridge] Extracted {extractedCount} bundled BYOD pack file(s) into '{targetFullRoot}'.");
	}

	private static string? NormalizeRelativeByodPath(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
			return null;

		string normalized = raw.Trim().Replace('\\', '/').TrimStart('/');
		if (normalized.Length == 0 ||
			normalized.Equals("byod_manifest.json", StringComparison.OrdinalIgnoreCase) ||
			normalized.EndsWith(".import", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}

		string[] parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length == 0)
			return null;

		foreach (string part in parts)
		{
			if (part == "." || part == ".." || part.Contains(':'))
				return null;
		}

		return string.Join('/', parts);
	}

	private static void CollectBundledByodFilesRecursive(string resDir, string relPrefix, List<string> output)
	{
		using DirAccess? dir = DirAccess.Open(resDir);
		if (dir is null)
			return;

		dir.ListDirBegin();
		while (true)
		{
			string entry = dir.GetNext();
			if (string.IsNullOrEmpty(entry))
				break;
			if (entry == "." || entry == "..")
				continue;

			string childRes = $"{resDir}/{entry}";
			string childRel = string.IsNullOrEmpty(relPrefix) ? entry : $"{relPrefix}/{entry}";
			if (dir.CurrentIsDir())
			{
				CollectBundledByodFilesRecursive(childRes, childRel, output);
			}
			else
			{
				string? norm = NormalizeRelativeByodPath(childRel);
				if (norm is not null)
					output.Add(norm);
			}
		}
		dir.ListDirEnd();
	}
}
