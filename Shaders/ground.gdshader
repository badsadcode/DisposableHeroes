// Battlefield ground: grass, dirt and leaf litter blended in broad irregular patches (world-space tiling),
// plus a world-space PAINT MASK that keeps the aftermath forever:
//   paint_mask.r = blood    paint_mask.g = scorch
// The mask is deliberately low-res and nearest-filtered: blood soaks in as blocky "pixels", matching the
// pixel-cube gore particles. Painted from C# by Fx/GroundPaint.
shader_type spatial;

uniform sampler2D grass_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D litter_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D patch_noise : filter_linear, repeat_enable;
uniform sampler2D paint_mask : filter_nearest, repeat_disable;

uniform float tile_metres = 3.2;
uniform float map_half_extent = 50.0;
uniform vec3 blood_color : source_color = vec3(0.36, 0.035, 0.02);

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 uv = world_pos.xz / tile_metres;
	vec3 grass = texture(grass_tex, uv).rgb;
	vec3 dirt = texture(dirt_tex, uv * 0.93 + vec2(0.37, 0.11)).rgb;
	vec3 litter = texture(litter_tex, uv * 1.07 + vec2(0.71, 0.53)).rgb;

	// Big soft patches so the tiling never reads as a grid from the tactical camera.
	float n1 = texture(patch_noise, world_pos.xz / 46.0).r;
	float n2 = texture(patch_noise, world_pos.xz / 27.0 + vec2(0.5, 0.21)).r;
	vec3 col = mix(grass, dirt, smoothstep(0.56, 0.7, n1));
	col = mix(col, litter, smoothstep(0.58, 0.74, n2) * 0.85);
	float rough = mix(0.9, 0.86, smoothstep(0.56, 0.7, n1));

	vec2 muv = world_pos.xz / (2.0 * map_half_extent) + 0.5;
	vec4 paint = texture(paint_mask, muv);

	// Scorch: charred black, dead matte.
	col = mix(col, col * 0.1 + vec3(0.018, 0.016, 0.014), paint.g);
	rough = mix(rough, 1.0, paint.g);

	// Blood: dark, a little wet. Not too glossy: a mirror-smooth red reflects the blue sky and reads purple.
	col = mix(col, blood_color, paint.r);
	rough = mix(rough, 0.55, paint.r);

	ALBEDO = col;
	ROUGHNESS = rough;
	SPECULAR = mix(0.3, 0.4, paint.r);
}
