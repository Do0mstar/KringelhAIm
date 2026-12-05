// Gemeinsames Material für Gelände, Bewuchs und Bauwerke.
// Schnitt-Ansicht: In der Bildmitte wird alles oberhalb der Schnitthöhe ausgeblendet, damit man in
// Häuser hineinschauen kann. Die Bildposition wird mit der Hauptkamera berechnet (cut_view_proj),
// damit auch die Schatten zum Bild passen.
// Nebel: Felder außerhalb des bekannten Gebiets werden mit fog_mask (1 Texel je Feld) verschleiert.
shader_type spatial;
render_mode cull_disabled;

global uniform float cut_y;            // Schnitthöhe (Weltkoordinaten)
global uniform float cut_radius;       // Radius als Anteil der Bildhöhe; 0 = aus
global uniform float cut_aspect;       // Breite / Höhe des Bildes
global uniform float cut_widen;        // Oval: so viel breiter als hoch
global uniform mat4 cut_view_proj;     // Ansicht × Projektion der Hauptkamera
global uniform sampler2D fog_mask : filter_linear;  // 1 = bekannt, 0 = Nebel; Texel (Spalte, Zeile)
global uniform vec3 fog_origin;        // Weltposition der Mitte von Feld (0, 0)
global uniform vec2 fog_size;          // Felder (Breite, Höhe)
global uniform vec4 fog_color;         // Farbe des Nebels

uniform vec4 albedo : source_color = vec4(1.0);
uniform bool use_vertex_color = false;
uniform float roughness = 0.9;
uniform bool cuttable = true;

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

vec3 srgb_to_linear(vec3 c) {
	return mix(pow((c + 0.055) / 1.055, vec3(2.4)), c / 12.92, step(c, vec3(0.04045)));
}

float known_at(vec3 p) {
	vec2 local = p.xz - fog_origin.xz;
	float row = local.y / 0.8660254;
	float col = local.x - 0.5 * mod(floor(row + 0.5), 2.0); // ungerade Zeilen sind halb versetzt
	return texture(fog_mask, (vec2(col, row) + 0.5) / fog_size).r;
}

void fragment() {
	if (cuttable && cut_radius > 0.0 && world_pos.y > cut_y) {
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
	float fog = 1.0 - smoothstep(0.2, 0.8, known_at(world_pos));
	ALBEDO = mix(c, fog_color.rgb, fog * fog_color.a);
	ROUGHNESS = mix(roughness, 1.0, fog);
}
