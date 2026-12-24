using System.Collections.Generic;
using Godot;

namespace Kringelheim.Game;

/// <summary>Treffer eines Strahls im Physikraum.</summary>
public readonly record struct RayHit(GodotObject? Collider, Vector3 Position, Vector3 Normal = default);

/// <summary>
/// Alle Abfragen an den Physikraum gehen hier durch, nie direkt. Grund ist ein Absturz auf Adrians Testrechner
/// (24.12.2026, „_ref (core/variant/array.cpp:61)“): Godot 4.4 hält Listen und Abfragen, die man einem Aufruf übergibt, unter
/// Windows nicht fest. Räumt .NET währenddessen auf, weil gerade ein anderer Thread Speicher braucht (die Suche nach
/// Plätzen beim Bauen), greift Godot auf Freigegebenes zu. Hier bleibt alles bis zum ausdrücklichen Freigeben in Benutzung.
/// </summary>
public static class SpaceQuery
{
    // einmal angelegt: Auch ein Schlüssel aus Text wäre sonst ein Wegwerfobjekt je Zugriff
    private static readonly Variant Collider = "collider", Position = "position", RidKey = "rid", NormalKey = "normal";

    /// <summary>Erster Treffer zwischen zwei Punkten, oder null.</summary>
    public static RayHit? Ray(this PhysicsDirectSpaceState3D space, Vector3 from, Vector3 to, uint mask = uint.MaxValue, IEnumerable<Rid>? exclude = null)
    {
        using var q = new PhysicsRayQueryParameters3D();
        q.From = from;
        q.To = to;
        q.CollisionMask = mask;
        using var without = ListOf(exclude);
        if (without != null) q.Exclude = new Godot.Collections.Array<Rid>(without);
        using var hit = space.IntersectRay(q);
        return hit.Count == 0 ? null : new RayHit(hit[Collider].AsGodotObject(), hit[Position].AsVector3(), hit[NormalKey].AsVector3());
    }

    /// <summary>Körper, die eine Form an dieser Stelle berührt, höchstens <paramref name="max"/>.</summary>
    public static List<Rid> Touching(this PhysicsDirectSpaceState3D space, Shape3D shape, Transform3D at, uint mask, int max, float margin = 0f, IEnumerable<Rid>? exclude = null)
    {
        using var q = new PhysicsShapeQueryParameters3D();
        q.Shape = shape;
        q.Transform = at;
        q.CollisionMask = mask;
        q.Margin = margin;
        using var without = ListOf(exclude);
        if (without != null) q.Exclude = new Godot.Collections.Array<Rid>(without);
        using var hits = (Godot.Collections.Array)space.IntersectShape(q, max);
        var found = new List<Rid>(hits.Count);
        for (int i = 0; i < hits.Count; i++)
        {
            using var hit = hits[i].AsGodotDictionary();
            found.Add(hit[RidKey].AsRid());
        }
        return found;
    }

    /// <summary>Wie <see cref="Touching"/>, aber die Körper selbst (Godot-Objekte).</summary>
    public static List<GodotObject> TouchingObjects(this PhysicsDirectSpaceState3D space, Shape3D shape, Transform3D at, uint mask, int max, float margin = 0f, IEnumerable<Rid>? exclude = null)
    {
        using var q = new PhysicsShapeQueryParameters3D();
        q.Shape = shape;
        q.Transform = at;
        q.CollisionMask = mask;
        q.Margin = margin;
        using var without = ListOf(exclude);
        if (without != null) q.Exclude = new Godot.Collections.Array<Rid>(without);
        using var hits = (Godot.Collections.Array)space.IntersectShape(q, max);
        var found = new List<GodotObject>(hits.Count);
        for (int i = 0; i < hits.Count; i++)
        {
            using var hit = hits[i].AsGodotDictionary();
            if (hit[Collider].AsGodotObject() is { } o) found.Add(o);
        }
        return found;
    }

    /// <summary>Liegt der Punkt in einem Körper der Maske?</summary>
    public static bool Inside(this PhysicsDirectSpaceState3D space, Vector3 at, uint mask)
    {
        using var q = new PhysicsPointQueryParameters3D();
        q.Position = at;
        q.CollisionMask = mask;
        using var hits = (Godot.Collections.Array)space.IntersectPoint(q, 1);
        return hits.Count > 0;
    }

    /// <summary>Welcher Anteil des Wegs (0..1) frei ist, wenn die Form um <paramref name="motion"/> wandert.</summary>
    public static float FreeShare(this PhysicsDirectSpaceState3D space, Shape3D shape, Transform3D at, Vector3 motion, IEnumerable<Rid>? exclude = null)
    {
        using var q = new PhysicsShapeQueryParameters3D();
        q.Shape = shape;
        q.Transform = at;
        q.Motion = motion;
        using var without = ListOf(exclude);
        if (without != null) q.Exclude = new Godot.Collections.Array<Rid>(without);
        return space.CastMotion(q)[0];
    }

    /// <summary>
    /// Die untypisierte Liste hinter <c>Array&lt;Rid&gt;</c>: Nur sie lässt sich freigeben, und solange sie in Benutzung ist,
    /// verschwindet auch der Inhalt nicht.
    /// </summary>
    private static Godot.Collections.Array? ListOf(IEnumerable<Rid>? rids) =>
        rids == null ? null : (Godot.Collections.Array)new Godot.Collections.Array<Rid>(rids);
}
