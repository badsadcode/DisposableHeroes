// Blast shockwave: an expanding ring on the ground that bends whatever is behind it (heat distortion).
// Reads the screen and re-draws it offset along the ring. Fades out as `progress` goes 0 -> 1.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;
instance uniform float progress = 0.0;

void fragment() {
	vec2 c = UV - 0.5;
	float d = length(c) * 2.0;
	float ring = smoothstep(0.68, 0.88, d) * smoothstep(1.0, 0.9, d);
	float fade = 1.0 - progress;
	vec2 dir = c / max(length(c), 0.0001);
	vec2 offset = dir * ring * fade * 0.03;
	ALBEDO = texture(screen_tex, SCREEN_UV - offset).rgb * (1.0 + ring * fade * 0.25);
	ALPHA = ring * fade;
}
