using System.Collections;
using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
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
/// Schnappschuss einer Simulation vor der Ankunft, damit der Vorlauf nicht bei jedem Start gerechnet werden muss.
/// Geht über alle Felder, neue Felder und Systeme sind also von selbst dabei. Geladen wird in eine frisch angelegte
/// Simulation gleicher Bauart (<see cref="SimulationSetup.CreateStandard"/>): Vorhandene Objekte werden an Ort und Stelle
/// überschrieben, Arten und Kataloge kommen aus ihr. Kein Spielstand: Eine Datei gilt nur für den Programmstand, der sie
/// geschrieben hat.
/// </summary>
public static class WorldSnapshot
{
    private const string Magic = "KringelheimSchnappschuss1";
    private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private enum Kind : byte { Null, Known, New, Catalog }

    public static void Save(Simulation sim, Stream target)
    {
        if (sim.World.Village.HasArrived) throw new InvalidOperationException("Schnappschuss nur vor der Ankunft: Güter und Baumaterial stammen aus Katalogen und fehlen hier.");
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
        // Ein Probelauf des Schreibers sammelt die Arten der frischen Welt ein
        var collect = new Writer(new BinaryWriter(Stream.Null));
        collect.Run(fresh);
        new Reader(r, collect.Catalog).Run(fresh);
        if (r.ReadString() != Magic) throw new SnapshotMismatchException("Ende fehlt.");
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

    /// <summary>Unveränderliche Kataloge: Nur der Schlüssel wird gespeichert, das Objekt kommt aus der frischen Welt.</summary>
    private static string? CatalogKey(object o) => o switch
    {
        CreatureSpecies s => "tier:" + s.Id,
        PlantSpecies s => "pflanze:" + s.Id,
        FishSpecies s => "fisch:" + s.Id,
        VillagerData => "foermlinge",
        _ => null,
    };

    /// <summary>Feldliste und Behandlung eines Typs.</summary>
    private sealed class Layout
    {
        private static readonly Dictionary<Type, Layout> Cache = new();
        public readonly FieldInfo[] Fields;
        /// <summary>Beschreibung aller Felder; weicht sie beim Laden ab, stammt die Datei von einem anderen Programmstand.</summary>
        public readonly string Signature;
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
            Signature = string.Join(";", Fields.Select(f => f.Name + ":" + f.FieldType));
        }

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

    /// <summary>Feldinhalt als Bytes, falls die Elemente keine Verweise enthalten; sonst leer mit <c>false</c>.</summary>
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
                    Views[element] = view = element.IsValueType
                        ? typeof(Raw).GetMethod(nameof(ViewFor), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(element).Invoke(null, null) as View
                        : null;
            bytes = view == null ? default : view(a);
            return view != null;
        }

        private static View? ViewFor<T>() where T : struct => RuntimeHelpers.IsReferenceOrContainsReferences<T>() ? null : a => MemoryMarshal.AsBytes(((T[])a).AsSpan());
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
            w.Write(Layout.Of(t).Signature);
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

    private sealed class Reader(BinaryReader r, Dictionary<string, object> catalog)
    {
        private readonly List<object> _objects = new();
        private readonly HashSet<object> _reused = new(ReferenceEqualityComparer.Instance);
        private readonly List<Type> _types = new();
        private readonly Queue<object> _open = new();

        public void Run(object root)
        {
            if (!ReferenceEquals(Reference(root), root)) throw new SnapshotMismatchException("Andere Bauart.");
            while (_open.TryDequeue(out var o)) Content(o);
        }

        private Type ReadType()
        {
            int id = r.ReadInt32();
            if (id < _types.Count) return _types[id];
            string name = r.ReadString();
            // Das Spiel lädt den Simulationskern in einen eigenen Ladekontext; ihn deshalb nicht über den Namen suchen
            var own = typeof(WorldSnapshot).Assembly;
            var t = Type.GetType(name, a => a.Name == own.GetName().Name ? own : Assembly.Load(a.Name!), null)
                ?? throw new SnapshotMismatchException($"Unbekannter Typ {name}.");
            if (r.ReadString() != Layout.Of(t).Signature) throw new SnapshotMismatchException($"{t} hat andere Felder.");
            _types.Add(t);
            return t;
        }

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
                    return catalog.TryGetValue(key, out var c) ? c : throw new SnapshotMismatchException($"{key} fehlt.");
            }
            var t = ReadType();
            if (t == typeof(string)) { var s = r.ReadString(); _objects.Add(s); return s; }
            // Vorhandenes nur einmal vergeben, sonst fielen zwei gespeicherte Objekte auf eines zusammen
            bool fits = existing != null && existing.GetType() == t && !_reused.Contains(existing);
            object o;
            if (t.IsArray)
            {
                int n = r.ReadInt32();
                o = fits && ((Array)existing!).Length == n ? existing! : Array.CreateInstance(t.GetElementType()!, n);
            }
            else if (Layout.Of(t).Entries is { } entries)
            {
                bool byReference = r.ReadBoolean();
                o = fits && entries.ByReference(existing!) == byReference ? existing! : entries.Create(byReference);
            }
            else o = fits ? existing! : RuntimeHelpers.GetUninitializedObject(t);
            _reused.Add(o);
            _objects.Add(o);
            _open.Enqueue(o);
            return o;
        }

        private void Content(object o)
        {
            if (o is Array a)
            {
                if (Raw.TryView(a, out var bytes)) { r.BaseStream.ReadExactly(bytes); return; }
                var element = a.GetType().GetElementType()!;
                for (int i = 0; i < a.Length; i++) a.SetValue(Value(element, a.GetValue(i)), i);
                return;
            }
            var layout = Layout.Of(o.GetType());
            if (layout.Entries is { } entries)
            {
                entries.Clear(o);
                var parts = entries.Parts;
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    var e = new object?[parts.Length];
                    for (int i = 0; i < e.Length; i++) e[i] = Value(parts[i], null);
                    entries.Add(o, e);
                }
                return;
            }
            foreach (var f in layout.Fields) f.SetValue(o, Value(f.FieldType, f.FieldType.IsPrimitive ? null : f.GetValue(o)));
        }

        private object? Value(Type t, object? existing)
        {
            if (!t.IsValueType) return Reference(existing);
            if (Nullable.GetUnderlyingType(t) is { } inner) return r.ReadBoolean() ? Value(inner, existing) : null;
            if (t.IsEnum) return Enum.ToObject(t, r.ReadInt64());
            switch (Type.GetTypeCode(t))
            {
                case TypeCode.Boolean: return r.ReadBoolean();
                case TypeCode.Byte: return r.ReadByte();
                case TypeCode.SByte: return r.ReadSByte();
                case TypeCode.Int16: return r.ReadInt16();
                case TypeCode.UInt16: return r.ReadUInt16();
                case TypeCode.Int32: return r.ReadInt32();
                case TypeCode.UInt32: return r.ReadUInt32();
                case TypeCode.Int64: return r.ReadInt64();
                case TypeCode.UInt64: return r.ReadUInt64();
                case TypeCode.Single: return r.ReadSingle();
                case TypeCode.Double: return r.ReadDouble();
                case TypeCode.Char: return (char)r.ReadUInt16();
            }
            object v = existing ?? RuntimeHelpers.GetUninitializedObject(t);
            foreach (var f in Layout.Of(t).Fields) f.SetValue(v, Value(f.FieldType, f.GetValue(v)));
            return v;
        }
    }
}
