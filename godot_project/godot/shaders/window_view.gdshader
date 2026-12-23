// The landscape behind the window: two pictures and how far the second one
// has faded in (scripts/Room/WindowView.cs). Unshaded, so it stays bright.
shader_type spatial;
render_mode unshaded;

uniform sampler2D view_now : source_color, filter_linear_mipmap;
uniform sampler2D view_next : source_color, filter_linear_mipmap;
uniform float fade : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	ALBEDO = mix(texture(view_now, UV).rgb, texture(view_next, UV).rgb, fade);
}
