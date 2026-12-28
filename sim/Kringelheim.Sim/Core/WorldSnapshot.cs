using System.Collections;
using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Kringelheim.Sim.Bauen;
using Kringelheim.Sim.Dorf;
using Kringelheim.Sim.Lebewesen;
using Kringelheim.Sim.Oekosystem;

namespace Kringelheim.Sim.Core;

/// <summary>Dieses Feld gehört nicht in den Schnappschuss; beim Laden bleibt der Wert der frisch angelegten Welt stehen.</summary>
[AttributeUsage(AttributeTargets.Field)]
internal sealed class NotInSnapshotAttribute : Attribute;

/// <summary>Die Datei passt nicht zu diesem Programmstand; die Welt muss gerechnet werden.</summary>
public sealed class SnapshotMismatchException(string message) : Exception(message);

/// <summary>
/// Schreibt und liest den ganzen Zustand einer Simulation. Geht über alle Felder, neue Felder und Systeme sind also von
/// selbst dabei. Geladen wird in eine frisch angelegte Simulation gleicher Bauart: Vorhandene Objekte werden an Ort und
/// Stelle überschrieben, Arten und Kataloge kommen aus dem Programm.
/// <para><see cref="Save"/>/<see cref="Load"/>: Schnappschuss vor der Ankunft, damit der Vorlauf nicht bei jedem Start gerechnet
/// werden muss; er gilt nur für den Programmstand, der ihn geschrieben hat. Spielstände (<see cref="SaveGame"/>) nutzen
/// denselben Weg nachsichtig: Zu jedem Typ steht sein Aufbau in der Datei, deshalb darf er sich seither geändert haben.
/// Entfallene Felder werden überlesen, neue behalten ihren Anfangswert, Aufzählungen gehen nach Namen.</para>
/// </summary>
public static class WorldSnapshot
{
    private const string Magic = "KringelheimSchnappschuss2";
    private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private enum Kind : byte { Null, Known, New, Catalog }
    private enum Shape : byte { Text, Number, Enum, Nullable, Array, Entries, Fields }

    public static void Save(Simulation sim, Stream target)
    {
        if (sim.World.Village.HasArrived) throw new InvalidOperationException("Schnappschuss nur vor der Ankunft; danach ist es ein Spielstand (SaveGame).");
        using var zip = new BrotliStream(target, CompressionLevel.Optimal, leaveOpen: true);
        using var w = new BinaryWriter(zip, Encoding.UTF8);
        w.Write(Magic);
        w.Write(DataHash());
        w.Write(sim.World.Seed);
        w.Write(sim.World.Terrain.Width);
        w.Write(sim.World.Terrain.FieldCount);
        new Writer(w).Run(sim);
        w.Write(Magic); // Ende: erkennt abgeschnittene Dateien
    }

    /// <summary>
    /// Überschreibt <paramref name="fresh"/> mit dem gespeicherten Stand. Nach einer Ausnahme ist die Simulation unbrauchbar.
    /// </summary>
    public static void Load(Simulation fresh, Stream source)
    {
        using var zip = new BrotliStream(source, CompressionMode.Decompress, leaveOpen: true);
        using var r = new BinaryReader(zip, Encoding.UTF8);
        if (r.ReadString() != Magic) throw new SnapshotMismatchException("Kein Schnappschuss.");
        if (r.ReadString() != DataHash()) throw new SnapshotMismatchException("Andere Daten (Arten, Güter …).");
        if (r.ReadUInt64() != fresh.World.Seed || r.ReadInt32() != fresh.World.Terrain.Width || r.ReadInt32() != fresh.World.Terrain.FieldCount)
            throw new SnapshotMismatchException("Andere Welt (Seed oder Größe).");
        ReadState(fresh, r, strict: true);
        if (r.ReadString() != Magic) throw new SnapshotMismatchException("Ende fehlt.");
    }

    internal static void WriteState(Simulation sim, BinaryWriter w) => new Writer(w).Run(sim);

