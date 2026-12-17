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

void vertex() {
	UV *= uv_scale;
}

void fragment() {
	vec4 tex = texture(albedo_texture, UV);
	if (tex.a < alpha_cut) {
		discard;
	}
	ALBEDO = albedo.rgb * tex.rgb;
}

void light() {
	// How much this pixel faces the light (1 = straight at it, <0 = away).
	float ndl = dot(NORMAL, LIGHT);
	// Snap it to two tones. ATTENUATION is 0 inside cast shadows.
	float lit = smoothstep(0.0, edge_softness, ndl) * ATTENUATION;
	vec3 tone = mix(shadow_color.rgb, vec3(1.0), lit);
	// LIGHT_COLOR already includes PI (Godot convention), so divide it out.
	DIFFUSE_LIGHT += tone * LIGHT_COLOR / PI;
}
