using System;
using System.Diagnostics;
using System.Threading;

class Program
{
    const int LiczbaWatkow = 16;
    const int CzasPauzyMs = 5000;

    static readonly object pauzaLock = new object();
    static volatile bool pauza;
    static bool pauzaBezVolatile;

    static void Main()
    {
        Console.WriteLine("16 watkow, pauza 5 s:\n");

        Testuj("A (while pauza) ", () => { while (pauza) { } });
        Testuj("B (Sleep(1))    ", () => { while (pauza) Thread.Sleep(1); });
        Testuj("C (Monitor.Wait)", () => { lock (pauzaLock) while (pauza) Monitor.Wait(pauzaLock); });

        bool widzialBezVolatile = TestBezVolatile();
        bool bladIf = TestIfZamiastWhile();

        Console.WriteLine("\n=== ODPOWIEDZI NA PYTANIA ===");
        Console.WriteLine("\n1. Wersja A bez volatile w Release (czy watek zobaczyl wznowienie: " + (widzialBezVolatile ? "TAK" : "NIE") + "):");
        Console.WriteLine("Bez volatile kompilator JIT w Release wyciaga odczyt flagi przed petle do rejestru CPU (hoisting). Watek sprawdza w kolko stara kopie w rejestrze zamiast pamieci i nie widzi wznowienia.");
        Console.WriteLine("\n2. Wersja C z if zamiast while (czy watek wyszedl mimo aktywnej pauzy: " + (bladIf ? "TAK" : "NIE") + "):");
        Console.WriteLine("Gdy Monitor.Wait jest w if zamiast while, watek po obudzeniu nie sprawdza ponownie warunku pauzy. Przy falszywym wybudzeniu lub sygnale mimo aktywnej pauzy zacznie prace za wczesnie.");
    }

    static void Testuj(string nazwa, Action czekaj)
    {
        pauza = false;
        int wstrzymane = 0;
        double[] opoznienia = new double[LiczbaWatkow];
        Stopwatch reakcja = new Stopwatch();
        Thread[] watki = new Thread[LiczbaWatkow];

        for (int i = 0; i < LiczbaWatkow; i++)
        {
            int id = i;
            watki[i] = new Thread(() =>
            {
                while (!pauza) { }
                Interlocked.Increment(ref wstrzymane);
                czekaj();
                opoznienia[id] = reakcja.Elapsed.TotalMilliseconds;
            });
            watki[i].Start();
        }

        Thread.Sleep(50);
        lock (pauzaLock)
            pauza = true;

        while (Volatile.Read(ref wstrzymane) < LiczbaWatkow)
            Thread.Sleep(1);
        Thread.Sleep(100);

        Process proc = Process.GetCurrentProcess();
        TimeSpan cpuStart = proc.TotalProcessorTime;
        Thread.Sleep(CzasPauzyMs);
        double cpuMs = (proc.TotalProcessorTime - cpuStart).TotalMilliseconds;

        reakcja.Restart();
        lock (pauzaLock)
        {
            pauza = false;
            Monitor.PulseAll(pauzaLock);
        }

        foreach (Thread w in watki)
            w.Join();

        double suma = 0, max = 0;
        foreach (double d in opoznienia)
        {
            suma += d;
            if (d > max) max = d;
        }

        Console.WriteLine($"{nazwa} | CPU: {cpuMs,8:F1} ms | opoznienie sr: {suma / LiczbaWatkow,6:F3} ms | maks: {max,6:F3} ms");
    }

    static bool TestBezVolatile()
    {
        pauzaBezVolatile = true;
        Thread w = new Thread(() => { while (pauzaBezVolatile) { } });
        w.IsBackground = true;
        w.Start();

        Thread.Sleep(100);
        pauzaBezVolatile = false;
        bool zakonczyl = w.Join(1000);

        Console.WriteLine("\nTest A bez volatile w Release - watek zakonczyl sie: " + (zakonczyl ? "TAK" : "NIE (zawieszony)"));
        return zakonczyl;
    }

    static bool TestIfZamiastWhile()
    {
        object blokada = new object();
        bool aktywnaPauza = true;
        bool blad = false;

        Thread w = new Thread(() =>
        {
            lock (blokada)
            {
                if (aktywnaPauza)
                    Monitor.Wait(blokada);
                if (aktywnaPauza)
                    blad = true;
            }
        });
        w.Start();

        Thread.Sleep(50);
        lock (blokada)
            Monitor.PulseAll(blokada);
        w.Join();

        Console.WriteLine("Test C z if zamiast while - watek wyszedl mimo pauzy: " + (blad ? "TAK (blad!)" : "NIE"));
        return blad;
    }
}
