// The last layer of the app, for the Accessibility settings (scripts/Settings/Comfort.cs):
//   shift    - moves the colors a person can't tell apart into ones they can;
//   contrast - light paper becomes white, ink becomes black.
shader_type canvas_item;

uniform sampler2D screen : hint_screen_texture, filter_nearest;
uniform mat3 shift;
uniform float contrast = 0.0;

void fragment() {
	vec3 c = texture(screen, SCREEN_UV).rgb;
	vec3 light = shift * pow(c, vec3(2.2));                       // the matrix works with real light, not screen values
	c = pow(clamp(light, 0.0, 1.0), vec3(1.0 / 2.2));
	vec3 strong = clamp((c - 0.13) / (0.83 - 0.13), 0.0, 1.0);
	COLOR = vec4(mix(c, pow(strong, vec3(1.15)), contrast), 1.0);
}
