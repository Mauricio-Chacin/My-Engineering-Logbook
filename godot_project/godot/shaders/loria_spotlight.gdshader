shader_type canvas_item;
// Darkens the window except inside a few rounded rectangles (what Loria points at).
uniform vec2 size = vec2(1920.0, 1080.0);
uniform vec4 lights[8];              // x, y, width, height
uniform int count = 0;
uniform float radius = 24.0;
uniform vec4 shade : source_color = vec4(0.106, 0.059, 0.047, 0.58);

void fragment() {
	vec2 p = UV * size;
	float dark = 1.0;
	for (int i = 0; i < count; i++) {
		vec2 half_size = lights[i].zw * 0.5;
		float r = min(radius, min(half_size.x, half_size.y));
		vec2 q = abs(p - lights[i].xy - half_size) - half_size + r;
		float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;   // distance to the rounded rectangle
		dark = min(dark, clamp(d + 0.5, 0.0, 1.0));
	}
	COLOR = vec4(shade.rgb, shade.a * dark * COLOR.a);
}
