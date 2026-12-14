using EgoGui.Core;
using Godot;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// Per-drawer pooled <see cref="ShaderMaterial"/> manager for EgoGui's dual-mode Orbital Ring
/// (<c>egogui_ring_sdf.gdshader</c>) and Frosted Obsidian Panel (<c>egogui_rounded_panel.gdshader</c>) shaders.
/// Reuses fixed pools across frames with zero steady-state allocations and full disposal cleanup.
/// </summary>
public sealed class EgoOrbitalShaderCache : IDisposable
{
    private const string RingShaderPath = "res://frontend/shaders/egogui_ring_sdf.gdshader";
    private const string PanelShaderPath = "res://frontend/shaders/egogui_rounded_panel.gdshader";
    private const string CardFoilShaderPath = "res://frontend/shaders/egogui_card_foil.gdshader";

    private static Shader? s_ringShader;
    private static Shader? s_panelShader;
    private static Shader? s_cardFoilShader;

    private readonly List<ShaderMaterial> _ringPool = new(64);
    private readonly List<ShaderMaterial> _panelPool = new(32);
    private readonly List<ShaderMaterial> _cardFoilPool = new(64);
    private int _ringCursor;
    private int _panelCursor;
    private int _cardFoilCursor;

    public void BeginFrame()
    {
        _ringCursor = 0;
        _panelCursor = 0;
        _cardFoilCursor = 0;
    }

    public ShaderMaterial AcquireRingMaterial(in EgoDrawCmd cmd)
    {
        ShaderMaterial mat;
        if (_ringCursor < _ringPool.Count)
        {
            mat = _ringPool[_ringCursor++];
        }
        else
        {
            mat = new ShaderMaterial { Shader = GetRingShader() };
            _ringPool.Add(mat);
            _ringCursor++;
        }

        mat.SetShaderParameter("rect_size", new Vector2(MathF.Max(2f, cmd.Rect.Width), MathF.Max(2f, cmd.Rect.Height)));
        mat.SetShaderParameter("ring_mode", (int)cmd.OrbitalRingMode);
        mat.SetShaderParameter("outer_radius", cmd.RingOuterRadiusRatio > 0.01f ? cmd.RingOuterRadiusRatio : 0.46f);
        mat.SetShaderParameter("thickness_px", MathF.Max(1f, cmd.BorderWidth));
        mat.SetShaderParameter("start_angle", cmd.RingStartAngleRad);
        mat.SetShaderParameter("fill_ratio", Math.Clamp(cmd.RingFillRatio, 0f, 1f));
        mat.SetShaderParameter("segment_count", MathF.Max(3f, cmd.RingSegmentCount));
        mat.SetShaderParameter("dash_ratio", Math.Clamp(cmd.RingDashRatio, 0.1f, 0.92f));
        mat.SetShaderParameter("rotation_angle", cmd.RotationDeg);
        mat.SetShaderParameter("fill_color", ToColor(cmd.FillColor));
        mat.SetShaderParameter("track_color", ToColor(cmd.GradientEndColor));
        mat.SetShaderParameter("glow_color", ToColor(cmd.BorderColor));
        mat.SetShaderParameter("sweep_speed", cmd.SweepSpeed);
        mat.SetShaderParameter("sweep_intensity", cmd.SweepIntensity);
        mat.SetShaderParameter("hover_glow", cmd.HoverProgress);
        mat.SetShaderParameter("ripple_progress", cmd.RippleProgress);
        return mat;
    }

