using System;
using System.Diagnostics;
using System.Threading;

public sealed class ZegarSymulacji
{
    readonly object blokada = new object();
    double zakumulowanyMs;
    long ostatniTick = Stopwatch.GetTimestamp();
    double mnoznik = 1.0;
    bool zapauzowany;

    public long Teraz
    {
        get
        {
            lock (blokada)
            {
                Aktualizuj();
                return (long)zakumulowanyMs;
            }
        }
    }

    public double Mnoznik
    {
        get
        {
            lock (blokada)
                return mnoznik;
        }
        set
        {
            if (value < 0.5 || value > 2.0)
                throw new ArgumentOutOfRangeException(nameof(value));

            lock (blokada)
            {
                Aktualizuj();
                mnoznik = value;
            }
        }
    }

    public void Pauza()
    {
        lock (blokada)
        {
            if (zapauzowany)
                return;
            Aktualizuj();
            zapauzowany = true;
        }
    }

    public void Wznow()
    {
        lock (blokada)
        {
            if (!zapauzowany)
                return;
            ostatniTick = Stopwatch.GetTimestamp();
            zapauzowany = false;
        }
    }

    void Aktualizuj()
    {
        long teraz = Stopwatch.GetTimestamp();
        if (!zapauzowany)
        {
            double deltaMs = (teraz - ostatniTick) * 1000.0 / Stopwatch.Frequency;
            if (deltaMs > 0)
                zakumulowanyMs += deltaMs * mnoznik;
        }
        ostatniTick = teraz;
    }
}

class Program
{
    const int LiczbaWatkow = 8;
    const int CzasTestuMs = 10000;
    const int InterwalZmianMs = 300;

    static void Main()
    {
        ZegarSymulacji zegar = new ZegarSymulacji();
        bool dziala = true;
        long odczyty = 0;
        long skokiWstecz = 0;
        long przeskokiDoPrzodu = 0;
        Thread[] czytelnicy = new Thread[LiczbaWatkow];

        Console.WriteLine("Start testu ZegarSymulacji (8 watkow, 10 s, losowe zmiany co 300 ms)...");

        for (int i = 0; i < LiczbaWatkow; i++)
        {
            czytelnicy[i] = new Thread(() =>
            {
                long rPrzedPoprzedniego = Stopwatch.GetTimestamp();
                long poprzedni = zegar.Teraz;
                long lokalneOdczyty = 1;

                while (Volatile.Read(ref dziala))
                {
                    long rPrzedAktualnego = Stopwatch.GetTimestamp();
                    long aktualny = zegar.Teraz;
                    long rPoAktualnego = Stopwatch.GetTimestamp();
                    lokalneOdczyty++;

                    if (aktualny < poprzedni)
                        Interlocked.Increment(ref skokiWstecz);

                    double maksRealMs = (rPoAktualnego - rPrzedPoprzedniego) * 1000.0 / Stopwatch.Frequency;
                    if (aktualny - poprzedni > maksRealMs * 2.0 + 2.0)
                        Interlocked.Increment(ref przeskokiDoPrzodu);

                    rPrzedPoprzedniego = rPrzedAktualnego;
                    poprzedni = aktualny;
                }

                Interlocked.Add(ref odczyty, lokalneOdczyty);
            });
            czytelnicy[i].Start();
        }

        Stopwatch stoper = Stopwatch.StartNew();
        bool pauza = false;
        int zmianyMnoznika = 0;
        int przelaczeniaPauzy = 0;

        double[] mnozniki = { 0.5, 1.0, 1.5, 2.0 };

        Console.WriteLine("\nRealny (ms) | Teraz (ms) | Mnoznik | Stan");
        Console.WriteLine("------------+------------+---------+-------");

        while (stoper.ElapsedMilliseconds < CzasTestuMs)
        {
            Thread.Sleep(InterwalZmianMs);

            double nowyMnoznik = mnozniki[Random.Shared.Next(mnozniki.Length)];
            zegar.Mnoznik = nowyMnoznik;
            zmianyMnoznika++;

            if (Random.Shared.Next(2) == 0)
            {
                if (pauza)
                    zegar.Wznow();
                else
                    zegar.Pauza();
                pauza = !pauza;
                przelaczeniaPauzy++;
            }

            string stan = pauza ? "PAUZA" : "DZIALA";
            Console.WriteLine($"{stoper.ElapsedMilliseconds,11} | {zegar.Teraz,10} | {nowyMnoznik,7:F1} | {stan}");
        }

        if (pauza)
            zegar.Wznow();

        Volatile.Write(ref dziala, false);
        foreach (Thread watek in czytelnicy)
            watek.Join();

        stoper.Stop();

        Console.WriteLine("\n=== WYNIKI TESTU ===");
        Console.WriteLine("Czas rzeczywisty testu:    " + stoper.ElapsedMilliseconds + " ms");
        Console.WriteLine("Czas symulacji (Teraz):    " + zegar.Teraz + " ms");
        Console.WriteLine("Liczba odczytow:           " + odczyty);
        Console.WriteLine("Zmiany mnoznika:           " + zmianyMnoznika);
        Console.WriteLine("Przelaczenia pauzy:        " + przelaczeniaPauzy);
        Console.WriteLine("Skoki wstecz (naruszenia): " + skokiWstecz);
        Console.WriteLine("Przeskoki do przodu:       " + przeskokiDoPrzodu);

        Console.WriteLine("\n=== WNIOSKI ===");
        Console.WriteLine("ZegarSymulacji akumuluje czas odcinkami (zakumulowanyMs += delta * mnoznik) przed kazda zmiana mnoznika i przed pauza, a przy wznowieniu zeruje punkt odniesienia (ostatniTick = Stopwatch.GetTimestamp()). Dzieki temu zmiana mnoznika wplywa tylko na przyszly czas, pauza nie powoduje przeskoku po wznowieniu, a wspolny lock gwarantuje spojny i monotoniczny odczyt dla wszystkich watkow.");
    }
}
