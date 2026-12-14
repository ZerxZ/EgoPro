using EgoGui.Core;
using Godot;

namespace EgoPro.GodotBridge.Spine;

/// <summary>
/// Process-wide cache of Spine 2D CanvasItem and 3D Spatial <see cref="ShaderMaterial"/>s
/// covering Premultiplied Alpha (PMA), Straight Alpha, Additive, Multiply, Screen, and Two-Color Tint.
/// Zero per-frame material allocation on steady-state frames.
/// </summary>
public static class GodotSpineShaderCache
{
    private readonly record struct MaterialKey2D(
        EgoBlendMode BlendMode,
        EgoMeshFlags Flags,
        uint DarkRgba);

    private readonly record struct MaterialKey3D(
        ulong TextureId,
        EgoBlendMode BlendMode,
        EgoMeshFlags Flags,
        uint DarkRgba);

    private static Shader? _canvasPmaShader;
    private static Shader? _canvasStraightShader;
    private static Shader? _canvasAddShader;
    private static Shader? _canvasMulShader;
    private static Shader? _canvasScreenShader;
    private static Shader? _spatialPmaShader;

    private static readonly Dictionary<MaterialKey2D, ShaderMaterial> s_materials2D = new(32);
    private static readonly Dictionary<MaterialKey3D, ShaderMaterial> s_materials3D = new(64);

    public static ShaderMaterial Get2DMaterial(EgoBlendMode blendMode, EgoMeshFlags flags, EgoColor darkColor)
    {
        bool twoColor = (flags & EgoMeshFlags.TwoColorTint) != 0;
        uint darkKey = twoColor ? darkColor.PackedRgba : 0U;
        var key = new MaterialKey2D(blendMode, flags, darkKey);

        if (s_materials2D.TryGetValue(key, out ShaderMaterial? cached))
            return cached;

        if (s_materials2D.Count > 256)
            s_materials2D.Clear();

        bool isPma = (flags & EgoMeshFlags.PremultipliedAlpha) != 0;
        Shader shader;
        var mat = new ShaderMaterial();

        switch (blendMode)
        {
            case EgoBlendMode.Multiply:
                shader = GetCanvasMulShader();
                mat.Shader = shader;
                mat.SetShaderParameter("is_pma", isPma ? 1.0f : 0.0f);
                break;
            case EgoBlendMode.Screen:
                shader = GetCanvasScreenShader();
                mat.Shader = shader;
                mat.SetShaderParameter("is_pma", isPma ? 1.0f : 0.0f);
                break;
            case EgoBlendMode.Additive:
                if (isPma)
                {
                    shader = GetCanvasPmaShader();
                    mat.Shader = shader;
                    mat.SetShaderParameter("additive_mode", 1.0f);
                }
                else
                {
                    shader = GetCanvasAddShader();
                    mat.Shader = shader;
                }
                break;
            default: // Normal
                if (isPma)
                {
                    shader = GetCanvasPmaShader();
                    mat.Shader = shader;
                    mat.SetShaderParameter("additive_mode", 0.0f);
                }
                else
                {
                    shader = GetCanvasStraightShader();
                    mat.Shader = shader;
                }
                break;
        }

        mat.SetShaderParameter("dark_color", twoColor
            ? new Color(darkColor.Rf, darkColor.Gf, darkColor.Bf, 1.0f)
            : new Color(0f, 0f, 0f, 0f));

        s_materials2D[key] = mat;
        return mat;
    }

    public static ShaderMaterial Get3DMaterial(
        ulong textureId,
        Texture2D texture,
        EgoBlendMode blendMode,
        EgoMeshFlags flags,
        EgoColor darkColor)
    {
        bool twoColor = (flags & EgoMeshFlags.TwoColorTint) != 0;
        uint darkKey = twoColor ? darkColor.PackedRgba : 0U;
        var key = new MaterialKey3D(textureId, blendMode, flags, darkKey);

        if (s_materials3D.TryGetValue(key, out ShaderMaterial? cached))
            return cached;

        if (s_materials3D.Count > 256)
            s_materials3D.Clear();

        bool isPma = (flags & EgoMeshFlags.PremultipliedAlpha) != 0;
        var mat = new ShaderMaterial
        {
            Shader = GetSpatialPmaShader(),
            RenderPriority = 5,
        };
        mat.SetShaderParameter("albedo_texture", texture);
        mat.SetShaderParameter("is_pma", isPma ? 1.0f : 0.0f);
        mat.SetShaderParameter("additive_mode", blendMode == EgoBlendMode.Additive ? 1.0f : 0.0f);
        mat.SetShaderParameter("dark_color", twoColor
            ? new Color(darkColor.Rf, darkColor.Gf, darkColor.Bf, 1.0f)
            : new Color(0f, 0f, 0f, 0f));

        s_materials3D[key] = mat;
        return mat;
    }

    public static void ClearCache()
    {
        s_materials2D.Clear();
        s_materials3D.Clear();
    }

