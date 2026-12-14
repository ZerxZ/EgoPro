//! Safe Rust wrapper around EgoGui's NativeAOT C99 ABI (`egogui_native`).

use std::ffi::c_void;
use std::slice;

#[repr(C)]
#[derive(Clone, Copy, Debug, Default)]
pub struct EgoRect {
    pub x: f32,
    pub y: f32,
    pub width: f32,
    pub height: f32,
}

/// 20-byte packed vertex 1:1 binary-compatible with Dear ImGui `ImDrawVert`.
#[repr(C, packed)]
#[derive(Clone, Copy, Debug, Default)]
pub struct EgoDrawVertex {
    pub x: f32,
    pub y: f32,
    pub u: f32,
    pub v: f32,
    pub rgba: u32,
}

#[repr(C)]
#[derive(Clone, Copy, Debug, Default)]
pub struct EgoDrawBatch {
    pub clip_rect: EgoRect,
    pub texture_id: u64,
    pub index_offset: i32,
    pub index_count: i32,
    pub shader_flags: u32,
}

#[repr(C)]
#[derive(Clone, Copy, Debug, Default)]
pub struct EgoInputFrame {
    pub viewport_width: f32,
    pub viewport_height: f32,
    pub delta_time: f32,
    pub dpi_scale: f32,
    pub pointer_x: f32,
    pub pointer_y: f32,
    pub pointer_delta_x: f32,
    pub pointer_delta_y: f32,
    pub scroll_delta_x: f32,
    pub scroll_delta_y: f32,
    pub pointer_down: u8,
    pub pointer_pressed: u8,
    pub pointer_released: u8,
    pub right_pointer_down: u8,
    pub right_pointer_pressed: u8,
    pub pressed_key: u8,
    pub modifiers: u8,
    pub _pad0: u8,
    pub typed_codepoint: u32,
}

#[repr(C)]
#[derive(Clone, Copy, Debug, Default)]
pub struct EgoBoxDesc {
    pub display: u8,
    pub flex_direction: u8,
    pub flex_wrap: u8,
    pub overflow: u8,
    pub width: f32,
    pub height: f32,
    pub flex_grow: f32,
    pub gap: f32,
    pub padding: f32,
    pub radius: f32,
    pub chamfer_top_right: f32,
    pub border_width: f32,
    pub background_rgba: u32,
    pub border_rgba: u32,
    pub grid_columns: i32,
    pub z_index: i32,
}

#[repr(C)]
#[derive(Clone, Copy, Debug)]
pub struct EgoDrawBufferView {
    pub vertices: *const EgoDrawVertex,
    pub vertex_count: i32,
    pub indices: *const u32,
    pub index_count: i32,
    pub batches: *const EgoDrawBatch,
    pub batch_count: i32,
    pub commands: *const c_void,
    pub command_count: i32,
    pub want_capture_mouse: u8,
    pub want_capture_keyboard: u8,
    pub is_idle: u8,
    pub _pad0: u8,
}

#[link(name = "egogui_native")]
extern "C" {
    fn egogui_abi_version() -> u32;
    fn egogui_create() -> *mut c_void;
    fn egogui_destroy(ctx: *mut c_void);
    fn egogui_begin_frame(ctx: *mut c_void, input: *const EgoInputFrame);
    fn egogui_end_frame(ctx: *mut c_void, out_view: *mut EgoDrawBufferView);
    fn egogui_box_open(ctx: *mut c_void, id: *const u8, id_len: i32, desc: *const EgoBoxDesc);
    fn egogui_box_close(ctx: *mut c_void);
    fn egogui_key_push(ctx: *mut c_void, key: i64);
    fn egogui_key_pop(ctx: *mut c_void);
    fn egogui_label_utf8(ctx: *mut c_void, id: *const u8, id_len: i32, txt: *const u8, txt_len: i32, font_size: f32, rgba: u32, bold: u8);
    fn egogui_button_utf8(ctx: *mut c_void, id: *const u8, id_len: i32, lbl: *const u8, lbl_len: i32) -> u8;
    fn egogui_progress_bar(ctx: *mut c_void, id: *const u8, id_len: i32, normalized01: f32, height: f32, fill_rgba: u32);
}

