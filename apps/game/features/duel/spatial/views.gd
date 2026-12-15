extends RefCounted

enum Mode { SPATIAL, FLAT, ANGLED }
const CAPTIONS := ["table.view3d","table.view_flat","table.view_angle"]

static func cycle(mode: Mode) -> Mode:
	return (mode+1)%CAPTIONS.size() as Mode
