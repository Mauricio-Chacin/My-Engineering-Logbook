// Cover shader: the toon look (same lighting as toon.gdshader) for the
// logbook cover "skin". Its color is built from 3 layers:
//   base_color  - the cover color (Paint menu, bucket "whole cover")
//   paint_tex   - brush strokes / bucket fills (transparent where unpainted)
//   grain_tex   - the cover material (leather, faux leather, vinyl, fabric):
//                 a grey pattern that slightly darkens / lightens the color.
shader_type spatial;
render_mode ambient_light_disabled, cull_disabled;

uniform vec4 base_color : source_color = vec4(0.16, 0.16, 0.17, 1.0);
uniform sampler2D paint_tex : source_color, filter_linear, hint_default_transparent;
uniform sampler2D grain_tex : filter_linear_mipmap, repeat_enable, hint_default_white;
uniform vec2 grain_scale = vec2(4.0, 5.6);
uniform float grain_strength = 0.0;
// Color multiplied into the shadow side. A purple-grey (Volcano Smoke) keeps
// shadows colorful instead of muddy, like printed posters.
uniform vec4 shadow_color : source_color = vec4(0.70, 0.64, 0.74, 1.0);
// Width of the light/shadow edge. 0 = razor sharp.
uniform float edge_softness : hint_range(0.0, 0.5) = 0.04;
// 0 = shadows tinted with shadow_color (above).
// 1 = "monochromatic": shadows are a darker, richer shade of the SAME color,
//     plus a middle tone where the light only grazes the surface.
uniform float mono : hint_range(0.0, 1.0) = 0.0;

vec3 rgb2hsv(vec3 c) {
	vec4 K = vec4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
	vec4 p = mix(vec4(c.bg, K.wz), vec4(c.gb, K.xy), step(c.b, c.g));
	vec4 q = mix(vec4(p.xyw, c.r), vec4(c.r, p.yzx), step(p.x, c.r));
	float d = q.x - min(q.w, q.y);
	return vec3(abs(q.z + (q.w - q.y) / (6.0 * d + 1e-10)), d / (q.x + 1e-10), q.x);
}

vec3 hsv2rgb(vec3 c) {
	vec3 p = abs(fract(c.xxx + vec3(1.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0);
	return c.z * mix(vec3(1.0), clamp(p - 1.0, 0.0, 1.0), c.y);
}

// Shadow multiplier, worked out once per pixel in fragment() and read in light().
varying vec3 shade;

void fragment() {
	vec4 paint = texture(paint_tex, UV);
	vec3 col = mix(base_color.rgb, paint.rgb, paint.a);
	float g = texture(grain_tex, UV * grain_scale).r;      // 0.5 = no change
	col *= 1.0 + (g - 0.5) * 2.0 * grain_strength;
	ALBEDO = col;

	vec3 hsv = rgb2hsv(pow(max(ALBEDO, vec3(0.0)), vec3(1.0 / 2.2)));
	vec3 darker = pow(hsv2rgb(vec3(hsv.x, min(1.0, hsv.y * 1.15 + 0.03), hsv.z * 0.72)), vec3(2.2));
	shade = mix(shadow_color.rgb, darker / max(ALBEDO, vec3(0.001)), mono);
}

void light() {
	// How much this pixel faces the light (1 = straight at it, <0 = away).
	float ndl = dot(NORMAL, LIGHT);
	// Snap it to two tones. ATTENUATION is 0 inside cast shadows.
	float lit = smoothstep(0.0, edge_softness, ndl) * ATTENUATION;

	vec3 tone = mix(shade, vec3(1.0), lit);
	// Middle band (mono only): lit pixels that face the light at a low angle.
	float grazing = mono * (1.0 - smoothstep(0.35, 0.35 + edge_softness, ndl)) * lit;
	tone = mix(tone, mix(shade, vec3(1.0), 0.55), grazing);
	// LIGHT_COLOR already includes PI (Godot convention), so divide it out.
	DIFFUSE_LIGHT += tone * LIGHT_COLOR / PI;
}
