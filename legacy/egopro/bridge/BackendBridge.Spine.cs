using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	public int get_spine_catalog_count() => SpineService?.Catalog.Count ?? 0;

	public bool has_spine_asset(int cardCode, int alias = 0)
		=> SpineService?.Catalog.HasCard(cardCode, alias) ?? false;

	public void prewarm_spine_card(int cardCode, int alias = 0)
		=> SpineService?.PrewarmCard(cardCode, alias);

	public EgoPro.GodotBridge.Spine.GodotSpineStage3D? create_spine_stage_3d(
		int cardCode,
		int alias = 0,
		float targetWorldHeight = 1.28f,
		bool isOpponent = false)
	{
		var svc = SpineService;
		if (svc is null || !svc.Catalog.TryGetByCardId(cardCode, alias, out var desc) || desc is null)
			return null;

		var stage = new EgoPro.GodotBridge.Spine.GodotSpineStage3D
		{
			Name = $"SpineStage3D_{desc.Key}",
			TargetWorldHeight = Math.Clamp(targetWorldHeight, 0.55f, 3.0f),
			MaxWorldWidth = Math.Clamp(targetWorldHeight * 1.12f, 0.65f, 2.8f),
			FaceActiveCameraY = false,
			FlipX = isOpponent,
			Loop = true,
			TimeScale = 1.0f,
		};

		if (svc.TryGetCachedByKey(desc.Key, out var cached) && cached is not null)
		{
			stage.AttachSharedAsset(cached);
			return stage;
		}

		svc.RequestDescriptor(desc, generation: 1, (asset, _) =>
		{
			if (asset is not null && GodotObject.IsInstanceValid(stage))
				stage.AttachSharedAsset(asset);
		});
		return stage;
	}

	public EgoPro.GodotBridge.Spine.GodotSpineCanvasNode? create_spine_cutin_node(
		int cardCode,
		int alias = 0,
		float boxWidth = 960f,
		float boxHeight = 600f)
	{
		var svc = SpineService;
		if (svc is null || !svc.Catalog.TryGetByCardId(cardCode, alias, out var desc) || desc is null)
			return null;

		var node = new EgoPro.GodotBridge.Spine.GodotSpineCanvasNode
		{
			Name = $"SpineCutIn_{desc.Key}",
			AutoFitToViewportBox = true,
			FitBoxSize = new Vector2(MathF.Max(128f, boxWidth), MathF.Max(128f, boxHeight)),
			FillRatio = 0.85f,
			Loop = false,
			TimeScale = 1.0f,
		};

		if (svc.TryGetCachedByKey(desc.Key, out var cached) && cached is not null)
		{
			node.AttachSharedAsset(cached);
			return node;
		}

		// Load asynchronously if not prewarmed yet; attaches seamlessly once uploaded!
		svc.RequestDescriptor(desc, generation: 1, (asset, _) =>
		{
			if (asset is not null && GodotObject.IsInstanceValid(node))
				node.AttachSharedAsset(asset);
		});
		return node;
	}
}
