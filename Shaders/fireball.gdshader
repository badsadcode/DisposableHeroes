// Explosion fireball: a noise-displaced sphere that burns from white-hot to dark smoke as `progress` goes 0 -> 1.
// Colours above 1.0 feed the glow. Driven per instance from Fx/ExplosionFx.
shader_type spatial;
render_mode unshaded, cull_back, depth_draw_never, shadows_disabled;

uniform sampler2D noise_tex : filter_linear, repeat_enable;
instance uniform float progress = 0.0;
instance uniform float seed = 0.0;

varying float n_v;

void vertex() {
	float n = texture(noise_tex, UV * 1.5 + vec2(seed, TIME * 0.3)).r;
	n_v = n;
	VERTEX += NORMAL * (n - 0.5) * 0.45;
}

void fragment() {
	float n = texture(noise_tex, UV * 3.0 + vec2(TIME * 0.6, seed * 2.0)).r * 0.6 + n_v * 0.4;
	// Cools fast: white-yellow core for a split second, then orange, red, and sooty smoke.
	float heat = clamp(1.0 - progress * 2.2, 0.0, 1.0);
	// Kept moderate on purpose: AgX tonemapping washes very bright values toward white.
	vec3 orange = vec3(1.5, 0.42, 0.07);
	vec3 yellow = vec3(1.9, 1.0, 0.25);
	vec3 hot = mix(orange, yellow, heat * heat * smoothstep(0.35, 0.8, n));
	vec3 soot = vec3(0.06, 0.045, 0.035);
	// Billowing structure: noise decides which lumps are still burning and which are already smoke.
	float burning = smoothstep(0.3, 0.7, n * 0.9 + heat * 0.55);
	ALBEDO = mix(soot, hot, burning);
	ALPHA = clamp((1.0 - progress) * 1.5, 0.0, 1.0) * smoothstep(0.2, 0.5, n + heat * 0.25);
}
