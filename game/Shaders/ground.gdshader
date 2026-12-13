// The grounds (Ground3D): soft world-space texture over each tile's plain colour, so nothing looks tiled.
// UV.x: 20 grass, 21 tarmac, 22 block paving, 23 bare screed. Fine detail fades out before it could shimmer.
shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

varying vec3 wpos;
varying flat float kind;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	kind = UV.x;
}

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
	vec2 i = floor(p); vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), u.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), u.x), u.y);
}
float fbm(vec2 p) {
	float v = 0.0; float a = 0.5;
	for (int i = 0; i < 4; i++) { v += a * noise(p); p = p * 2.03 + 17.1; a *= 0.5; }
	return v;
}
// Fades fine detail out where it would shimmer (when it gets smaller than a pixel or two).
float fine(vec2 p, float freq) {
	float w = length(fwidth(p * freq));
	return mix(noise(p * freq), 0.5, clamp(w * 1.2 - 0.3, 0.0, 1.0));
}
vec3 lin(vec3 c) { return mix(pow((c + vec3(0.055)) / 1.055, vec3(2.4)), c / 12.92, lessThan(c, vec3(0.04045))); }

void fragment() {
	int id = int(kind + 0.5);
	vec3 base = lin(COLOR.rgb);
	vec2 p = wpos.xz;
	float shade = 1.0;
	float rough = 0.9;
	if (id == 20) {
		float big = fbm(p * 0.035);
		float clump = fbm(p * 0.22);
		float blade = fine(p, 3.0);
		{
			shade = 0.8 + 0.3 * big + 0.16 * clump + 0.1 * blade;
			base = mix(base, base * vec3(1.12, 1.03, 0.78), smoothstep(0.5, 0.8, big) * 0.7);
			// Little daisies and clover dots here and there.
			vec2 cell = floor(p * 1.6);
			float h = hash(cell);
			vec2 off = fract(p * 1.6) - vec2(fract(h * 13.1), fract(h * 71.7));
			float dot_ = 1.0 - smoothstep(0.03, 0.06, length(off));
			dot_ *= step(0.93, h) * (1.0 - clamp(length(fwidth(p * 1.6)) * 6.0 - 1.0, 0.0, 1.0));
			base = mix(base, vec3(0.9, 0.9, 0.82), dot_ * 0.8);
		}
		rough = 0.95;
	} else if (id == 21) {
		float grain = fine(p, 9.0);
		float patch = fbm(p * 0.08);
		shade = 0.92 + 0.12 * patch + 0.1 * (grain - 0.5);
		{
			// Worn tyre tracks: slightly darker, smoother bands every road lane.
			float lane = abs(fract(p.y / 3.5 + 0.12) - 0.5);
			shade *= 1.0 - 0.05 * smoothstep(0.32, 0.45, lane);
		}
		rough = 0.82;
	} else if (id == 22) {
		{
			// Small block paving, stretcher bond.
			vec2 q = p * vec2(1.25, 2.5);
			q.x += step(1.0, mod(floor(q.y), 2.0)) * 0.5;
			vec2 g = 0.5 - abs(fract(q) - 0.5);
			float w = length(fwidth(q));
			float joint = 1.0 - smoothstep(0.03, 0.03 + max(w, 0.04), min(g.x, g.y));
			joint *= 1.0 - smoothstep(0.12, 0.25, w);
			shade = (0.94 + 0.1 * hash(floor(q))) * (1.0 - 0.18 * joint);
			base = mix(base, base * vec3(1.05, 0.97, 0.9), 0.5);
		}
		rough = 0.85;
	} else {
		// Bare screed with a thin saw-cut joint every two metres.
		vec2 q = p / 4.0;
		vec2 g = 0.5 - abs(fract(q) - 0.5);
		float w = length(fwidth(q));
		float joint = 1.0 - smoothstep(0.004, 0.004 + max(w, 0.006), min(g.x, g.y));
		shade = (0.97 + 0.05 * fbm(p * 0.3) + 0.03 * fine(p, 6.0)) * (1.0 - 0.1 * joint);
	}
	ALBEDO = base * shade;
	ROUGHNESS = rough;
	SPECULAR = 0.3;
}
