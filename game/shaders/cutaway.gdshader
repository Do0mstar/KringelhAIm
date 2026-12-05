// Schnitt-Ansicht: In der Bildmitte wird alles oberhalb der Schnitthöhe ausgeblendet, damit man in
// Häuser hineinschauen kann. Die Bildposition wird mit der Hauptkamera berechnet (cut_view_proj),
// damit auch die Schatten zum Bild passen.
shader_type spatial;
render_mode cull_disabled;

global uniform float cut_y;            // Schnitthöhe (Weltkoordinaten)
global uniform float cut_radius;       // Radius als Anteil der Bildhöhe; 0 = aus
global uniform float cut_aspect;       // Breite / Höhe des Bildes
global uniform float cut_widen;        // Oval: so viel breiter als hoch
global uniform mat4 cut_view_proj;     // Ansicht × Projektion der Hauptkamera

uniform vec4 albedo : source_color = vec4(1.0);
uniform bool use_vertex_color = false;
uniform float roughness = 0.9;

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

vec3 srgb_to_linear(vec3 c) {
	return mix(pow((c + 0.055) / 1.055, vec3(2.4)), c / 12.92, step(c, vec3(0.04045)));
}

void fragment() {
	if (cut_radius > 0.0 && world_pos.y > cut_y) {
		vec4 clip = cut_view_proj * vec4(world_pos, 1.0);
		vec2 ndc = clip.xy / clip.w;                       // -1..1
		vec2 p = vec2(ndc.x * cut_aspect / cut_widen, ndc.y) * 0.5; // in Bildhöhen, waagrecht gestaucht
		float d = length(p) / cut_radius;
		// weicher, gerasterter Rand statt harter Kante
		float fade = clamp((1.0 - d) / 0.08, 0.0, 1.0);
		float noise = fract(sin(dot(floor(world_pos.xz * 16.0) + floor(world_pos.y * 16.0), vec2(12.9898, 78.233))) * 43758.5453);
		if (fade > noise) discard;
	}
	vec3 c = albedo.rgb;
	if (use_vertex_color) c *= srgb_to_linear(COLOR.rgb);
	ALBEDO = c;
	ROUGHNESS = roughness;
}
