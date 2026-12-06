-- EgoGui LuaJIT FFI Bridge — matches EgoGui.Codegen Lua output 1:1!
-- Usage:
--   local egogui = require("egogui_lua_bridge")
--   local ui = egogui.new("egogui_native")
--   local hud = require("duel_status_hud.gen")
--   ui.begin_frame({ viewport_width = 1280, viewport_height = 720, delta_time = 1/60 })
--   hud.render(ui, props, handlers)
--   local view = ui.end_frame()

local ffi = require("ffi")

ffi.cdef[[
typedef struct EgoContext EgoContext;
typedef struct EgoRect { float x, y, width, height; } EgoRect;
typedef struct EgoDrawVertex { float x, y, u, v; uint32_t rgba; } EgoDrawVertex;
typedef struct EgoDrawBatch { EgoRect clip_rect; uint64_t texture_id; int32_t index_offset, index_count; uint32_t shader_flags; } EgoDrawBatch;
typedef struct EgoCInputFrame {
    float viewport_width, viewport_height, delta_time, dpi_scale;
    float pointer_x, pointer_y, pointer_delta_x, pointer_delta_y, scroll_delta_x, scroll_delta_y;
    uint8_t pointer_down, pointer_pressed, pointer_released, right_pointer_down, right_pointer_pressed;
    uint8_t pressed_key, modifiers, _pad0;
    uint32_t typed_codepoint;
} EgoCInputFrame;
typedef struct EgoCBoxDesc {
    uint8_t display, flex_direction, flex_wrap, overflow;
    float width, height, flex_grow, gap, padding, radius, chamfer_top_right, border_width;
    uint32_t background_rgba, border_rgba;
    int32_t grid_columns, z_index;
} EgoCBoxDesc;
typedef struct EgoCDrawBufferView {
    const EgoDrawVertex* vertices; int32_t vertex_count;
    const uint32_t* indices; int32_t index_count;
    const EgoDrawBatch* batches; int32_t batch_count;
    const void* commands; int32_t command_count;
    uint8_t want_capture_mouse, want_capture_keyboard, is_idle, _pad0;
} EgoCDrawBufferView;

uint32_t    egogui_abi_version(void);
EgoContext* egogui_create(void);
void        egogui_destroy(EgoContext* ctx);
void        egogui_begin_frame(EgoContext* ctx, const EgoCInputFrame* input);
void        egogui_end_frame(EgoContext* ctx, EgoCDrawBufferView* out_view);
void        egogui_box_open(EgoContext* ctx, const char* id, int32_t id_len, const EgoCBoxDesc* desc);
void        egogui_box_close(EgoContext* ctx);
void        egogui_label_utf8(EgoContext* ctx, const char* id, int32_t id_len, const char* text, int32_t text_len, float font_size, uint32_t rgba, uint8_t bold);
uint8_t     egogui_button_utf8(EgoContext* ctx, const char* id, int32_t id_len, const char* label, int32_t label_len);
void        egogui_progress_bar(EgoContext* ctx, const char* id, int32_t id_len, float normalized01, float height, uint32_t fill_rgba);
]]

local M = {}

local function build_box_desc(opts, default_dir)
    local d = ffi.new("EgoCBoxDesc")
    d.flex_direction = default_dir or 1
    if not opts then return d end
    if opts.flex_direction == "row" or opts.dir == "row" then d.flex_direction = 0 end
    if opts.flex_direction == "column" or opts.dir == "col" then d.flex_direction = 1 end
    if opts.width then d.width = tonumber(opts.width) or 0 end
    if opts.height then d.height = tonumber(opts.height) or 0 end
    if opts.gap then d.gap = tonumber(opts.gap) or 0 end
    if opts.padding or opts.pad then d.padding = tonumber(opts.padding or opts.pad) or 0 end
    if opts.border_radius or opts.radius then d.radius = tonumber(opts.border_radius or opts.radius) or 0 end
    if opts.flex_grow or opts.grow then d.flex_grow = tonumber(opts.flex_grow or opts.grow) or 0 end
    return d
end

function M.new(lib_name)
    local lib = ffi.load(lib_name or "egogui_native")
    local ctx = ffi.gc(lib.egogui_create(), lib.egogui_destroy)
    local ui = {}

    function ui.begin_frame(input)
        local f = ffi.new("EgoCInputFrame")
        f.viewport_width = input.viewport_width or 1280
        f.viewport_height = input.viewport_height or 720
        f.delta_time = input.delta_time or (1 / 60)
        f.dpi_scale = input.dpi_scale or 1
        f.pointer_x = input.pointer_x or 0
        f.pointer_y = input.pointer_y or 0
        f.pointer_down = input.pointer_down and 1 or 0
        f.pointer_pressed = input.pointer_pressed and 1 or 0
        f.pointer_released = input.pointer_released and 1 or 0
        lib.egogui_begin_frame(ctx, f)
    end

    function ui.end_frame()
        local view = ffi.new("EgoCDrawBufferView")
        lib.egogui_end_frame(ctx, view)
        return view
    end

    function ui.div(id, opts, body)
        lib.egogui_box_open(ctx, id, #id, build_box_desc(opts, 1))
        if body then body() end
        lib.egogui_box_close(ctx)
    end

    function ui.row(id, opts, body)
        lib.egogui_box_open(ctx, id, #id, build_box_desc(opts, 0))
        if body then body() end
        lib.egogui_box_close(ctx)
    end

    function ui.column(id, opts, body)
        ui.div(id, opts, body)
    end

    function ui.label(id, text, opts)
        local s = tostring(text or "")
        local fs = (opts and tonumber(opts.font_size)) or 15
        local bold = (opts and (opts.bold or opts.font_weight == "bold")) and 1 or 0
        lib.egogui_label_utf8(ctx, id, #id, s, #s, fs, 0, bold)
    end

    function ui.button(id, label, _opts)
        local s = tostring(label or "")
        return lib.egogui_button_utf8(ctx, id, #id, s, #s) ~= 0
    end

    function ui.progress_bar(id, value, opts)
        local h = (opts and tonumber(opts.height or opts.h)) or 10
        lib.egogui_progress_bar(ctx, id, #id, tonumber(value) or 0, h, 0)
    end

    return ui
end

return M
