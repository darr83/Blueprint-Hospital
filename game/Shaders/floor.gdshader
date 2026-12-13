// The painted floors (FloorPainter) with each tile's finish laid over them: sealed vinyl, safety vinyl,
// wood planks, terrazzo, carpet tiles or ceramic tiles. The finish map holds one texel per tile.
shader_type spatial;
render_mode blend_mix, depth_prepass_alpha, cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://Shaders/common.gdshaderinc"

uniform sampler2D painted : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D finishes : filter_nearest;

float fhash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

varying vec3 wpos;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec4 c = texture(painted, UV);
	ivec2 size = textureSize(finishes, 0);
	int id = int(texelFetch(finishes, clamp(ivec2(UV * vec2(size)), ivec2(0), size - 1), 0).r * 255.0 + 0.5);
	id = clamp(id, 0, 13);
	vec2 q = wpos.xz * KIND_SCALE[id];
	if (id == 2) {
		q = vec2(wpos.x * 0.3, wpos.z * 1.4); // planks: grain along x
	}
	vec4 d = texture(detail, vec3(q, float(id)));
	// Broad, soft wear across hard floors so big rooms don't look printed.
	float wear = texture(detail, vec3(wpos.xz * 0.06, 5.0)).r;
	float soft = (id == 2 || id == 10) ? 1.0 : (0.95 + 0.1 * wear);
	ALBEDO = c.rgb * (0.75 + 0.5 * d.r) * soft;
	if (id == 5) {
		// Standard floors and corridors: large calm glossy tiles, a metre square, with a soft joint (widened with distance so it never shimmers)
		// and a slight shade per tile.
		vec2 t = wpos.xz * 0.5 + 0.5;
		vec2 gg = abs(fract(t) - 0.5);
		float fw = length(fwidth(t));
		float j = 1.0 - smoothstep(0.008, 0.008 + max(fw * 1.2, 0.012), 0.5 - max(gg.x, gg.y));
		ALBEDO = c.rgb * (0.97 + 0.04 * fhash(floor(t))) * (0.99 + 0.02 * d.r) * (1.0 - 0.13 * j);
	}
	ALPHA = c.a;
	ROUGHNESS = id == 5 ? min(d.g, 0.32) : d.g;
	SPECULAR = id == 10 ? 0.3 : 0.55;
	NORMAL_MAP = texture(normals, vec3(q, float(id))).rgb;
	NORMAL_MAP_DEPTH = 0.6;
}
