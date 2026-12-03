using System;
using System.Diagnostics;
using System.Threading;

class Program
{
    static readonly string[] Nazwy = { "N", "E", "S", "W" };
    static readonly int[] Drugi = { 3, 0, 1, 2 };

    static void Main()
    {
        DemonstracjaZakleszczenia();
        PoprawkaKolejnoscBlokad();
        PoprawkaTryEnter();

        Console.WriteLine("\n=== ODPOWIEDZI NA PYTANIA ===");
        Console.WriteLine("\n1. Ktory warunek Coffmana lamie globalna kolejnosc blokad?");
        Console.WriteLine("Lamie warunek cyklicznego oczekiwania. Skoro kazdy watek zajmuje zasoby w rosnacej kolejnosci numerow (N=0, E=1, S=2, W=3), w grafie oczekiwan nie moze powstac cykl. Pozostale trzy warunki to: wzajemne wykluczanie (zasob moze zajmowac tylko jeden watek), przetrzymywanie i oczekiwanie (watek trzyma jeden zasob i czeka na drugi) oraz brak wywlaszczania (zasobu nie mozna odebrac watkowi silowo - zwalnia go sam po zakonczeniu przejazdu).");
        Console.WriteLine("\n2. Jaki nowy problem moze pojawic sie przy Monitor.TryEnter z wycofaniem i jak go ograniczyc?");
        Console.WriteLine("Moze pojawic sie livelock: watki ciagle zajmuja pierwszy zasob, nie dostaja drugiego, wycofuja sie i probuja ponownie w tym samym rytmie bez postepu. Ogranicza sie go przez losowe opoznienie przed ponowna proba.");
    }

    static void DemonstracjaZakleszczenia()
    {
        Console.WriteLine("--- 1. ZAKLESZCZENIE I WATEK-STRAZNIK ---");

        object stanLock = new object();
        int[] trzyma = { -1, -1, -1, -1 };
        int[] czekaNa = { -1, -1, -1, -1 };
        int ukonczone = 0;
        long ostatniPostep = Stopwatch.GetTimestamp();

        UruchomAuta((id, a, b, zasoby) =>
        {
            lock (zasoby[a])
            {
                lock (stanLock) trzyma[id] = a;
                Thread.Sleep(50);
                lock (stanLock) czekaNa[id] = b;

                lock (zasoby[b])
                {
                    lock (stanLock)
                    {
                        czekaNa[id] = -1;
                        ukonczone++;
                        ostatniPostep = Stopwatch.GetTimestamp();
                    }
                }
            }
        }, wTle: true);

        Thread straznik = new Thread(() =>
        {
            while (true)
            {
                Thread.Sleep(100);
                lock (stanLock)
                {
                    if (ukonczone == 4)
                        return;

                    double brakPostepuMs = (Stopwatch.GetTimestamp() - ostatniPostep) * 1000.0 / Stopwatch.Frequency;
                    if (brakPostepuMs >= 2000)
                    {
                        Console.WriteLine("WYKRYTO ZAKLESZCZENIE (brak postepu przez 2 s):");
                        for (int i = 0; i < 4; i++)
                        {
                            string t = trzyma[i] >= 0 ? Nazwy[trzyma[i]] : "-";
                            string c = czekaNa[i] >= 0 ? Nazwy[czekaNa[i]] : "-";
                            Console.WriteLine("  Auto-" + Nazwy[i] + " trzyma: " + t + ", czeka na: " + c);
                        }
                        return;
                    }
                }
            }
        });
        straznik.Start();
        straznik.Join();
    }

    static void PoprawkaKolejnoscBlokad()
    {
        Console.WriteLine("\n--- 2. GLOBALNA KOLEJNOSC BLOKAD (N=0 < E=1 < S=2 < W=3) ---");

        long czasMs = UruchomAuta((id, a, b, zasoby) =>
        {
            int min = Math.Min(a, b);
            int max = Math.Max(a, b);

            lock (zasoby[min])
            {
                Thread.Sleep(50);
                lock (zasoby[max])
                    Console.WriteLine("  Auto-" + Nazwy[id] + " przejechalo: " + Nazwy[a] + " -> " + Nazwy[b] + " (kolejnosc blokad: " + Nazwy[min] + ", " + Nazwy[max] + ")");
            }
        });

        Console.WriteLine("Wszystkie auta przejechaly bez zakleszczenia w " + czasMs + " ms.");
    }

    static void PoprawkaTryEnter()
    {
        Console.WriteLine("\n--- 3. MONITOR.TRYENTER Z LIMITEM CZASU I WYCOFANIEM ---");

        int wycofania = 0;

        long czasMs = UruchomAuta((id, a, b, zasoby) =>
        {
            while (true)
            {
                lock (zasoby[a])
                {
                    Thread.Sleep(50);
                    bool maB = false;
                    try
                    {
                        Monitor.TryEnter(zasoby[b], 100, ref maB);
                        if (maB)
                        {
                            Console.WriteLine("  Auto-" + Nazwy[id] + " przejechalo: " + Nazwy[a] + " -> " + Nazwy[b]);
                            return;
                        }
                    }
                    finally
                    {
                        if (maB) Monitor.Exit(zasoby[b]);
                    }
                }

                Interlocked.Increment(ref wycofania);
                Thread.Sleep(Random.Shared.Next(10, 60));
            }
        });

        Console.WriteLine("Wszystkie auta przejechaly w " + czasMs + " ms (liczba wycofan: " + wycofania + ").");
    }

    static long UruchomAuta(Action<int, int, int, object[]> jazda, bool wTle = false)
    {
        object[] zasoby = new object[4];
        for (int i = 0; i < 4; i++)
            zasoby[i] = new object();

        Thread[] auta = new Thread[4];
        Stopwatch stoper = Stopwatch.StartNew();

        for (int i = 0; i < 4; i++)
        {
            int id = i;
            int a = id;
            int b = Drugi[id];
            auta[i] = new Thread(() => jazda(id, a, b, zasoby));
            auta[i].Name = "Auto-" + Nazwy[id];
            auta[i].IsBackground = wTle;
            auta[i].Start();
        }

        if (!wTle)
        {
            foreach (Thread auto in auta)
                auto.Join();
        }

        stoper.Stop();
        return stoper.ElapsedMilliseconds;
    }
}
