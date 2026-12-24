namespace Kringelheim.Sim.Dorf;

/// <summary>Wohin jemand schaut (Plan Beziehungen, Schritt 1). <c>Dream</c>: ins Leere, er bekommt gerade wenig mit.</summary>
public enum GazeKind { Ahead, Fire, Person, Dream }

/// <summary>Blickziel: bei <see cref="GazeKind.Person"/> die Nummer des Förmlings, bei <see cref="GazeKind.Fire"/> das Feld.</summary>
public readonly record struct Gaze(GazeKind Kind, int Target = -1);

/// <summary>Zeichen in einer Bildblase.</summary>
public enum Sign { None, Heart, Flash, Question, Tear, Note, Bed, Food, Fire, Fish, Paw, Log }

/// <summary>Was die Bildblase zeigt: wen er meint (Nummer, sonst -1) und ein Zeichen dazu.</summary>
public readonly record struct Picture(Sign Sign, int About = -1);
