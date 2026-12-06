// Draws a flat, translucent silhouette ONLY where the surface is hidden behind something else
// (foliage, walls). Used as next_pass on unit materials so soldiers stay readable in dense jungle.
shader_type spatial;
render_mode unshaded, depth_test_disabled, depth_draw_never, cull_back, blend_mix;

uniform vec4 silhouette_color : source_color = vec4(1.0, 0.8, 0.3, 0.45);
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest;
uniform float occluder_margin = 0.6;

void fragment() {
	// Linear depth of whatever opaque geometry is in front at this pixel.
	float scene_depth = texture(depth_texture, SCREEN_UV).r;
	vec4 view = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, scene_depth, 1.0);
	float scene_linear = -view.z / view.w;
	float my_linear = -VERTEX.z;

	// Visible normally, or only hidden by our own body parts (a head over a torso is ~0.4 m in front):
	// draw nothing. Only real occluders (leaves, walls) more than occluder_margin in front count.
	if (scene_linear > my_linear - occluder_margin) {
		discard;
	}
	ALBEDO = silhouette_color.rgb;
	ALPHA = silhouette_color.a;
}
