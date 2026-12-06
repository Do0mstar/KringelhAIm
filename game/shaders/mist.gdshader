shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

// Bodennebel: eine waagrechte Schicht dicht über dem Meer. Wo das Gelände sie durchstößt, blendet sie weich aus,
// so liegt der Nebel nur über Wasser und in Senken. Wolkiges Muster aus Wertrauschen, das mit dem Wind treibt.

global uniform vec4 wind;
uniform vec4 mist_color : source_color = vec4(0.9, 0.9, 0.9, 1.0);
uniform float strength = 0.0;
uniform float softness = 0.35;
uniform float scale = 0.06;
uniform float seed = 0.0;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;

varying vec3 world_pos;

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

float noise(vec2 p)
{
	vec2 i = floor(p), f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), u.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), u.x), u.y);
}

float fbm(vec2 p)
{
	float v = 0.0, a = 0.5;
	for (int i = 0; i < 4; i++) { v += a * noise(p); p *= 2.03; a *= 0.5; }
	return v;
}

void vertex()
{
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment()
{
	// Abstand zum Gelände dahinter, in Sichtrichtung (funktioniert auch mit der Parallelprojektion)
	float d = texture(depth_tex, SCREEN_UV).r;
	vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, d, 1.0);
	behind.xyz /= behind.w;
	float gap = VERTEX.z - behind.z;
	float soft = clamp(gap / softness, 0.0, 1.0);

	vec2 drift = wind.xy * (0.15 + wind.z) * TIME * 0.4;
	float n = fbm((world_pos.xz + drift) * scale + seed);
	float cloud = smoothstep(0.3, 0.75, n);
	ALBEDO = mist_color.rgb;
	ALPHA = clamp(strength * cloud * soft, 0.0, 0.6);
}
