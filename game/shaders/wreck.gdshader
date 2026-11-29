// A dead machine's wreck (M6-V35, CombatViews): the machine's own body mesh, one MultiMesh instance per wreck, drawn as the
// live model is (team_colour.gdshader's atlas rule: a team texel in the owner's colour, every other texel as it is, each sample
// kept inside its tile) but darkened by `brightness` (the corpse marker's shade), and under the fog as a corpse marker is: the
// instance takes the fog state of the cell under its origin, not drawn on unexplored ground, darkened on explored ground.
// The owner's colour comes per instance (INSTANCE_CUSTOM.rgb, linear). Without fog uniforms the fog texture reads white
// (visible), so a match without fog draws every wreck clear.
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/fog.gdshaderinc"

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform float gain = 1.25;
uniform float roughness = 0.9;
uniform float prop_roughness = 0.8;
uniform vec2 atlas_grid = vec2(1.0);
uniform float brightness = 0.85;

varying flat float fog_s;
varying flat vec3 team_colour;

void vertex() {
	fog_s = fog_state_cell((MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xz);
	team_colour = INSTANCE_CUSTOM.rgb;
}

void fragment() {
	if (fog_s < 0.5) {
		discard;
	}
	vec2 grid = max(atlas_grid, vec2(1.0));
	vec2 size = vec2(textureSize(albedo_texture, 0));
	vec2 tile = clamp(floor(UV * grid), vec2(0.0), grid - 1.0);
	vec2 dx = dFdx(UV * size);
	vec2 dy = dFdy(UV * size);
	float lod = max(0.0, 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 1e-8)));
	vec2 margin = min(0.5 * exp2(lod) / size, 0.5 / grid);
	vec4 texel = texture(albedo_texture, clamp(UV, tile / grid + margin, (tile + 1.0) / grid - margin));
	float team = step(texel.a, 0.625);
	float prop = (1.0 - team) * step(texel.a, 0.875);
	// Culled like the team surface: the back face in the view, the front face in the shadow pass.
	if (team > 0.5 && FRONT_FACING == IN_SHADOW_PASS) {
		discard;
	}
	float shade = clamp(texel.r * gain, 0.0, 1.0);
	ALBEDO = fog_apply(mix(texel.rgb, team_colour * shade, team) * brightness, fog_s);
	ROUGHNESS = mix(roughness, prop_roughness, prop);
	METALLIC = 0.0;
}
