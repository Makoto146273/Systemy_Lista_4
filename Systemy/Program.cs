using System;
using System.Diagnostics;
using System.Threading;

class Program
{
    const int LiczbaWatkow = 16;
    const int CzasPauzyMs = 5000;

    static bool pauzaBezVolatile;

    static void Main()
    {
        Console.WriteLine("Liczba watkow: " + LiczbaWatkow + ", czas pauzy: " + (CzasPauzyMs / 1000) + " s\n");

        var wynikA = TestPauzy('A', "Aktywne czekanie: while (pauza) { }");
        var wynikB = TestPauzy('B', "Usypianie krotkie: while (pauza) Thread.Sleep(1)");
        var wynikC = TestPauzy('C', "Monitor.Wait + Monitor.PulseAll");

        Console.WriteLine("\n=== TABELA WYNIKOW (5 s pauzy) ===");
        Console.WriteLine("Wersja | CPU (ms)  | Srednie opozn. (ms) | Maks. opozn. (ms)");
        Console.WriteLine("-------+-----------+---------------------+------------------");
        Console.WriteLine($"  A    | {wynikA.cpuMs,9:F1} | {wynikA.srMs,19:F3} | {wynikA.maxMs,16:F3}");
        Console.WriteLine($"  B    | {wynikB.cpuMs,9:F1} | {wynikB.srMs,19:F3} | {wynikB.maxMs,16:F3}");
        Console.WriteLine($"  C    | {wynikC.cpuMs,9:F1} | {wynikC.srMs,19:F3} | {wynikC.maxMs,16:F3}");

        bool widzialBezVolatile = TestBezVolatile();
        bool bladIf = TestIfZamiastWhile();

        Console.WriteLine("\n=== ODPOWIEDZI NA PYTANIA ===");
        Console.WriteLine("\n1. Wersja A bez volatile w Release (czy watek zobaczyl wznowienie: " + (widzialBezVolatile ? "TAK" : "NIE") + "):");
        Console.WriteLine("Bez volatile / Volatile.Read kompilator JIT w trybie Release ma prawo zoptymalizowac pusta petle while (flaga) { } przez wyciagniecie odczytu flagi przed petle do rejestru CPU (hoisting). Watek sprawdza wtedy w kolko kopie w rejestrze zamiast pamieci i nigdy nie widzi zmiany wykonanej przez inny watek.");
        Console.WriteLine("\n2. Wersja C z if zamiast while (czy watek wyszedl mimo aktywnej pauzy: " + (bladIf ? "TAK" : "NIE") + "):");
        Console.WriteLine("Gdy Monitor.Wait stoi w if zamiast while, watek po obudzeniu nie sprawdza ponownie warunku pauzy. Przy falszywym wybudzeniu (spurious wakeup), sygnale z innego powodu lub ponownym wlaczeniu pauzy przed odzyskaniem blokady watek zacznie prace mimo ze pauza nadal trwa.");
    }

    static (double cpuMs, double srMs, double maxMs) TestPauzy(char tryb, string opis)
    {
        Console.WriteLine("--- Wersja " + tryb + ": " + opis + " ---");

        bool pauza = false;
        object pauzaLock = new object();
        int wstrzymane = 0;
        long[] czasyReakcji = new long[LiczbaWatkow];
        Thread[] watki = new Thread[LiczbaWatkow];

        for (int i = 0; i < LiczbaWatkow; i++)
        {
            int id = i;
            watki[i] = new Thread(() =>
            {
                int praca = 0;
                while (true)
                {
                    praca++;
                    bool czyPauza = tryb == 'C'
                        ? SprawdzPauzeLock(pauzaLock, ref pauza)
                        : Volatile.Read(ref pauza);

                    if (!czyPauza)
                        continue;

                    Interlocked.Increment(ref wstrzymane);

                    if (tryb == 'A')
                    {
                        while (Volatile.Read(ref pauza)) { }
                    }
                    else if (tryb == 'B')
                    {
                        while (Volatile.Read(ref pauza))
                            Thread.Sleep(1);
                    }
                    else
                    {
                        lock (pauzaLock)
                        {
                            while (pauza)
                                Monitor.Wait(pauzaLock);
                        }
                    }

                    czasyReakcji[id] = Stopwatch.GetTimestamp();
                    break;
                }
            });
            watki[i].Start();
        }

        Thread.Sleep(50);

        if (tryb == 'C')
        {
            lock (pauzaLock)
                pauza = true;
        }
        else
        {
            Volatile.Write(ref pauza, true);
        }

        while (Volatile.Read(ref wstrzymane) < LiczbaWatkow)
            Thread.Sleep(1);

        Thread.Sleep(100);

        Process proces = Process.GetCurrentProcess();
        TimeSpan cpuStart = proces.TotalProcessorTime;
        Thread.Sleep(CzasPauzyMs);
        TimeSpan cpuStop = proces.TotalProcessorTime;
        double cpuMs = (cpuStop - cpuStart).TotalMilliseconds;

        long czasWznowienia = Stopwatch.GetTimestamp();
        if (tryb == 'C')
        {
            lock (pauzaLock)
            {
                pauza = false;
                Monitor.PulseAll(pauzaLock);
            }
        }
        else
        {
            Volatile.Write(ref pauza, false);
        }

        foreach (Thread w in watki)
            w.Join();

        double sumaMs = 0;
        double maxMs = 0;
        for (int i = 0; i < LiczbaWatkow; i++)
        {
            double dt = Math.Max(0, (czasyReakcji[i] - czasWznowienia) * 1000.0 / Stopwatch.Frequency);
            sumaMs += dt;
            if (dt > maxMs)
                maxMs = dt;
        }
        double srMs = sumaMs / LiczbaWatkow;

        Console.WriteLine($"  CPU podczas pauzy: {cpuMs:F1} ms, opoznienie sr: {srMs:F3} ms, maks: {maxMs:F3} ms");
        return (cpuMs, srMs, maxMs);
    }

    static bool SprawdzPauzeLock(object pauzaLock, ref bool pauza)
    {
        lock (pauzaLock)
            return pauza;
    }

    static bool TestBezVolatile()
    {
        Console.WriteLine("\n--- Test: wersja A bez volatile w Release ---");
        pauzaBezVolatile = true;

        Thread watek = new Thread(PetlaBezVolatile);
        watek.IsBackground = true;
        watek.Start();

        Thread.Sleep(100);
        pauzaBezVolatile = false;

        bool zakonczyl = watek.Join(1000);
        Console.WriteLine("  Czy watek zakonczyl sie w ciagu 1 s po zmianie flagi: " + (zakonczyl ? "TAK" : "NIE (zawieszony)"));
        return zakonczyl;
    }

    static void PetlaBezVolatile()
    {
        while (pauzaBezVolatile) { }
    }

    static bool TestIfZamiastWhile()
    {
        Console.WriteLine("\n--- Test: Monitor.Wait w if zamiast while ---");
        object blokada = new object();
        bool pauza = true;
        bool wyszedlMimoPauzy = false;

        Thread watek = new Thread(() =>
        {
            lock (blokada)
            {
                if (pauza)
                    Monitor.Wait(blokada);

                if (pauza)
                    wyszedlMimoPauzy = true;
            }
        });
        watek.Start();

        Thread.Sleep(50);
        lock (blokada)
            Monitor.PulseAll(blokada);

        watek.Join();
        Console.WriteLine("  Po PulseAll przy pauza=true watek opuscil oczekiwanie mimo pauzy: " + (wyszedlMimoPauzy ? "TAK (blad!)" : "NIE"));
        return wyszedlMimoPauzy;
    }
}
