using System;
using System.Diagnostics;
using System.Threading;

class Program
{
    const int LiczbaSegmentow = 5;
    const int LiczbaWatkow = 10;
    const int CzasTestuMs = 5000;

    static void Main()
    {
        Console.WriteLine("Rondo: " + LiczbaSegmentow + " segmentow, " + LiczbaWatkow + " watkow, czas testu: " + (CzasTestuMs / 1000) + " s");
        Console.WriteLine("Kazdy samochod zajmuje od 1 do 4 kolejnych segmentow.\n");

        var wynikHierarchia = TestStrategii(true);
        var wynikTryEnter = TestStrategii(false);

        Console.WriteLine("\n=== POROWNANIE PRZEPUSTOWOSCI ===");
        Console.WriteLine("Strategia                  | Przejazdy | Przepustowosc (aut/s) | Wycofania");
        Console.WriteLine("---------------------------+-----------+-----------------------+----------");
        Console.WriteLine($"Globalna kolejnosc blokad  | {wynikHierarchia.przejazdy,9} | {wynikHierarchia.naSekunde,21:F1} | {wynikHierarchia.wycofania,9}");
        Console.WriteLine($"Monitor.TryEnter + backoff | {wynikTryEnter.przejazdy,9} | {wynikTryEnter.naSekunde,21:F1} | {wynikTryEnter.wycofania,9}");

        Console.WriteLine("\n=== UZASADNIENIE BRAKU ZAKLESZCZENIA ===");
        Console.WriteLine("\n1. Globalna kolejnosc blokad (hierarchia zasobow 0 < 1 < 2 < 3 < 4):");
        Console.WriteLine("Kazdy watek przed zajeciem blokad sortuje indeksy potrzebnych segmentow rosnaco (np. trasa [3, 4, 0] jest blokowana jako 0 -> 3 -> 4). Gdyby powstal cykl oczekiwan T1 -> T2 -> ... -> Tk -> T1, numery blokad musialyby spelniac r1 < r2 < ... < rk < r1, co jest sprzecznoscia. Zlamany zostaje warunek cyklicznego oczekiwania Coffmana.");
        Console.WriteLine("\n2. Monitor.TryEnter z limitem czasu i losowym wycofaniem:");
        Console.WriteLine("Watek nigdy nie czeka bezterminowo na kolejny segment trzymajac poprzednie - po przekroczeniu limitu czasu zwalnia wszystkie zajete dotad segmenty, odczekuje losowy czas (ograniczajac livelock) i probuje ponownie. Tym samym trwale zakleszczenie jest niemozliwe.");
    }

    static (int przejazdy, double naSekunde, int wycofania) TestStrategii(bool globalnaKolejnosc)
    {
        string nazwa = globalnaKolejnosc ? "Globalna kolejnosc blokad" : "Monitor.TryEnter + backoff";
        Console.WriteLine("--- Test: " + nazwa + " ---");

        object[] segmenty = new object[LiczbaSegmentow];
        for (int i = 0; i < LiczbaSegmentow; i++)
            segmenty[i] = new object();

        bool dziala = true;
        int przejazdy = 0;
        int wycofania = 0;
        Thread[] watki = new Thread[LiczbaWatkow];

        Stopwatch stoper = Stopwatch.StartNew();

        for (int i = 0; i < LiczbaWatkow; i++)
        {
            watki[i] = new Thread(() =>
            {
                while (Volatile.Read(ref dziala))
                {
                    int start = Random.Shared.Next(LiczbaSegmentow);
                    int ile = Random.Shared.Next(1, 5);
                    int[] trasa = new int[ile];
                    for (int k = 0; k < ile; k++)
                        trasa[k] = (start + k) % LiczbaSegmentow;

                    if (globalnaKolejnosc)
                    {
                        PrzejedzHierarchia(segmenty, trasa);
                        Interlocked.Increment(ref przejazdy);
                    }
                    else
                    {
                        if (PrzejedzTryEnter(segmenty, trasa, ref dziala, ref wycofania))
                            Interlocked.Increment(ref przejazdy);
                    }
                }
            });
            watki[i].Start();
        }

        Thread.Sleep(CzasTestuMs);
        Volatile.Write(ref dziala, false);

        foreach (Thread w in watki)
            w.Join();

        stoper.Stop();
        double naSekunde = przejazdy * 1000.0 / stoper.ElapsedMilliseconds;
        Console.WriteLine($"  Przejazdy: {przejazdy}, przepustowosc: {naSekunde:F1} aut/s, wycofania: {wycofania}");

        return (przejazdy, naSekunde, wycofania);
    }

    static void PrzejedzHierarchia(object[] segmenty, int[] trasa)
    {
        Array.Sort(trasa);
        bool[] zajete = new bool[trasa.Length];
        try
        {
            for (int i = 0; i < trasa.Length; i++)
                Monitor.Enter(segmenty[trasa[i]], ref zajete[i]);

            Thread.Sleep(5);
        }
        finally
        {
            for (int i = trasa.Length - 1; i >= 0; i--)
            {
                if (zajete[i])
                    Monitor.Exit(segmenty[trasa[i]]);
            }
        }
    }

    static bool PrzejedzTryEnter(object[] segmenty, int[] trasa, ref bool dziala, ref int wycofania)
    {
        while (Volatile.Read(ref dziala))
        {
            bool[] zajete = new bool[trasa.Length];
            bool udaloSie = true;
            try
            {
                for (int i = 0; i < trasa.Length; i++)
                {
                    Monitor.TryEnter(segmenty[trasa[i]], 5, ref zajete[i]);
                    if (!zajete[i])
                    {
                        udaloSie = false;
                        break;
                    }
                }

                if (udaloSie)
                {
                    Thread.Sleep(5);
                    return true;
                }
            }
            finally
            {
                for (int i = trasa.Length - 1; i >= 0; i--)
                {
                    if (zajete[i])
                        Monitor.Exit(segmenty[trasa[i]]);
                }
            }

            Interlocked.Increment(ref wycofania);
            Thread.Sleep(Random.Shared.Next(1, 6));
        }

        return false;
    }
}