    /// <param name="strict">Jede Abweichung im Aufbau ist ein Fehler (Schnappschuss); sonst wird übernommen, was es noch gibt.</param>
    internal static void ReadState(Simulation fresh, BinaryReader r, bool strict)
    {
        // Ein Probelauf des Schreibers sammelt die Arten der frischen Welt ein
        var collect = new Writer(new BinaryWriter(Stream.Null));
        collect.Run(fresh);
        // Was in der frischen Welt noch nicht lebt: Förmlinge auf der Insel, Tiere auf der Lichtung
        foreach (var s in CreatureCatalog.DefaultAnimals()) collect.Catalog.TryAdd(CatalogKey(s)!, s);
        if (fresh.Creatures?.Villagers is { } v) collect.Catalog.TryAdd(CatalogKey(v.Species)!, v.Species);
        new Reader(r, collect.Catalog, strict).Run(fresh);
    }

    /// <summary>Alles, was im Zustand steckt, unkomprimiert; auch nach der Ankunft. Nur zum Vergleichen in Tests.</summary>
    internal static byte[] Dump(Simulation sim)
    {
        var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms)) new Writer(w).Run(sim);
        return ms.ToArray();
    }

    private static string DataHash()
    {
        var asm = typeof(WorldSnapshot).Assembly;
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var name in asm.GetManifestResourceNames().Order(StringComparer.Ordinal))
        {
            using var s = asm.GetManifestResourceStream(name)!;
            using var text = new StreamReader(s);
            // Zeilenenden angleichen: Git legt sie unter Windows anders ab
            sha.AppendData(Encoding.UTF8.GetBytes(name + "\n" + text.ReadToEnd().ReplaceLineEndings("\n")));
        }
        return Convert.ToHexString(sha.GetHashAndReset());
    }

    /// <summary>Unveränderliche Kataloge: Nur der Schlüssel wird gespeichert, das Objekt kommt aus dem Programm.</summary>
    private static string? CatalogKey(object o) => o switch
    {
        CreatureSpecies s => "tier:" + s.Id,
        PlantSpecies s => "pflanze:" + s.Id,
        FishSpecies s => "fisch:" + s.Id,
        VillagerData => "foermlinge",
        Good g => GoodsCatalog.Default.TryGetValue(g.Id, out var known) && ReferenceEquals(known, g) ? "gut:" + g.Id : g.Id.StartsWith(SeedPrefix, StringComparison.Ordinal) ? "saatgut:" + g.Id[SeedPrefix.Length..] : null,
        BuildMaterial m => "material:" + m.Id,
        Recipe x => "rezept:" + x.Id,
        _ => null,
    };

    private const string SeedPrefix = "saat_";

    /// <summary>Das Objekt zum Schlüssel: Arten aus der frischen Welt (<paramref name="fresh"/>), Güter und Baumaterial aus ihren Katalogen; null, wenn es das nicht mehr gibt.</summary>
    private static object? FromCatalog(string key, Dictionary<string, object> fresh)
    {
        string id = key[(key.IndexOf(':') + 1)..];
        return key[..(key.Length - id.Length)] switch
        {
            "gut:" => GoodsCatalog.Default.GetValueOrDefault(id),
            "saatgut:" => fresh.TryGetValue("pflanze:" + id, out var p) ? GoodsCatalog.SeedOf((PlantSpecies)p) : null,
            "material:" => MaterialCatalog.Get(id),
            "rezept:" => RecipeCatalog.Get(id),
            _ => fresh.GetValueOrDefault(key),
        };
    }

    /// <summary>Feldliste und Behandlung eines Typs.</summary>
    private sealed class Layout
    {
        private static readonly Dictionary<Type, Layout> Cache = new();
        public readonly FieldInfo[] Fields;
        /// <summary>Wörterbücher und Mengen werden Eintrag für Eintrag gespeichert: Die Ablage hängt an Hashwerten, die bei Texten je Programmstart anders sind.</summary>
        public readonly Entries? Entries;

        private Layout(Type t)
        {
            Entries = Entries.For(t);
            var fields = new List<FieldInfo>();
            if (Entries == null && !t.IsArray && t != typeof(string))
            {
                if (typeof(Delegate).IsAssignableFrom(t)) throw new NotSupportedException($"{t} kann nicht gespeichert werden; Feld mit [NotInSnapshot] kennzeichnen.");
                if (t.Namespace?.StartsWith("System", StringComparison.Ordinal) == true && !t.IsValueType && !IsPlainCollection(t))
                    throw new NotSupportedException($"{t} ist im Schnappschuss nicht vorgesehen.");
                for (var b = t; b != null && b != typeof(object) && b != typeof(ValueType); b = b.BaseType)
                    fields.AddRange(b.GetFields(Declared).Where(f => !f.IsDefined(typeof(NotInSnapshotAttribute))).OrderBy(f => f.Name, StringComparer.Ordinal));
            }
            Fields = fields.ToArray();
        }

        /// <summary>Name eines Felds in der Datei; mit der Klasse, denn eine Basisklasse darf ein gleichnamiges Feld haben.</summary>
        public static string KeyOf(FieldInfo f) => f.DeclaringType!.Name + "." + f.Name;

        private static bool IsPlainCollection(Type t) => t.IsGenericType && t.GetGenericTypeDefinition() is var g &&
            (g == typeof(List<>) || g == typeof(Queue<>) || g == typeof(LinkedList<>) || g == typeof(LinkedListNode<>));

        public static Layout Of(Type t)
        {
            lock (Cache)
            {
                if (!Cache.TryGetValue(t, out var l)) Cache[t] = l = new Layout(t);
                return l;
            }
        }
    }

    /// <summary>Sammlungen, die über ihre Einträge gespeichert werden.</summary>
    private abstract class Entries
    {
        public abstract Type[] Parts { get; }
        public abstract List<object?[]> Read(object collection);
        public abstract void Clear(object collection);
        public abstract void Add(object collection, object?[] entry);
        /// <summary>Vergleicht die Sammlung Schlüssel nach Verweis?</summary>
        public virtual bool ByReference(object collection) => false;
        public virtual object Create(bool byReference) => throw new NotSupportedException();

        public static Entries? For(Type t)
        {
            if (!t.IsGenericType) return null;
            var g = t.GetGenericTypeDefinition();
            var kind = g == typeof(Dictionary<,>) ? typeof(OfDictionary<,>) : g == typeof(SortedDictionary<,>) ? typeof(OfSorted<,>)
                : g == typeof(HashSet<>) ? typeof(OfSet<>) : g == typeof(PriorityQueue<,>) ? typeof(OfPriority<,>) : null;
            return kind == null ? null : (Entries)Activator.CreateInstance(kind.MakeGenericType(t.GetGenericArguments()))!;
        }

        private static IEqualityComparer<T>? Comparer<T>(bool byReference) => byReference ? (IEqualityComparer<T>)(object)ReferenceEqualityComparer.Instance : null;

        private sealed class OfDictionary<TKey, TValue> : Entries where TKey : notnull
        {
            public override Type[] Parts => new[] { typeof(TKey), typeof(TValue) };
            public override List<object?[]> Read(object c) => ((Dictionary<TKey, TValue>)c).Select(p => new object?[] { p.Key, p.Value }).ToList();
            public override void Clear(object c) => ((Dictionary<TKey, TValue>)c).Clear();
            public override void Add(object c, object?[] e) => ((Dictionary<TKey, TValue>)c).Add((TKey)e[0]!, (TValue)e[1]!);
            public override bool ByReference(object c) => ((Dictionary<TKey, TValue>)c).Comparer is ReferenceEqualityComparer;
            public override object Create(bool byReference) => new Dictionary<TKey, TValue>(Comparer<TKey>(byReference));
        }

        private sealed class OfSorted<TKey, TValue> : Entries where TKey : notnull
        {
            public override Type[] Parts => new[] { typeof(TKey), typeof(TValue) };
            public override List<object?[]> Read(object c) => ((SortedDictionary<TKey, TValue>)c).Select(p => new object?[] { p.Key, p.Value }).ToList();
            public override void Clear(object c) => ((SortedDictionary<TKey, TValue>)c).Clear();
            public override void Add(object c, object?[] e) => ((SortedDictionary<TKey, TValue>)c).Add((TKey)e[0]!, (TValue)e[1]!);
            public override object Create(bool byReference) => new SortedDictionary<TKey, TValue>();
        }

        private sealed class OfSet<T> : Entries
        {
            public override Type[] Parts => new[] { typeof(T) };
            public override List<object?[]> Read(object c) => ((HashSet<T>)c).Select(x => new object?[] { x }).ToList();
            public override void Clear(object c) => ((HashSet<T>)c).Clear();
            public override void Add(object c, object?[] e) => ((HashSet<T>)c).Add((T)e[0]!);
            public override bool ByReference(object c) => ((HashSet<T>)c).Comparer is ReferenceEqualityComparer;
            public override object Create(bool byReference) => new HashSet<T>(Comparer<T>(byReference));
        }

        private sealed class OfPriority<T, TPriority> : Entries
        {
            public override Type[] Parts => new[] { typeof(T), typeof(TPriority) };
            public override List<object?[]> Read(object c) => ((PriorityQueue<T, TPriority>)c).UnorderedItems.Select(x => new object?[] { x.Element, x.Priority }).ToList();
            public override void Clear(object c) => ((PriorityQueue<T, TPriority>)c).Clear();
            public override void Add(object c, object?[] e) => ((PriorityQueue<T, TPriority>)c).Enqueue((T)e[0]!, (TPriority)e[1]!);
            public override object Create(bool byReference) => new PriorityQueue<T, TPriority>();
        }
    }

    /// <summary>Feldinhalt als Bytes, falls die Elemente einfache Zahlen sind; sonst leer mit <c>false</c>.</summary>
    private static class Raw
    {
        private delegate Span<byte> View(Array a);
        private static readonly Dictionary<Type, View?> Views = new();

        public static bool TryView(Array a, out Span<byte> bytes)
        {
            View? view;
            var element = a.GetType().GetElementType()!;
            lock (Views)
                if (!Views.TryGetValue(element, out view))
                    Views[element] = view = element.IsPrimitive
                        ? typeof(Raw).GetMethod(nameof(ViewFor), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(element).Invoke(null, null) as View
                        : null;
            bytes = view == null ? default : view(a);
            return view != null;
        }

        private static View ViewFor<T>() where T : struct => a => MemoryMarshal.AsBytes(((T[])a).AsSpan());
    }

    // Beide Seiten gehen die Objekte in derselben Reihenfolge durch: Ein Objekt bekommt beim ersten Verweis seine Nummer,
    // sein Inhalt folgt später aus der Warteschlange. So gibt es keine tiefe Rekursion und Kreise sind kein Problem.

    private sealed class Writer(BinaryWriter w)
    {
        private readonly Dictionary<object, int> _ids = new(ReferenceEqualityComparer.Instance);
        /// <summary>Texte zählen nach Inhalt: Ob zwei gleiche Texte dasselbe Objekt sind, ist Zufall.</summary>
        private readonly Dictionary<string, int> _texts = new(StringComparer.Ordinal);
        private readonly Dictionary<Type, int> _types = new();
        private readonly Queue<object> _open = new();
        public readonly Dictionary<string, object> Catalog = new();

        public void Run(object root)
        {
            Reference(root);
            while (_open.TryDequeue(out var o)) Content(o);
        }

        private void WriteType(Type t)
        {
            if (_types.TryGetValue(t, out int id)) { w.Write(id); return; }
            w.Write(_types.Count);
            _types.Add(t, _types.Count);
            w.Write(t.AssemblyQualifiedName!);
            WriteShape(t);
        }

        /// <summary>Aufbau eines Typs, so genau, dass ihn auch ein Programm überlesen kann, das ihn nicht mehr kennt.</summary>
        private void WriteShape(Type t)
        {
            void Member(Type m) { w.Write(m.IsValueType); if (m.IsValueType) WriteType(m); } // Verweise nennen ihren Typ selbst
            if (t == typeof(string)) { w.Write((byte)Shape.Text); return; }
            if (t.IsEnum)
            {
                w.Write((byte)Shape.Enum);
                var names = Enum.GetNames(t);
                w.Write(names.Length);
                foreach (string n in names) { w.Write(n); w.Write(Convert.ToInt64(Enum.Parse(t, n), CultureInfo.InvariantCulture)); }
                return;
            }
            if (t.IsPrimitive) { w.Write((byte)Shape.Number); w.Write((byte)Type.GetTypeCode(t)); return; }
            if (Nullable.GetUnderlyingType(t) is { } inner) { w.Write((byte)Shape.Nullable); WriteType(inner); return; }
            if (t.IsArray) { w.Write((byte)Shape.Array); Member(t.GetElementType()!); return; }
            var layout = Layout.Of(t);
            if (layout.Entries is { } entries)
            {
                w.Write((byte)Shape.Entries);
                w.Write(entries.Parts.Length);
                foreach (var p in entries.Parts) Member(p);
                return;
            }
            w.Write((byte)Shape.Fields);
            w.Write(layout.Fields.Length);
            foreach (var f in layout.Fields) { w.Write(Layout.KeyOf(f)); Member(f.FieldType); }
        }

        private void Reference(object? o)
        {
            if (o == null) { w.Write((byte)Kind.Null); return; }
            if (o is string text ? _texts.TryGetValue(text, out int id) : _ids.TryGetValue(o, out id)) { w.Write((byte)Kind.Known); w.Write(id); return; }
            if (CatalogKey(o) is { } key)
            {
                if (!Catalog.TryAdd(key, o) && !ReferenceEquals(Catalog[key], o)) throw new InvalidOperationException($"Zwei verschiedene Arten mit dem Schlüssel {key}.");
                w.Write((byte)Kind.Catalog);
                w.Write(key);
                return;
            }
            int next = _ids.Count + _texts.Count;
            if (o is string t) _texts.Add(t, next); else _ids.Add(o, next);
            w.Write((byte)Kind.New);
            WriteType(o.GetType());
            if (o is string s) { w.Write(s); return; }
            if (o is Array a)
            {
                if (a.Rank != 1) throw new NotSupportedException($"{o.GetType()}: mehrdimensionale Felder.");
                w.Write(a.Length);
            }
            else if (Layout.Of(o.GetType()).Entries is { } entries) w.Write(entries.ByReference(o));
            _open.Enqueue(o);
        }

        private void Content(object o)
        {
            if (o is Array a)
            {
                if (Raw.TryView(a, out var bytes)) { w.Write(bytes); return; }
                var element = a.GetType().GetElementType()!;
                foreach (var e in a) Value(element, e);
                return;
            }
            var layout = Layout.Of(o.GetType());
            if (layout.Entries is { } entries)
            {
                var list = entries.Read(o);
                w.Write(list.Count);
                foreach (var e in list)
                    for (int i = 0; i < e.Length; i++) Value(entries.Parts[i], e[i]);
                return;
            }
            foreach (var f in layout.Fields) Value(f.FieldType, f.GetValue(o));
        }

        private void Value(Type t, object? v)
        {
            if (!t.IsValueType) { Reference(v); return; }
            if (Nullable.GetUnderlyingType(t) is { } inner)
            {
                w.Write(v != null);
                if (v != null) Value(inner, v);
                return;
            }
            if (t.IsEnum) { w.Write(Convert.ToInt64(v, CultureInfo.InvariantCulture)); return; }
            switch (v)
            {
                case bool x: w.Write(x); return;
                case byte x: w.Write(x); return;
                case sbyte x: w.Write(x); return;
                case short x: w.Write(x); return;
                case ushort x: w.Write(x); return;
                case int x: w.Write(x); return;
                case uint x: w.Write(x); return;
                case long x: w.Write(x); return;
                case ulong x: w.Write(x); return;
                case float x: w.Write(x); return;
                case double x: w.Write(x); return;
                case char x: w.Write((ushort)x); return;
            }
            if (t.IsPrimitive || t.IsPointer) throw new NotSupportedException($"{t} ist im Schnappschuss nicht vorgesehen.");
            foreach (var f in Layout.Of(t).Fields) Value(f.FieldType, f.GetValue(v));
        }
    }

    /// <summary>Ein Typ, wie er in der Datei steht. <see cref="Type"/> ist null, wenn es ihn im Programm nicht mehr gibt.</summary>
    private sealed class FileType
    {
        public required string Name;
        public Type? Type;
        public Shape Shape;
        public TypeCode Code;
        /// <summary>Nullable: der innere Typ; Feld: Elementtyp, null bei Verweisen.</summary>
        public FileType? Inner;
        /// <summary>Sammlung: Typen von Schlüssel und Wert, null bei Verweisen.</summary>
        public FileType?[] Parts = Array.Empty<FileType?>();
        public Dictionary<long, string> Names = new();
        public (FileType? Value, FieldInfo? Target)[] Fields = Array.Empty<(FileType?, FieldInfo?)>();
        /// <summary>Felder, die es im Programm gibt, aber nicht in der Datei.</summary>
        public FieldInfo[] Missing = Array.Empty<FieldInfo>();
        public override string ToString() => Name.Split(',')[0];
    }

    /// <summary>Platzhalter für ein Objekt, dessen Typ es nicht mehr gibt.</summary>
    private sealed record Gone(FileType Type);

    private sealed class Reader(BinaryReader r, Dictionary<string, object> catalog, bool strict)
    {
        private readonly List<object> _objects = new();
        private readonly HashSet<object> _reused = new(ReferenceEqualityComparer.Instance);
        private readonly List<FileType> _types = new();
        private readonly Queue<(object Object, FileType Type, int Length)> _open = new();
        private readonly Dictionary<Type, object> _systems = new();
        private World _world = null!;

        public void Run(Simulation root)
        {
            var before = root.Systems.ToList();
            foreach (var s in before) _systems.TryAdd(s.GetType(), s);
            _world = root.World;
            if (!ReferenceEquals(Reference(root), root)) throw new SnapshotMismatchException("Andere Bauart.");
            while (_open.TryDequeue(out var o)) Content(o.Object, o.Type, o.Length);
            // Systeme, die es beim Speichern noch nicht gab, laufen ab jetzt mit, hinter demselben Vorgänger
            for (int i = 0; i < before.Count; i++)
            {
                if (root.Systems.Any(s => s.GetType() == before[i].GetType())) continue;
                if (strict) throw new SnapshotMismatchException($"{before[i].GetType().Name} fehlt.");
                var next = before.Skip(i + 1).Select(b => root.Systems.FirstOrDefault(s => s.GetType() == b.GetType())).FirstOrDefault(s => s != null);
                if (next == null) root.Add(before[i]); else root.InsertBefore(next, before[i]);
            }
        }

        private FileType ReadType()
        {
            int id = r.ReadInt32();
            if (id < _types.Count) return _types[id];
            string name = r.ReadString();
            // Das Spiel lädt den Simulationskern in einen eigenen Ladekontext; ihn deshalb nicht über den Namen suchen
            var own = typeof(WorldSnapshot).Assembly;
            var type = Type.GetType(name, a => a.Name == own.GetName().Name ? own : Assembly.Load(a.Name!), null);
            var t = new FileType { Name = name, Type = type };
            if (type == null) Changed($"Unbekannter Typ {t}.");
            _types.Add(t);
            FileType? Member() => r.ReadBoolean() ? ReadType() : null;
            t.Shape = (Shape)r.ReadByte();
            switch (t.Shape)
            {
                case Shape.Number: t.Code = (TypeCode)r.ReadByte(); break;
                case Shape.Enum:
                    for (int n = r.ReadInt32(); n > 0; n--) { string value = r.ReadString(); t.Names.TryAdd(r.ReadInt64(), value); }
                    if (strict && type != null && !t.Names.All(p => Enum.TryParse(type, p.Value, out var now) && Convert.ToInt64(now, CultureInfo.InvariantCulture) == p.Key)) Changed($"{t} hat andere Werte.");
                    break;
                case Shape.Nullable: t.Inner = ReadType(); break;
                case Shape.Array: t.Inner = Member(); break;
                case Shape.Entries:
                    t.Parts = new FileType?[r.ReadInt32()];
                    for (int i = 0; i < t.Parts.Length; i++) t.Parts[i] = Member();
                    break;
                case Shape.Fields:
                    var open = type == null ? new Dictionary<string, FieldInfo>() : Layout.Of(type).Fields.ToDictionary(Layout.KeyOf);
                    t.Fields = new (FileType?, FieldInfo?)[r.ReadInt32()];
                    for (int i = 0; i < t.Fields.Length; i++)
                    {
                        string key = r.ReadString();
                        var value = Member();
                        // Ein Feld mit anderem Werttyp gilt als neu
                        var target = open.TryGetValue(key, out var f) && (value == null ? !f.FieldType.IsValueType : value.Type == f.FieldType) ? f : null;
                        if (target != null) open.Remove(key); else if (type != null) Changed($"{t}.{key} ist entfallen.");
                        t.Fields[i] = (value, target);
                    }
                    t.Missing = open.Values.ToArray();
                    if (t.Missing.Length > 0) Changed($"{t}: {t.Missing[0].Name} ist neu.");
                    break;
            }
            return t;
        }

        private void Changed(string what) { if (strict) throw new SnapshotMismatchException(what); }

        /// <summary><paramref name="existing"/>: was in der frischen Welt an dieser Stelle steht; passt der Typ, wird es weiterverwendet.</summary>
        private object? Reference(object? existing)
        {
            var kind = (Kind)r.ReadByte();
            switch (kind)
            {
                case Kind.Null: return null;
                case Kind.Known: return _objects[r.ReadInt32()];
                case Kind.Catalog:
                    string key = r.ReadString();
                    return FromCatalog(key, catalog) ?? throw new SnapshotMismatchException($"{key} gibt es nicht mehr.");
            }
            var ft = ReadType();
            if (ft.Shape == Shape.Text) { var s = r.ReadString(); _objects.Add(s); return s; }
            var t = ft.Type;
            int length = ft.Shape == Shape.Array ? r.ReadInt32() : 0;
            bool byReference = ft.Shape == Shape.Entries && r.ReadBoolean();
            object o;
            if (t == null) o = new Gone(ft);
            else
            {
                // Vorhandenes nur einmal vergeben, sonst fielen zwei gespeicherte Objekte auf eines zusammen
                bool Fits(object? x) => x != null && x.GetType() == t && !_reused.Contains(x);
                if (!Fits(existing) && _systems.TryGetValue(t, out var system)) existing = system; // Systeme können in der Liste verrutscht sein
                bool fits = Fits(existing);
                if (t.IsArray) o = fits && ((Array)existing!).Length == length ? existing! : Array.CreateInstance(t.GetElementType()!, length);
                else if (Layout.Of(t).Entries is { } entries) o = fits && entries.ByReference(existing!) == byReference ? existing! : entries.Create(byReference);
                else o = fits ? existing! : ft.Missing.Length == 0 ? RuntimeHelpers.GetUninitializedObject(t) : Newborn(ft);
            }
            _reused.Add(o);
            _objects.Add(o);
            _open.Enqueue((o, ft, length));
            return o;
        }

        /// <summary>
        /// Ein Objekt, dessen Typ seit dem Speichern Felder dazubekommen hat: Es muss durch seinen Konstruktor, damit die neuen
        /// Felder ihre Anfangswerte haben. Alles andere überschreibt danach die Datei.
        /// </summary>
        private object Newborn(FileType ft)
        {
            foreach (var c in ft.Type!.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).OrderBy(c => c.GetParameters().Length))
            {
                var parameters = c.GetParameters();
                if (parameters.Length == 1 && parameters[0].ParameterType == ft.Type) continue; // Kopie eines Records
                try
                {
                    return c.Invoke(parameters.Select(p => p.ParameterType is var pt && pt == typeof(string) ? "" : pt == typeof(World) ? _world
                        : pt.IsValueType ? Activator.CreateInstance(pt) : pt.IsArray ? Array.CreateInstance(pt.GetElementType()!, 0)
                        : catalog.Values.FirstOrDefault(pt.IsInstanceOfType)).ToArray());
                }
                catch (Exception e) when (e is TargetInvocationException or MissingMethodException or MemberAccessException) { }
            }
            if (ft.Type.IsDefined(typeof(CompilerGeneratedAttribute))) return RuntimeHelpers.GetUninitializedObject(ft.Type);
            throw new SnapshotMismatchException($"{ft}: Für das neue Feld {ft.Missing[0].Name} gibt es keinen Anfangswert.");
        }

        private void Content(object o, FileType ft, int length)
        {
            var known = o is Gone ? null : o;
            switch (ft.Shape)
            {
                case Shape.Array:
                    var a = known as Array;
                    if (ft.Inner is { Shape: Shape.Number } number)
                    {
                        if (a != null && Raw.TryView(a, out var bytes)) r.BaseStream.ReadExactly(bytes);
                        else for (int i = 0; i < length; i++) Number(number.Code);
                        return;
                    }
                    var element = a?.GetType().GetElementType();
                    for (int i = 0; i < length; i++)
                    {
                        var v = Value(ft.Inner, a?.GetValue(i));
                        a?.SetValue(Checked(v, element!, ft), i);
                    }
                    return;
                case Shape.Entries:
                    var entries = known == null ? null : Layout.Of(known.GetType()).Entries!;
                    entries?.Clear(o);
                    for (int n = r.ReadInt32(); n > 0; n--)
                    {
                        var e = new object?[ft.Parts.Length];
                        for (int i = 0; i < e.Length; i++) { e[i] = Value(ft.Parts[i], null); if (entries != null) Checked(e[i], entries.Parts[i], ft); }
                        entries?.Add(o, e);
                    }
                    return;
                default:
                    FieldsOf(known, ft);
                    return;
            }
        }

        private void FieldsOf(object? o, FileType ft)
        {
            foreach (var (value, target) in ft.Fields)
            {
                var v = Value(value, o == null || target == null || target.FieldType.IsPrimitive ? null : target.GetValue(o));
                if (o != null && target != null) target.SetValue(o, Checked(v, target.FieldType, ft));
            }
        }

        private static object? Checked(object? v, Type wanted, FileType at) => v switch
        {
            null => null,
            Gone g => throw new SnapshotMismatchException($"{g.Type} gibt es nicht mehr (in {at})."),
            _ => wanted.IsInstanceOfType(v) ? v : throw new SnapshotMismatchException($"{at}: {v.GetType().Name} statt {wanted.Name}."),
        };

        /// <param name="ft">Werttyp in der Datei, null bei einem Verweis.</param>
        private object? Value(FileType? ft, object? existing)
        {
            if (ft == null) return Reference(existing);
            switch (ft.Shape)
            {
                case Shape.Nullable: return r.ReadBoolean() ? Value(ft.Inner, existing) : null;
                case Shape.Number: return Number(ft.Code);
                case Shape.Enum:
                    long raw = r.ReadInt64();
                    if (ft.Type == null) return null;
                    if (!ft.Names.TryGetValue(raw, out string? name)) return Enum.ToObject(ft.Type, raw); // verknüpfte Schalter
                    return Enum.TryParse(ft.Type, name, out var now) ? now : throw new SnapshotMismatchException($"{ft}.{name} gibt es nicht mehr.");
            }
            object? v = ft.Type == null ? null : existing ?? RuntimeHelpers.GetUninitializedObject(ft.Type);
            FieldsOf(v, ft);
            return v;
        }

        private object Number(TypeCode code) => code switch
        {
            TypeCode.Boolean => r.ReadBoolean(),
            TypeCode.Byte => r.ReadByte(),
            TypeCode.SByte => r.ReadSByte(),
            TypeCode.Int16 => r.ReadInt16(),
            TypeCode.UInt16 => r.ReadUInt16(),
            TypeCode.Int32 => r.ReadInt32(),
            TypeCode.UInt32 => r.ReadUInt32(),
            TypeCode.Int64 => r.ReadInt64(),
            TypeCode.UInt64 => r.ReadUInt64(),
            TypeCode.Single => r.ReadSingle(),
            TypeCode.Double => r.ReadDouble(),
            TypeCode.Char => (char)r.ReadUInt16(),
            _ => throw new SnapshotMismatchException($"Zahlentyp {code}."),
        };
    }
}
