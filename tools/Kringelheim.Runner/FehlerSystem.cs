using Kringelheim.Sim.Core;

namespace Kringelheim.Runner;

/// <summary>
/// Löst absichtlich in einer parallelen Feldschleife einen Fehler aus (Runner-Modus <c>fehlerprobe</c>),
/// um die Fehlerbehandlung des Workerpools zu prüfen.
/// </summary>
internal sealed class FehlerSystem : ISimSystem
{
    public void Tick(World world)
    {
        int caller = Environment.CurrentManagedThreadId;
        FieldParallel.MaxThreads = Math.Max(2, FieldParallel.MaxThreads);
        FieldParallel.For(64 * 2048, (start, end) =>
        {
            if (Environment.CurrentManagedThreadId != caller)
                throw new InvalidOperationException("Absichtlicher Testfehler in einem parallelen Arbeitsbereich.");
            // Dem Helfer Zeit lassen, ein Stück zu übernehmen und zu werfen.
            Thread.Sleep(1);
        });
    }
}
