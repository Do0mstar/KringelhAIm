using Godot;

namespace Kringelheim.Game;

/// <summary>Kleine Hilfen, die mehrere Teile des Baumodus brauchen: Uhr, gespielte Maus, Hinweistext, Zeichnen von Flächen.</summary>
public partial class Observer
{
    /// <summary>Kleinster und größter Bildausschnitt außerhalb des Baumodus.</summary>
    private float _normalMinSize = 10f, _normalMaxSize = 130f;

    /// <summary>Gespielte Maus der Bauabläufe, sonst null.</summary>
    private Vector2? _scriptMouse;

    /// <summary>Hinweis zum Werkzeug Bauen, etwa warum ein Feld nicht taugt.</summary>
    public string BuildHint { get; private set; } = "";

    private static double Now => Time.GetTicksMsec() / 1000.0;

    /// <summary>Ecken des Feld-Sechsecks (Spitze oben) mit Innenradius r, in Feldbreiten.</summary>
    private static Vector3[] HexCorners(float r)
    {
        float c = r / 0.8660254f; // Umkreis
        var list = new Vector3[6];
        for (int n = 0; n < 6; n++)
        {
            float a = Mathf.DegToRad(90f + 60f * n);
            list[n] = new Vector3(c * Mathf.Cos(a), 0, c * Mathf.Sin(a));
        }
        return list;
    }

    private static void Strip(ImmediateMesh m, Vector3 a, Vector3 b, float half)
    {
        var dir = (b - a).Normalized();
        var side = new Vector3(-dir.Z, 0, dir.X) * half;
        m.SurfaceAddVertex(a - side); m.SurfaceAddVertex(b + side); m.SurfaceAddVertex(b - side);
        m.SurfaceAddVertex(a - side); m.SurfaceAddVertex(a + side); m.SurfaceAddVertex(b + side);
    }

    private static StandardMaterial3D Unshaded(Color c) => new()
    {
        AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        Transparency = c.A < 1f ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
    };

    /// <summary>Umriss als „umgedrehte Hülle“: nur die Rückseiten einer etwas größeren Form, einfarbig.</summary>
    private static StandardMaterial3D OutlineMaterial(Color c) => new()
    {
        AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Front,
    };
}
