#pragma once

#include "../c/egogui.h"
#include <cstdint>
#include <span>
#include <string_view>

namespace egogui {

static_assert(sizeof(EgoDrawVertex) == 20, "EgoDrawVertex must be 20 bytes (1:1 ImDrawVert compatible)");

struct BoxScope {
    EgoContext* ctx = nullptr;

    explicit BoxScope(EgoContext* c, std::string_view id, const EgoCBoxDesc& desc) : ctx(c) {
        egogui_box_open(ctx, id.data(), static_cast<int32_t>(id.size()), &desc);
    }
    ~BoxScope() {
        if (ctx) egogui_box_close(ctx);
    }
    BoxScope(const BoxScope&) = delete;
    BoxScope& operator=(const BoxScope&) = delete;
    explicit operator bool() const noexcept { return ctx != nullptr; }
};

struct KeyScope {
    EgoContext* ctx = nullptr;

    explicit KeyScope(EgoContext* c, int64_t key) : ctx(c) { egogui_key_push(ctx, key); }
    ~KeyScope() {
        if (ctx) egogui_key_pop(ctx);
    }
    KeyScope(const KeyScope&) = delete;
    KeyScope& operator=(const KeyScope&) = delete;
    explicit operator bool() const noexcept { return ctx != nullptr; }
};

class Context {
public:
    Context() : ctx_(egogui_create()) {}
    ~Context() {
        if (ctx_) egogui_destroy(ctx_);
    }

    Context(const Context&) = delete;
    Context& operator=(const Context&) = delete;

    Context(Context&& other) noexcept : ctx_(other.ctx_) { other.ctx_ = nullptr; }
    Context& operator=(Context&& other) noexcept {
        if (this != &other) {
            if (ctx_) egogui_destroy(ctx_);
            ctx_ = other.ctx_;
            other.ctx_ = nullptr;
        }
        return *this;
    }

    void begin_frame(const EgoCInputFrame& input) { egogui_begin_frame(ctx_, &input); }

    EgoCDrawBufferView end_frame() {
        EgoCDrawBufferView view{};
        egogui_end_frame(ctx_, &view);
        return view;
    }

    [[nodiscard]] BoxScope box(std::string_view id, const EgoCBoxDesc& desc = {}) {
        return BoxScope(ctx_, id, desc);
    }

    [[nodiscard]] BoxScope row(std::string_view id, float gap = 8.f, float pad = 0.f) {
        EgoCBoxDesc d{};
        d.flex_direction = 0;
        d.gap = gap;
        d.padding = pad;
        return BoxScope(ctx_, id, d);
    }

    [[nodiscard]] BoxScope column(std::string_view id, float gap = 8.f, float pad = 0.f) {
        EgoCBoxDesc d{};
        d.flex_direction = 1;
        d.gap = gap;
        d.padding = pad;
        return BoxScope(ctx_, id, d);
    }

    [[nodiscard]] KeyScope key(int64_t k) { return KeyScope(ctx_, k); }

    int32_t use_state_i32(int32_t initial) { return egogui_use_state_i32(ctx_, initial, 0, 0); }
    int32_t set_state_i32(int32_t initial, int32_t val) { return egogui_use_state_i32(ctx_, initial, val, 1); }

    void label(std::string_view id, std::string_view text, float font_size = 15.f, uint32_t rgba = 0, bool bold = false) {
        egogui_label_utf8(ctx_, id.data(), static_cast<int32_t>(id.size()),
                          text.data(), static_cast<int32_t>(text.size()),
                          font_size, rgba, bold ? 1 : 0);
    }

    bool button(std::string_view id, std::string_view text) {
        return egogui_button_utf8(ctx_, id.data(), static_cast<int32_t>(id.size()),
                                  text.data(), static_cast<int32_t>(text.size())) != 0;
    }

    void progress_bar(std::string_view id, float normalized01, float height = 10.f, uint32_t fill_rgba = 0) {
        egogui_progress_bar(ctx_, id.data(), static_cast<int32_t>(id.size()), normalized01, height, fill_rgba);
    }

    bool slider_f32(std::string_view id, float& value, float min_v, float max_v) {
        return egogui_slider_f32(ctx_, id.data(), static_cast<int32_t>(id.size()), &value, min_v, max_v) != 0;
    }

    static std::span<const EgoDrawVertex> vertices(const EgoCDrawBufferView& view) {
        return { view.vertices, static_cast<size_t>(view.vertex_count) };
    }

    static std::span<const uint32_t> indices(const EgoCDrawBufferView& view) {
        return { view.indices, static_cast<size_t>(view.index_count) };
    }

    static std::span<const EgoDrawBatch> batches(const EgoCDrawBufferView& view) {
        return { view.batches, static_cast<size_t>(view.batch_count) };
    }

    EgoContext* raw() const noexcept { return ctx_; }

private:
    EgoContext* ctx_ = nullptr;
};

} // namespace egogui
