// Toon (cel) shader: flat poster colors with one hard light/shadow step.
// Every 3D object uses this. ToonMaterials.cs fills in "albedo" (and the
// texture, if any) from the color each model was authored with.
shader_type spatial;
// No ambient light or sky reflections: only the sun, so colors stay true to the palette.
render_mode ambient_light_disabled;

uniform vec4 albedo : source_color = vec4(1.0);
uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable, hint_default_white;
uniform vec2 uv_scale = vec2(1.0);
// Pixels with texture alpha below this are cut out (0 = never cut).
uniform float alpha_cut = 0.0;
// Color multiplied into the shadow side. A purple-grey (Volcano Smoke) keeps
// shadows colorful instead of muddy, like printed posters.
uniform vec4 shadow_color : source_color = vec4(0.70, 0.64, 0.74, 1.0);
// Width of the light/shadow edge. 0 = razor sharp.
uniform float edge_softness : hint_range(0.0, 0.5) = 0.04;
// 0 = shadows tinted with shadow_color (above).
// 1 = "monochromatic": shadows are a darker, richer shade of the SAME color,
//     plus a middle tone where the light only grazes the surface.
uniform float mono : hint_range(0.0, 1.0) = 0.0;
// 1 = multiplied by the color of each copy (the leaves of the window plant).
uniform float tinted : hint_range(0.0, 1.0) = 0.0;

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

void vertex() {
	UV *= uv_scale;
}

void fragment() {
	vec4 tex = texture(albedo_texture, UV);
	if (tex.a < alpha_cut) {
		discard;
	}
	ALBEDO = albedo.rgb * tex.rgb * mix(vec3(1.0), COLOR.rgb, tinted);

	// Monochromatic shadow = a darker, slightly richer shade of the same color.
	// Godot multiplies the light by ALBEDO afterwards, so we store darker / ALBEDO.
	// (Done in sRGB, the space the palette was picked in; ALBEDO is linear.)
	vec3 hsv = rgb2hsv(pow(ALBEDO, vec3(1.0 / 2.2)));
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