    public ShaderMaterial AcquirePanelMaterial(in EgoDrawCmd cmd)
    {
        ShaderMaterial mat;
        if (_panelCursor < _panelPool.Count)
        {
            mat = _panelPool[_panelCursor++];
        }
        else
        {
            mat = new ShaderMaterial { Shader = GetPanelShader() };
            _panelPool.Add(mat);
            _panelCursor++;
        }

        mat.SetShaderParameter("rect_size", new Vector2(MathF.Max(2f, cmd.Rect.Width), MathF.Max(2f, cmd.Rect.Height)));
        mat.SetShaderParameter("corner_radius", new Vector4(cmd.Radius.TopLeft, cmd.Radius.TopRight, cmd.Radius.BottomRight, cmd.Radius.BottomLeft));
        mat.SetShaderParameter("fill_color", ToColor(cmd.FillColor));
        mat.SetShaderParameter("grad_end_color", ToColor(cmd.GradientEndColor));
        mat.SetShaderParameter("grad_angle_rad", Mathf.DegToRad(cmd.GradientAngleDeg));
        mat.SetShaderParameter("border_color", ToColor(cmd.BorderColor));
        mat.SetShaderParameter("border_width", MathF.Max(0f, cmd.BorderWidth));
        mat.SetShaderParameter("glow_color", ToColor(cmd.DarkColor));
        mat.SetShaderParameter("frost_strength", cmd.FrostStrength);
        mat.SetShaderParameter("grain_amount", cmd.GrainAmount);
        mat.SetShaderParameter("hover_progress", cmd.HoverProgress);
        mat.SetShaderParameter("press_progress", cmd.PressProgress);
        mat.SetShaderParameter("ripple_progress", cmd.RippleProgress);
        mat.SetShaderParameter("ripple_origin", new Vector2(cmd.RippleOriginX, cmd.RippleOriginY));
        return mat;
    }

    public ShaderMaterial AcquireCardFoilMaterial(in EgoDrawCmd cmd, bool effectiveSquareArt)
    {
        ShaderMaterial mat;
        if (_cardFoilCursor < _cardFoilPool.Count)
        {
            mat = _cardFoilPool[_cardFoilCursor++];
        }
        else
        {
            mat = new ShaderMaterial { Shader = GetCardFoilShader() };
            _cardFoilPool.Add(mat);
            _cardFoilCursor++;
        }

        Color tintCol = cmd.DarkColor.A > 0 ? ToColor(cmd.DarkColor) : new Color(0.90f, 0.68f, 0.38f, 1.0f);
        mat.SetShaderParameter("rarity_mode", (int)cmd.FoilRarity);
        mat.SetShaderParameter("rect_size", new Vector2(MathF.Max(2f, cmd.Rect.Width), MathF.Max(2f, cmd.Rect.Height)));
        mat.SetShaderParameter("tilt_uv", new Vector2(cmd.RippleOriginX, cmd.RippleOriginY));
        mat.SetShaderParameter("frame_tint", tintCol);
        mat.SetShaderParameter("is_square_art", effectiveSquareArt ? 1.0f : 0.0f);
        mat.SetShaderParameter("foil_intensity", 1.0f);
        return mat;
    }

    public void Dispose()
    {
        for (int i = 0; i < _ringPool.Count; i++)
            _ringPool[i].Dispose();
        _ringPool.Clear();

        for (int i = 0; i < _panelPool.Count; i++)
            _panelPool[i].Dispose();
        _panelPool.Clear();

        for (int i = 0; i < _cardFoilPool.Count; i++)
            _cardFoilPool[i].Dispose();
        _cardFoilPool.Clear();

        _ringCursor = 0;
        _panelCursor = 0;
        _cardFoilCursor = 0;
    }

    private static Color ToColor(EgoColor c) => new(c.Rf, c.Gf, c.Bf, c.Af);

    private static Shader GetRingShader()
    {
        if (s_ringShader is not null)
            return s_ringShader;
        if (ResourceLoader.Exists(RingShaderPath) && ResourceLoader.Load<Shader>(RingShaderPath) is { } loaded)
        {
            s_ringShader = loaded;
            return loaded;
        }
        s_ringShader = new Shader { Code = FallbackRingShaderCode };
        return s_ringShader;
    }

    private static Shader GetPanelShader()
    {
        if (s_panelShader is not null)
            return s_panelShader;
        if (ResourceLoader.Exists(PanelShaderPath) && ResourceLoader.Load<Shader>(PanelShaderPath) is { } loaded)
        {
            s_panelShader = loaded;
            return loaded;
        }
        s_panelShader = new Shader { Code = FallbackPanelShaderCode };
        return s_panelShader;
    }

    private static Shader GetCardFoilShader()
    {
        if (s_cardFoilShader is not null)
            return s_cardFoilShader;
        if (ResourceLoader.Exists(CardFoilShaderPath) && ResourceLoader.Load<Shader>(CardFoilShaderPath) is { } loaded)
        {
            s_cardFoilShader = loaded;
            return loaded;
        }
        s_cardFoilShader = new Shader { Code = FallbackCardFoilShaderCode };
        return s_cardFoilShader;
    }

