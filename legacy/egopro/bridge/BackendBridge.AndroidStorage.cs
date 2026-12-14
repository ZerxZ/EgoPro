using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	// ---------------- BYOD MDPro3 / YGOPro / YGOMobile 外部素材导入与持久化设置 ----------------

	private static bool IsAndroidPlatform() =>
		OS.HasFeature("android") || string.Equals(OS.GetName(), "Android", StringComparison.OrdinalIgnoreCase);

	private static bool HasAndroidAllFilesAccess()
	{
		if (!IsAndroidPlatform())
			return true;

		bool knownApi = TryGetAndroidApiLevel(out int apiLevel);
		bool isApi30Plus = !knownApi || apiLevel >= 30;

		try
		{
			// Godot 4.7.2 PermissionsUtil.getGrantedPermissions(context) 内部直接查询：
			// - API >= 30: Environment.isExternalStorageManager() -> 返回 "android.permission.MANAGE_EXTERNAL_STORAGE"
			// - API <  30: ContextCompat.checkSelfPermission(READ_EXTERNAL_STORAGE)
			// 绝对不以 Directory.Exists / File.Exists / pics 目录列举作假阳性兜底。
			string[] granted = OS.GetGrantedPermissions();
			if (isApi30Plus)
			{
				return granted.Any(static p =>
					p.Equals("android.permission.MANAGE_EXTERNAL_STORAGE", StringComparison.OrdinalIgnoreCase) ||
					p.EndsWith(".MANAGE_EXTERNAL_STORAGE", StringComparison.OrdinalIgnoreCase));
			}

			return granted.Any(static p =>
				p.Equals("android.permission.READ_EXTERNAL_STORAGE", StringComparison.OrdinalIgnoreCase) ||
				p.EndsWith(".READ_EXTERNAL_STORAGE", StringComparison.OrdinalIgnoreCase));
		}
		catch (Exception ex)
		{
			GD.PushWarning($"[BackendBridge] OS.GetGrantedPermissions() failed: {ex.Message}");
		}

		// 仅当 GetGrantedPermissions() 异常时才验证能否真正 open+read 非媒体核心文件
		string[] strictFiles =
		[
			"/storage/emulated/0/YGOMobile/cards.cdb",
			"/storage/emulated/0/YGOMobile/pics.zip",
			"/storage/emulated/0/ygocore/cards.cdb",
			"/storage/emulated/0/YGOPro/cards.cdb",
			"/storage/emulated/0/MDPro3/Data/locales/zh-CN/cards.cdb",
			"/storage/emulated/0/EgoPro/external_data/cards.cdb",
		];
		foreach (string file in strictFiles)
		{
			if (ExternalDataMount.CanOpenFileForRead(file))
				return true;
		}

		return false;
	}

	private static bool TryGetAndroidApiLevel(out int apiLevel)
	{
		apiLevel = 0;
		if (!IsAndroidPlatform())
			return false;
		try
		{
			string ver = OS.GetVersion();
			if (string.IsNullOrWhiteSpace(ver))
				return false;
			int dot = ver.IndexOf('.');
			string head = dot > 0 ? ver[..dot] : ver;
			if (int.TryParse(head, out int major))
			{
				// Godot OS.GetVersion() 在 Android 返回 Android 版本号（如 "13" / "14"）或 API 级别（如 "33"）
				apiLevel = major >= 21 ? major : major switch
				{
					>= 15 => 35,
					14 => 34,
					13 => 33,
					12 => 31,
					11 => 30,
					10 => 29,
					9 => 28,
					8 => 26,
					7 => 24,
					_ => 30,
				};
				return true;
			}
		}
		catch { }
		return false;
	}

	/// <summary>
	/// 统一触发 Android 外部存储授权请求：
	/// - Android 11+ (API 30+) 调用 <c>OS.RequestPermission("android.permission.MANAGE_EXTERNAL_STORAGE")</c>
	///   经 Godot <c>PermissionsUtil</c> 直接启动系统「所有文件访问权限 (EgoPro)」设置页；
	/// - Android 10 及以下 (API &lt; 30) 调用 <c>OS.RequestPermissions()</c> 弹出标准存储权限对话框（与 gEmuera 对齐）。
	/// 返回 <c>true</c> 表示当前已具备访问权限，无需再等待系统页返回。
	/// </summary>
	private static bool RequestAndroidStoragePermissionCore(string reason = "manual")
	{
		if (!IsAndroidPlatform())
			return true;

		bool knownApi = TryGetAndroidApiLevel(out int apiLevel);
		bool isApi30Plus = !knownApi || apiLevel >= 30;
		if (HasAndroidAllFilesAccess())
		{
			GD.Print($"[BackendBridge] Android storage permission already granted (reason={reason}, api={apiLevel}).");
			return true;
		}

		bool skippedOrAlreadyGranted = false;
		if (isApi30Plus)
		{
			try
			{
				skippedOrAlreadyGranted = OS.RequestPermission("android.permission.MANAGE_EXTERNAL_STORAGE");
				GD.Print($"[BackendBridge] OS.RequestPermission(MANAGE_EXTERNAL_STORAGE) => {skippedOrAlreadyGranted} (reason={reason}, api={apiLevel})");
			}
			catch (Exception ex)
			{
				GD.PushWarning($"[BackendBridge] RequestPermission(MANAGE_EXTERNAL_STORAGE) failed: {ex.Message}");
				skippedOrAlreadyGranted = true;
			}
		}

		// 在 Android 10 (API 29) 及以下，或 MANAGE_EXTERNAL_STORAGE 被跳过但仍无访问权限时，触发标准运行时权限弹窗（参考 gEmuera）
		if ((!isApi30Plus || skippedOrAlreadyGranted) && !HasAndroidAllFilesAccess())
		{
			try
			{
				bool allGranted = OS.RequestPermissions();
				GD.Print($"[BackendBridge] OS.RequestPermissions() fallback => {allGranted} (reason={reason}, api={apiLevel})");
			}
			catch (Exception ex)
			{
				GD.PushWarning($"[BackendBridge] RequestPermissions() fallback failed: {ex.Message}");
			}
		}

		return HasAndroidAllFilesAccess();
	}

	public bool is_android_platform() => IsAndroidPlatform();

	public bool has_android_all_files_access() => HasAndroidAllFilesAccess();

	public bool needs_android_storage_permission()
	{
		EnsureBackendInitialized();
		return IsAndroidPlatform() && !HasAndroidAllFilesAccess();
	}

	public bool should_request_android_storage_permission_on_startup()
	{
		EnsureBackendInitialized();
		if (!IsAndroidPlatform())
			return false;
		if (_androidStartupPermissionPromptedThisSession)
			return false;
		if (_userSettings.DisableAutoDetectExternalData)
			return false;
		return !HasAndroidAllFilesAccess();
	}

	public Godot.Collections.Dictionary request_android_storage_permission_on_startup()
	{
		EnsureBackendInitialized();
		_androidStartupPermissionPromptedThisSession = true;
		return RequestAndroidStoragePermissionWithPayload("startup");
	}

	public Godot.Collections.Dictionary request_android_storage_permission_now()
	{
		EnsureBackendInitialized();
		_androidStartupPermissionPromptedThisSession = true;
		return RequestAndroidStoragePermissionWithPayload("user_modal_tap");
	}

	private Godot.Collections.Dictionary RequestAndroidStoragePermissionWithPayload(string reason)
	{
		if (!IsAndroidPlatform())
		{
			return new Godot.Collections.Dictionary
			{
				["requested"] = false,
				["already_granted"] = true,
				["needs_permission"] = false,
			};
		}

		_userSettings.AndroidStoragePermissionPrompted = true;
		SaveUserSettingsSafe();

		bool granted = RequestAndroidStoragePermissionCore(reason);
		if (granted)
		{
			bool promoted = TryPromoteAndroidWorkspaceToPublicRoot();
			// 权限已具备，立刻在后台触发一次扫描
			reload_external_data();
			return new Godot.Collections.Dictionary
			{
				["requested"] = false,
				["already_granted"] = true,
				["needs_permission"] = false,
				["egopromobile_ready"] = promoted || IsUsingAndroidPublicWorkspace(),
				["message"] = "已获得「所有文件访问权限」，已自动创建 /storage/emulated/0/EgoProMobile/mods/ 并开始后台加载卡库与 Mod...",
			};
		}

		const string msg = "请在弹出的系统页开启「允许管理所有文件」（设置 → 应用 → EgoPro → 权限 → 所有文件访问），开启后返回将自动创建 /storage/emulated/0/EgoProMobile/mods/ 并加载 YGOMobile！";
		var payload = new Godot.Collections.Dictionary
		{
			["requested"] = true,
			["already_granted"] = false,
			["needs_permission"] = true,
			["message"] = msg,
		};
		EmitSignal(SignalName.SystemEventEmitted, "external_data_error", payload);
		return payload;
	}
}