    private static Shader LoadOrInline(ref Shader? slot, string resPath, string fallbackCode)
    {
        if (slot is not null)
            return slot;
        if (ResourceLoader.Exists(resPath) && ResourceLoader.Load<Shader>(resPath) is { } loaded)
        {
            slot = loaded;
            return loaded;
        }
        slot = new Shader { Code = fallbackCode };
        return slot;
    }

    private static Shader GetCanvasPmaShader() => LoadOrInline(
        ref _canvasPmaShader,
        "res://frontend/shaders/spine_canvas_pma.gdshader",
        """
        shader_type canvas_item;
        render_mode blend_premul_alpha;
        uniform vec4 dark_color = vec4(0.0, 0.0, 0.0, 0.0);
        uniform float additive_mode = 0.0;
        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            float out_a = tex.a * COLOR.a;
            vec3 rgb = dark_color.a > 0.5
                ? (tex.rgb * COLOR.rgb + max(vec3(0.0), vec3(tex.a) - tex.rgb) * dark_color.rgb * COLOR.a)
                : (tex.rgb * COLOR.rgb);
            COLOR = vec4(rgb, additive_mode > 0.5 ? 0.0 : out_a);
        }
        """);

    private static Shader GetCanvasStraightShader() => LoadOrInline(
        ref _canvasStraightShader,
        "res://frontend/shaders/spine_canvas_straight.gdshader",
        """
        shader_type canvas_item;
        render_mode blend_mix;
        uniform vec4 dark_color = vec4(0.0, 0.0, 0.0, 0.0);
        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            vec3 rgb = dark_color.a > 0.5
                ? (tex.rgb * COLOR.rgb + (vec3(1.0) - tex.rgb) * dark_color.rgb)
                : (tex.rgb * COLOR.rgb);
            COLOR = vec4(rgb, tex.a * COLOR.a);
        }
        """);

    private static Shader GetCanvasAddShader() => LoadOrInline(
        ref _canvasAddShader,
        "res://frontend/shaders/spine_canvas_add.gdshader",
        """
        shader_type canvas_item;
        render_mode blend_add;
        uniform vec4 dark_color = vec4(0.0, 0.0, 0.0, 0.0);
        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            vec3 rgb = dark_color.a > 0.5
                ? (tex.rgb * COLOR.rgb + (vec3(1.0) - tex.rgb) * dark_color.rgb)
                : (tex.rgb * COLOR.rgb);
            COLOR = vec4(rgb, tex.a * COLOR.a);
        }
        """);

    private static Shader GetCanvasMulShader() => LoadOrInline(
        ref _canvasMulShader,
        "res://frontend/shaders/spine_canvas_mul.gdshader",
        """
        shader_type canvas_item;
        render_mode blend_mul;
        uniform vec4 dark_color = vec4(0.0, 0.0, 0.0, 0.0);
        uniform float is_pma = 1.0;
        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            float out_a = tex.a * COLOR.a;
            vec3 premul_rgb = is_pma > 0.5
                ? (dark_color.a > 0.5 ? (tex.rgb * COLOR.rgb + max(vec3(0.0), vec3(tex.a) - tex.rgb) * dark_color.rgb * COLOR.a) : (tex.rgb * COLOR.rgb))
                : ((dark_color.a > 0.5 ? (tex.rgb * COLOR.rgb + (vec3(1.0) - tex.rgb) * dark_color.rgb) : (tex.rgb * COLOR.rgb)) * out_a);
            COLOR = vec4(premul_rgb + vec3(1.0 - out_a), 1.0);
        }
        """);

    private static Shader GetCanvasScreenShader() => LoadOrInline(
        ref _canvasScreenShader,
        "res://frontend/shaders/spine_canvas_screen.gdshader",
        """
        shader_type canvas_item;
        render_mode blend_premul_alpha;
        uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
        uniform vec4 dark_color = vec4(0.0, 0.0, 0.0, 0.0);
        uniform float is_pma = 1.0;
        void fragment() {
            vec4 tex = texture(TEXTURE, UV);
            float out_a = tex.a * COLOR.a;
            vec3 premul_rgb = is_pma > 0.5 ? (tex.rgb * COLOR.rgb) : (tex.rgb * COLOR.rgb * out_a);
            vec3 dst = texture(screen_tex, SCREEN_UV).rgb;
            COLOR = vec4(premul_rgb * (vec3(1.0) - dst), 0.0);
        }
        """);

    private static Shader GetSpatialPmaShader() => LoadOrInline(
        ref _spatialPmaShader,
        "res://frontend/shaders/spine_spatial_pma.gdshader",
        """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_premul_alpha, depth_draw_never;
        uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_disable;
        uniform vec4 dark_color = vec4(0.0, 0.0, 0.0, 0.0);
        uniform float additive_mode = 0.0;
        uniform float is_pma = 1.0;
        void fragment() {
            vec4 tex = texture(albedo_texture, UV);
            float out_a = tex.a * COLOR.a;
            vec3 rgb = is_pma > 0.5 ? (tex.rgb * COLOR.rgb) : (tex.rgb * COLOR.rgb * out_a);
            ALBEDO = rgb;
            ALPHA = additive_mode > 0.5 ? 0.0 : out_a;
        }
        """);
}
