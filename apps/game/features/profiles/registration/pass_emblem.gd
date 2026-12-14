extends Control

## Iridescent transit-pass seal. The illustration never receives input.
func _draw() -> void:
    var mid := size * 0.5
    var r := minf(mid.x, mid.y) * 0.86
    var ice := Color("87e4ff")
    var dim := Color("a6e8ff40")
    draw_circle(mid, r, dim, false, 1.5, true)
    draw_circle(mid, r * 0.66, dim, false, 2, true)
    draw_arc(mid, r * 0.87, -2.5, 0.18, 60, ice, 3.0, true)
    draw_arc(mid, r * 0.87, 0.64, 3.3, 60, ice, 3.0, true)
    for i in 48:
        var d := Vector2.from_angle(i * TAU / 48)
        draw_line(mid + d * r, mid + d * r * (0.91 if i % 4 == 0 else 0.96), ice, 1.2, true)
    var star := PackedVector2Array()
    for i in 16:
        var d := Vector2.from_angle(i * TAU / 16)
        var span := 0.18 if i % 2 else (0.77 if i % 4 == 0 else 0.48)
        star.append(mid + d * r * span)
    draw_colored_polygon(star, Color("f6faff"))
    draw_circle(mid, r * 0.12, Color("0d6ca7"), true, -1.0, true)
    draw_circle(mid, r * 0.066, Color("ffdd66"), true, -1.0, true)
    draw_circle(mid + Vector2.from_angle(-0.74) * r * 0.87, 7, Color("ffdd66"), true, -1.0, true)