pub struct Context {
    raw: *mut c_void,
}

impl Context {
    pub fn abi_version() -> u32 {
        unsafe { egogui_abi_version() }
    }

    pub fn new() -> Self {
        let raw = unsafe { egogui_create() };
        assert!(!raw.is_null(), "egogui_create returned null");
        Self { raw }
    }

    pub fn begin_frame(&mut self, input: &EgoInputFrame) {
        unsafe { egogui_begin_frame(self.raw, input) };
    }

    pub fn end_frame(&mut self) -> DrawOutput<'_> {
        let mut view = std::mem::MaybeUninit::<EgoDrawBufferView>::zeroed();
        unsafe { egogui_end_frame(self.raw, view.as_mut_ptr()) };
        DrawOutput {
            view: unsafe { view.assume_init() },
            _lifetime: std::marker::PhantomData,
        }
    }

    pub fn box_scope<F: FnOnce(&mut Self)>(&mut self, id: &str, desc: &EgoBoxDesc, body: F) {
        unsafe { egogui_box_open(self.raw, id.as_ptr(), id.len() as i32, desc) };
        body(self);
        unsafe { egogui_box_close(self.raw) };
    }

    pub fn key<F: FnOnce(&mut Self)>(&mut self, key: i64, body: F) {
        unsafe { egogui_key_push(self.raw, key) };
        body(self);
        unsafe { egogui_key_pop(self.raw) };
    }

    pub fn label(&mut self, id: &str, text: &str, font_size: f32, rgba: u32, bold: bool) {
        unsafe {
            egogui_label_utf8(
                self.raw,
                id.as_ptr(), id.len() as i32,
                text.as_ptr(), text.len() as i32,
                font_size, rgba, if bold { 1 } else { 0 },
            );
        }
    }

    pub fn button(&mut self, id: &str, label: &str) -> bool {
        unsafe {
            egogui_button_utf8(self.raw, id.as_ptr(), id.len() as i32, label.as_ptr(), label.len() as i32) != 0
        }
    }

    pub fn progress_bar(&mut self, id: &str, normalized01: f32, height: f32, fill_rgba: u32) {
        unsafe { egogui_progress_bar(self.raw, id.as_ptr(), id.len() as i32, normalized01, height, fill_rgba) };
    }
}

impl Drop for Context {
    fn drop(&mut self) {
        if !self.raw.is_null() {
            unsafe { egogui_destroy(self.raw) };
            self.raw = std::ptr::null_mut();
        }
    }
}

pub struct DrawOutput<'a> {
    view: EgoDrawBufferView,
    _lifetime: std::marker::PhantomData<&'a Context>,
}

impl<'a> DrawOutput<'a> {
    pub fn vertices(&self) -> &'a [EgoDrawVertex] {
        if self.view.vertices.is_null() || self.view.vertex_count <= 0 { &[] }
        else { unsafe { slice::from_raw_parts(self.view.vertices, self.view.vertex_count as usize) } }
    }

    pub fn indices(&self) -> &'a [u32] {
        if self.view.indices.is_null() || self.view.index_count <= 0 { &[] }
        else { unsafe { slice::from_raw_parts(self.view.indices, self.view.index_count as usize) } }
    }

    pub fn batches(&self) -> &'a [EgoDrawBatch] {
        if self.view.batches.is_null() || self.view.batch_count <= 0 { &[] }
        else { unsafe { slice::from_raw_parts(self.view.batches, self.view.batch_count as usize) } }
    }

    pub fn want_capture_mouse(&self) -> bool { self.view.want_capture_mouse != 0 }
    pub fn is_idle(&self) -> bool { self.view.is_idle != 0 }
}
