#ifndef EGOGUI_H
#define EGOGUI_H

#include <stdint.h>
#include <stddef.h>

#ifdef __cplusplus
extern "C" {
#endif

#if defined(_WIN32)
  #ifdef EGOGUI_STATIC
    #define EGOGUI_API
  #else
    #define EGOGUI_API __declspec(dllimport)
  #endif
#else
  #define EGOGUI_API
#endif

#define EGOGUI_ABI_VERSION 0x00010000u

typedef struct EgoContext EgoContext;

typedef struct EgoRect {
    float x, y, width, height;
} EgoRect;

/* 20-byte vertex 1:1 binary-compatible with Dear ImGui ImDrawVert! */
typedef struct EgoDrawVertex {
    float x, y, u, v;
    uint32_t rgba;
} EgoDrawVertex;

#if defined(__STDC_VERSION__) && __STDC_VERSION__ >= 201112L
_Static_assert(sizeof(EgoDrawVertex) == 20, "EgoDrawVertex must remain 20 bytes (ImDrawVert compatible)");
#endif

typedef struct EgoDrawBatch {
    EgoRect clip_rect;
    uint64_t texture_id;
    int32_t index_offset;
    int32_t index_count;
    uint32_t shader_flags;
} EgoDrawBatch;

typedef struct EgoCInputFrame {
    float viewport_width;
    float viewport_height;
    float delta_time;
    float dpi_scale;

    float pointer_x;
    float pointer_y;
    float pointer_delta_x;
    float pointer_delta_y;
    float scroll_delta_x;
    float scroll_delta_y;

    uint8_t pointer_down;
    uint8_t pointer_pressed;
    uint8_t pointer_released;
    uint8_t right_pointer_down;
    uint8_t right_pointer_pressed;
    uint8_t pressed_key;
    uint8_t modifiers;
    uint8_t _pad0;
    uint32_t typed_codepoint;
} EgoCInputFrame;

typedef struct EgoCBoxDesc {
    uint8_t display;         /* 0=Flex, 1=Grid, 2=None */
    uint8_t flex_direction;  /* 0=Row, 1=Column */
    uint8_t flex_wrap;       /* 0=NoWrap, 1=Wrap */
    uint8_t overflow;        /* 0=Visible, 1=Hidden, 2=Scroll */

    float width;             /* <= 0 means Auto */
    float height;            /* <= 0 means Auto */
    float flex_grow;
    float gap;
    float padding;
    float radius;
    float chamfer_top_right;
    float border_width;

    uint32_t background_rgba;
    uint32_t border_rgba;
    int32_t grid_columns;    /* > 0 enables repeat(N, 1fr) */
    int32_t z_index;
} EgoCBoxDesc;

typedef struct EgoCDrawBufferView {
    const EgoDrawVertex* vertices;
    int32_t vertex_count;
    const uint32_t* indices;
    int32_t index_count;
    const EgoDrawBatch* batches;
    int32_t batch_count;
    const void* commands;
    int32_t command_count;
    uint8_t want_capture_mouse;
    uint8_t want_capture_keyboard;
    uint8_t is_idle;
    uint8_t _pad0;
} EgoCDrawBufferView;

EGOGUI_API uint32_t    egogui_abi_version(void);
EGOGUI_API EgoContext* egogui_create(void);
EGOGUI_API void        egogui_destroy(EgoContext* ctx);

EGOGUI_API void        egogui_begin_frame(EgoContext* ctx, const EgoCInputFrame* input);
EGOGUI_API void        egogui_end_frame(EgoContext* ctx, EgoCDrawBufferView* out_view);

EGOGUI_API void        egogui_box_open(EgoContext* ctx, const char* utf8_id, int32_t id_len, const EgoCBoxDesc* desc);
EGOGUI_API void        egogui_box_close(EgoContext* ctx);

EGOGUI_API void        egogui_key_push(EgoContext* ctx, int64_t key);
EGOGUI_API void        egogui_key_pop(EgoContext* ctx);

EGOGUI_API int32_t     egogui_use_state_i32(EgoContext* ctx, int32_t initial, int32_t set_value, uint8_t should_set);
EGOGUI_API float       egogui_use_state_f32(EgoContext* ctx, float initial, float set_value, uint8_t should_set);

EGOGUI_API void        egogui_label_utf8(EgoContext* ctx, const char* id, int32_t id_len, const char* text, int32_t text_len, float font_size, uint32_t rgba, uint8_t bold);
EGOGUI_API uint8_t     egogui_button_utf8(EgoContext* ctx, const char* id, int32_t id_len, const char* label, int32_t label_len);
EGOGUI_API void        egogui_progress_bar(EgoContext* ctx, const char* id, int32_t id_len, float normalized01, float height, uint32_t fill_rgba);
EGOGUI_API uint8_t     egogui_slider_f32(EgoContext* ctx, const char* id, int32_t id_len, float* value, float min_v, float max_v);

#ifdef __cplusplus
}
#endif

#endif /* EGOGUI_H */
