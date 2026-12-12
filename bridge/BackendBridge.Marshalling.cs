using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	private static string ReadString(Godot.Collections.Dictionary dict, string key, string fallback)
	{
		if (!dict.ContainsKey(key))
			return fallback;
		Variant v = dict[key];
		return v.VariantType == Variant.Type.Nil ? fallback : v.AsString();
	}

	private static bool ReadBool(Godot.Collections.Dictionary dict, string key, bool fallback)
	{
		if (!dict.ContainsKey(key))
			return fallback;
		Variant v = dict[key];
		return v.VariantType == Variant.Type.Nil ? fallback : v.AsBool();
	}

	private static int ReadInt(Godot.Collections.Dictionary dict, string key, int fallback)
	{
		if (!dict.ContainsKey(key))
			return fallback;
		Variant v = dict[key];
		return v.VariantType == Variant.Type.Nil ? fallback : v.AsInt32();
	}

	private static Godot.Collections.Dictionary ToGodotDict(IReadOnlyDictionary<string, object?> src)
	{
		var dst = new Godot.Collections.Dictionary();
		foreach (KeyValuePair<string, object?> kv in src)
			dst[kv.Key] = ToVariant(kv.Value);
		return dst;
	}

	private static Variant ToVariant(object? value)
	{
		return value switch
		{
			null => default,
			bool b => b,
			int i => i,
			long l => l,
			float f => f,
			double d => d,
			string s => s,
			IReadOnlyDictionary<string, object?> dict => ToGodotDict(dict),
			System.Collections.IEnumerable seq => ToGodotArray(seq),
			_ => value.ToString() ?? string.Empty,
		};
	}

	private static Godot.Collections.Array ToGodotArray(System.Collections.IEnumerable seq)
	{
		var arr = new Godot.Collections.Array();
		foreach (object? item in seq)
			arr.Add(ToVariant(item));
		return arr;
	}
}
