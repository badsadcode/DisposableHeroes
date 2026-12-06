// Soft, lit smoke/dust puff on a camera-facing quad. Lit (not unshaded) so it catches sunlight and the
// explosion flash. Per-instance colour, opacity and noise seed come from Fx/ExplosionFx.
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, specular_disabled, shadows_disabled;

uniform sampler2D noise_tex : filter_linear, repeat_enable;
instance uniform vec4 smoke_color : source_color = vec4(0.3, 0.3, 0.3, 1.0);
instance uniform float opacity = 1.0;
instance uniform float seed = 0.0;

void vertex() {
	// Billboard, keeping the node's scale.
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
	MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(
		vec4(length(MODEL_MATRIX[0].xyz), 0.0, 0.0, 0.0),
		vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0),
		vec4(0.0, 0.0, length(MODEL_MATRIX[2].xyz), 0.0),
		vec4(0.0, 0.0, 0.0, 1.0));
	MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
}

void fragment() {
	vec2 c = UV - 0.5;
	float d = length(c) * 2.0;
	float n = texture(noise_tex, UV * 0.9 + vec2(seed, seed * 0.7) + vec2(TIME * 0.02, -TIME * 0.03)).r;
	float a = smoothstep(1.0, 0.25, d + (n - 0.5) * 0.7);
	ALBEDO = smoke_color.rgb * (0.75 + 0.5 * n);
	ALPHA = a * opacity * smoke_color.a;
}