    private const string FallbackRingShaderCode = """
        shader_type canvas_item;
        render_mode blend_mix;
        uniform vec2 rect_size = vec2(96.0, 96.0);
        uniform int ring_mode = 2;
        uniform float outer_radius = 0.46;
        uniform float thickness_px = 6.0;
        uniform float start_angle = -1.5707963;
        uniform float fill_ratio = 0.75;
        uniform float segment_count = 24.0;
        uniform float dash_ratio = 0.56;
        uniform float rotation_angle = 0.0;
        uniform vec4 fill_color : source_color = vec4(0.24, 0.84, 0.98, 1.0);
        uniform vec4 track_color : source_color = vec4(0.14, 0.20, 0.32, 0.55);
        uniform vec4 glow_color : source_color = vec4(0.92, 0.78, 0.48, 0.90);
        uniform float sweep_speed = 0.85;
        uniform float sweep_intensity = 0.42;
        uniform float hover_glow = 0.0;
        uniform float ripple_progress = 0.0;
        void fragment() {
            vec2 px = (UV - vec2(0.5)) * max(rect_size, vec2(2.0));
            float r = length(px);
            float r_out = outer_radius * min(rect_size.x, rect_size.y);
            float half_t = thickness_px * 0.5;
            float d = (ring_mode == 0) ? (r - r_out) : (abs(r - (r_out - half_t)) - half_t);
            float mask = 1.0 - smoothstep(-1.0, 1.0, d);
            COLOR = vec4(fill_color.rgb, fill_color.a * mask) * COLOR;
        }
        """;

    private const string FallbackPanelShaderCode = """
        shader_type canvas_item;
        render_mode blend_mix;
        uniform vec2 rect_size = vec2(260.0, 56.0);
        uniform vec4 corner_radius = vec4(20.0, 20.0, 20.0, 20.0);
        uniform vec4 fill_color : source_color = vec4(0.043, 0.059, 0.098, 0.86);
        uniform vec4 grad_end_color : source_color = vec4(0.075, 0.106, 0.180, 0.88);
        uniform float grad_angle_rad = 1.5707963;
        uniform vec4 border_color : source_color = vec4(0.24, 0.78, 0.95, 0.42);
        uniform float border_width = 1.0;
        uniform vec4 glow_color : source_color = vec4(0.32, 0.88, 1.0, 0.88);
        uniform float frost_strength = 0.22;
        uniform float grain_amount = 0.022;
        uniform float hover_progress = 0.0;
        uniform float press_progress = 0.0;
        uniform float ripple_progress = 0.0;
        uniform vec2 ripple_origin = vec2(0.5, 0.5);
        void fragment() {
            vec2 px = max(rect_size, vec2(2.0));
            vec2 p = (UV - vec2(0.5)) * px;
            vec2 b = px * 0.5;
            float rad = clamp(corner_radius.x, 0.0, min(b.x, b.y));
            vec2 q = abs(p) - b + vec2(rad);
            float d = min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - rad;
            float mask = 1.0 - smoothstep(-1.0, 1.0, d);
            COLOR = vec4(fill_color.rgb, fill_color.a * mask) * COLOR;
        }
        """;

    private const string FallbackCardFoilShaderCode = """
        shader_type canvas_item;
        render_mode blend_mix;
        uniform int rarity_mode = 0;
        uniform vec2 rect_size = vec2(260.0, 380.0);
        uniform vec2 tilt_uv = vec2(0.0, 0.0);
        uniform vec4 frame_tint : source_color = vec4(0.90, 0.62, 0.34, 1.0);
        uniform float is_square_art = 0.0;
        uniform float foil_intensity = 1.0;
        void fragment() {
            vec4 c = texture(TEXTURE, UV) * COLOR;
            if (rarity_mode > 0 && c.a > 0.004) {
                float d = dot(UV - vec2(0.5), vec2(0.866, 0.50)) + tilt_uv.x * 0.2;
                float p = fract(TIME * 0.25) * 2.2 - 1.1;
                float s = exp(-pow((d - p) * 6.0, 2.0)) * 0.45 * foil_intensity;
                c.rgb = clamp(c.rgb + mix(vec3(0.85, 0.94, 1.0), frame_tint.rgb, 0.45) * s, vec3(0.0), vec3(1.0));
            }
            COLOR = c;
        }
        """;
}
