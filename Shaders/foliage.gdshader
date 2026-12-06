// Jungle vegetation: ferns, bushes, palm fronds, grass. Expects UV.y = 0 at the root and 1 at the tips
// (see World/VegetationMeshes). Sways with the wind, more at the tips, each plant on its own phase.
// Two-sided, with backlight so sunlight glows through the leaves. Per-plant colour variation comes from the
// `tint` instance uniform (MeshInstance3D) or the vertex/instance COLOR (MultiMesh grass).
shader_type spatial;
render_mode cull_disabled;

instance uniform vec4 tint : source_color = vec4(1.0);
uniform vec3 base_color : source_color = vec3(0.09, 0.2, 0.06);
uniform vec3 tip_color : source_color = vec3(0.3, 0.46, 0.13);
uniform float sway = 0.1;
uniform float sway_speed = 1.2;
uniform float roughness = 0.72;
uniform float translucency = 0.55;

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz; // per plant (per instance for MultiMesh)
	float h = UV.y * UV.y;
	float t = TIME * sway_speed + origin.x * 0.21 + origin.z * 0.17;
	float gust = 0.6 + 0.4 * sin(TIME * 0.37 + origin.x * 0.05);
	VERTEX.x += sin(t) * sway * h * gust;
	VERTEX.z += cos(t * 0.83) * sway * 0.6 * h * gust;
}

void fragment() {
	vec3 c = mix(base_color, tip_color, clamp(UV.y, 0.0, 1.0)) * tint.rgb * COLOR.rgb;
	if (!FRONT_FACING) {
		NORMAL = -NORMAL;
	}
	ALBEDO = c;
	ROUGHNESS = roughness;
	SPECULAR = 0.3;
	BACKLIGHT = c * translucency;
}
