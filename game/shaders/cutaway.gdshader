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
global uniform vec2 cut_center;        // Mitte des Schnitts im Bild (-1..1); Baumodus: die Baufläche
global uniform vec4 cut_eye;           // Baumodus: Ort der Kamera, w = so nah davor steht alles nur im Weg (0 = aus)
global uniform vec4 cut_front;         // Baumodus: Richtung zur Kamera (x, z), ab diesem Abstand, w = Gelände darüber durchscheinend
global uniform sampler2D fog_mask : filter_linear;  // 1 = bekannt, 0 = Nebel; Texel (Spalte, Zeile)
global uniform vec3 fog_origin;        // Weltposition der Mitte von Feld (0, 0)
global uniform vec2 fog_size;          // Felder (Breite, Höhe)
global uniform vec4 fog_color;         // Farbe des Nebels
global uniform vec4 wind;              // Wind: Richtung (x, z in der Ebene), Stärke 0..1, frei

uniform vec4 albedo : source_color = vec4(1.0);
uniform bool use_vertex_color = false;
uniform float roughness = 0.9;
uniform bool cuttable = true;
uniform float sway = 0.0;              // wie stark sich das Modell im Wind wiegt (Kronen, Gras), 0 = starr
uniform bool local_wind = false;       // INSTANCE_CUSTOM.x trägt den örtlichen Wind des Felds (MultiMesh der Pflanzen)

varying vec3 world_pos;

void vertex() {
	if (sway > 0.0 && wind.z > 0.0) {
		// je höher über dem Fuß, desto mehr Ausschlag; Phase aus der Lage, damit nicht alles im Gleichtakt schwingt
		vec3 base = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
		vec3 dir = inverse(mat3(MODEL_MATRIX)) * vec3(wind.x, 0.0, wind.y);
		float len = length(dir);
		if (len > 0.0001) dir /= len;
		float h = max(VERTEX.y, 0.0);
		// Böen: breite Wellen, die mit dem Wind über die Insel ziehen, quer dazu unterschiedlich stark
		vec2 wd = vec2(wind.x, wind.y);
		float along = dot(base.xz, wd), across = dot(base.xz, vec2(-wd.y, wd.x));
		float front = 0.5 + 0.5 * sin(along * 0.22 - TIME * 0.9);
		float patch = 0.6 + 0.4 * sin(across * 0.13 + TIME * 0.17) * sin(along * 0.07 - TIME * 0.11);
		float gust = front * front * patch;
		float local = local_wind ? INSTANCE_CUSTOM.x : 1.0;
		float s = wind.z * local * (0.65 + 0.8 * gust);
		// feste Schwingfrequenz: eine Frequenz, die mit der Windstärke wechselt, ließe die Phase springen
		float t = TIME * 2.2 + base.x * 0.9 + base.z * 0.7;
		float lean = s * 0.6 + sin(t) * (0.15 + 0.5 * s) + sin(t * 2.3 + 1.7) * 0.15 * s;
		VERTEX += dir * h * h * sway * lean;
	}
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
	bool hill = cut_eye.w > 0.0 && !cuttable && world_pos.y > cut_front.w && dot(world_pos.xz, cut_front.xy) > cut_front.z;
	if (cut_radius > 0.0 && (hill || cuttable && world_pos.y > cut_y)) {
		vec4 clip = cut_view_proj * vec4(world_pos, 1.0);
		vec2 ndc = clip.xy / max(clip.w, 0.001) - cut_center; // -1..1 um die Mitte des Schnitts
		vec2 p = vec2(ndc.x * cut_aspect / cut_widen, ndc.y) * 0.5; // in Bildhöhen, waagrecht gestaucht
		float d = length(p) / cut_radius;
		// weicher, gerasterter Rand statt harter Kante
		float fade = clamp((1.0 - d) / 0.08, 0.0, 1.0);
		float noise = fract(sin(dot(floor(world_pos.xz * 16.0) + floor(world_pos.y * 16.0), vec2(12.9898, 78.233))) * 43758.5453);
		if (cut_eye.w > 0.0) {
			if (clip.w <= 0.0) fade = 0.0;                 // hinter der Kamera (zählt nur für Schatten)
			else if (distance(world_pos, cut_eye.xyz) < cut_eye.w) fade = 1.0;
		}
		if (hill) {
			// Hügel vor der Baufläche: feines Raster im Bild, man sieht durch und ahnt ihn noch
			fade *= 0.8;
			noise = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
		}
		if (fade > noise) discard;
	}
	vec3 c = albedo.rgb;
	if (use_vertex_color) c *= srgb_to_linear(COLOR.rgb);
	float fog = 1.0 - smoothstep(0.2, 0.8, known_at(world_pos));
	ALBEDO = mix(c, fog_color.rgb, fog * fog_color.a);
	ROUGHNESS = mix(roughness, 1.0, fog);
}
