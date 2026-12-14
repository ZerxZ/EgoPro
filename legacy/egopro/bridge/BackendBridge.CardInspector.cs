using EgoPro.Backend.Presentation;
using GDict = Godot.Collections.Dictionary;

public partial class BackendBridge
{
	public string card_attribute_label(int mask) => CardInspector.AttributeLabel(Service!.EraContent, mask);

	public string card_metadata(int type, int attribute, int race, GDict current, GDict detail)
	{
		int Number(string key, int fallback = 0) => current.TryGetValue(key, out var value) ? value.AsInt32()
			: detail.TryGetValue(key, out var original) ? original.AsInt32() : fallback;
		int level = Number("level");
		var data = new CardInspectorData(type, attribute, race, level,
			Number("base_level", detail.TryGetValue("level", out var original) ? original.AsInt32() : level),
			Number("link_marker"), Number("l_scale"), Number("r_scale"),
			detail.TryGetValue("gender_label", out var gender) ? gender.AsString() : "");
		return CardInspector.Describe(Service!.EraContent, data);
	}
}
