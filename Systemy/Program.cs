
using System;
using System.Text;
using System.Threading;

class Program
{
    const int liczbaOdcinkow = 20;
    const int liczbaAut = 10;

    // Zmien tryb, aby porownac oba algorytmy.
    enum Tryb
    {
        HandOverHand,
        BezHandOverHand
    }

    static Tryb tryb = Tryb.HandOverHand;

    static int[] droga = new int[liczbaOdcinkow];
    static object[] blokady = new object[liczbaOdcinkow];

    static bool[] wjechaly = new bool[liczbaAut];
    static bool[] zjechaly = new bool[liczbaAut];

    static object blokadaKonsoli = new object();
    static object blokadaWjazdu = new object();

    static ManualResetEventSlim stop = new ManualResetEventSlim(false);

    static volatile bool kontrolerDziala = true;

    static int kolejnyNumerWjazdu = 1;
    static int zakonczoneAuta = 0;
    static int naruszenia = 0;

    static string komunikat = "Oczekiwanie na samochody...";

    static void Main()
    {
        Console.CursorVisible = false;

        for (int i = 0; i < liczbaOdcinkow; i++)
            blokady[i] = new object();

        Console.WriteLine("ZADANIE 3 - RUCH SAMOCHODOW");
        Console.WriteLine("Tryb: " + tryb);
        Console.WriteLine();

        Console.WriteLine("1. Samochody przed wjazdem:");
        Console.WriteLine();

        Console.WriteLine("2. Droga:");
        Console.WriteLine();

        Console.WriteLine("3. Samochody po zjezdzie:");
        Console.WriteLine();

        Console.WriteLine("4. Ostatnie zdarzenie:");
        Console.WriteLine();

        Console.WriteLine();

        Renderuj();

        Thread kontroler = new Thread(KontrolujDroge);
        kontroler.Start();

        Thread[] watki = new Thread[liczbaAut];

        for (int i = 0; i < liczbaAut; i++)
        {
            int numerAuta = i + 1;

            watki[i] = new Thread(() => Przemieszczaj(numerAuta));
            watki[i].Name = "Auto-" + numerAuta.ToString("D2");
            watki[i].Start();

            Thread.Sleep(20);
        }

        foreach (Thread watek in watki)
            watek.Join();

        kontrolerDziala = false;
        kontroler.Join();

        if (stop.IsSet)
        {
            Console.SetCursorPosition(0, 13);
            Console.WriteLine("BLAD: Naruszono niezmiennik! Program zostal zatrzymany.");
            Console.WriteLine("Nacisnij dowolny klawisz, aby zakonczyc...");
            Console.ReadKey(true);
        }
        else
        {
            UstawKomunikat("Wszystkie samochody zakonczyly ruch.");
            Renderuj();

            Console.SetCursorPosition(0, 13);
            Console.WriteLine("Wszystkie samochody zakonczyly ruch.");
            Console.WriteLine("Liczba naruszen: " + naruszenia);
            Console.WriteLine("Nacisnij dowolny klawisz...");
            Console.ReadKey(true);
        }

        Console.CursorVisible = true;
    }

    static void Przemieszczaj(int numerAuta)
    {
        Random random = Random.Shared;
        int pozycja = -1;

        while (pozycja < liczbaOdcinkow - 1 && !stop.IsSet)
        {
            if (stop.Wait(random.Next(5, 31)))
                return;

            // Wjazd na droge w kolejnosci numerow samochodow.
            if (pozycja == -1)
            {
                bool wjechano = false;

                lock (blokadaWjazdu)
                {
                    if (numerAuta == kolejnyNumerWjazdu && !stop.IsSet)
                    {
                        bool blokada = false;

                        try
                        {
                            Monitor.Enter(blokady[0], ref blokada);

                            if (droga[0] == 0)
                            {
                                droga[0] = numerAuta;
                                pozycja = 0;
                                wjechano = true;
                            }
                        }
                        finally
                        {
                            if (blokada)
                                Monitor.Exit(blokady[0]);
                        }

                        if (wjechano)
                        {
                            lock (blokadaKonsoli)
                            {
                                wjechaly[numerAuta - 1] = true;
                                kolejnyNumerWjazdu++;
                            }
                        }
                    }
                }

                if (wjechano)
                {
                    UstawKomunikat("Auto-" + numerAuta.ToString("D2") +
                        " wjechalo na droge.");

                    Renderuj();
                }

                continue;
            }

            int zrodlo = pozycja;
            int cel = pozycja + 1;

            bool przesunieto = false;

            if (tryb == Tryb.HandOverHand)
            {
                // Najpierw blokujemy zrodlo, potem cel.
                bool blokadaZrodla = false;
                bool blokadaCelu = false;

                try
                {
                    Monitor.Enter(blokady[zrodlo], ref blokadaZrodla);
                    Monitor.Enter(blokady[cel], ref blokadaCelu);

                    if (droga[zrodlo] == numerAuta && droga[cel] == 0)
                    {
                        droga[cel] = numerAuta;
                        droga[zrodlo] = 0;

                        pozycja = cel;
                        przesunieto = true;
                    }
                }
                finally
                {
                    if (blokadaCelu)
                        Monitor.Exit(blokady[cel]);

                    if (blokadaZrodla)
                        Monitor.Exit(blokady[zrodlo]);
                }
            }
            else
            {
                // Najpierw zwalniamy aktualny odcinek.
                bool blokadaZrodla = false;

                try
                {
                    Monitor.Enter(blokady[zrodlo], ref blokadaZrodla);

                    if (droga[zrodlo] == numerAuta)
                        droga[zrodlo] = 0;
                }
                finally
                {
                    if (blokadaZrodla)
                        Monitor.Exit(blokady[zrodlo]);
                }

                // Okres bez blokady.
                if (stop.Wait(random.Next(5, 31)))
                    return;

                // Proba zajecia nastepnego odcinka.
                while (!przesunieto && !stop.IsSet)
                {
                    bool blokadaCelu = false;

                    try
                    {
                        Monitor.Enter(blokady[cel], ref blokadaCelu);

                        if (droga[cel] == 0)
                        {
                            droga[cel] = numerAuta;
                            pozycja = cel;
                            przesunieto = true;
                        }
                    }
                    finally
                    {
                        if (blokadaCelu)
                            Monitor.Exit(blokady[cel]);
                    }

                    if (!przesunieto && stop.Wait(random.Next(5, 31)))
                        return;
                }
            }

            if (przesunieto)
            {
                UstawKomunikat("Auto-" + numerAuta.ToString("D2") +
                    " wykonalo ruch na odcinek " + cel + ".");

                Renderuj();
            }
        }

        if (stop.IsSet)
            return;

        // Zjazd z drogi.
        bool blokadaKoncowa = false;

        try
        {
            Monitor.Enter(blokady[pozycja], ref blokadaKoncowa);

            if (droga[pozycja] == numerAuta)
                droga[pozycja] = 0;
        }
        finally
        {
            if (blokadaKoncowa)
                Monitor.Exit(blokady[pozycja]);
        }

        lock (blokadaKonsoli)
        {
            zjechaly[numerAuta - 1] = true;
        }

        Interlocked.Increment(ref zakonczoneAuta);

        UstawKomunikat("Auto-" + numerAuta.ToString("D2") +
            " zjechalo z drogi.");

        Renderuj();
    }

    static void KontrolujDroge()
    {
        while (kontrolerDziala && !stop.IsSet)
        {
            bool[] zajete = new bool[liczbaOdcinkow];
            bool naruszenie = false;

            try
            {
                // Odczyt wszystkich odcinkow w jednym momencie.
                for (int i = 0; i < liczbaOdcinkow; i++)
                    Monitor.Enter(blokady[i], ref zajete[i]);

                int poprzedniNumer = int.MaxValue;

                for (int i = 0; i < liczbaOdcinkow; i++)
                {
                    if (droga[i] != 0)
                    {
                        if (droga[i] >= poprzedniNumer)
                        {
                            naruszenie = true;
                            break;
                        }

                        poprzedniNumer = droga[i];
                    }
                }
            }
            finally
            {
                for (int i = liczbaOdcinkow - 1; i >= 0; i--)
                {
                    if (zajete[i])
                        Monitor.Exit(blokady[i]);
                }
            }

            if (naruszenie)
            {
                Interlocked.Increment(ref naruszenia);

                UstawKomunikat("BLAD: Wykryto wyprzedzanie!");

                stop.Set();
                Renderuj();
                return;
            }

            if (stop.Wait(10))
                return;
        }
    }

    static void UstawKomunikat(string tekst)
    {
        lock (blokadaKonsoli)
        {
            komunikat = tekst;
        }
    }

    static void Renderuj()
    {
        bool[] zajete = new bool[liczbaOdcinkow];
        int[] kopiaDrogi = new int[liczbaOdcinkow];
        bool[] kopiaWjazdu;
        bool[] kopiaZjazdu;
        string kopiaKomunikatu;

        try
        {
            for (int i = 0; i < liczbaOdcinkow; i++)
                Monitor.Enter(blokady[i], ref zajete[i]);

            Array.Copy(droga, kopiaDrogi, liczbaOdcinkow);
        }
        finally
        {
            for (int i = liczbaOdcinkow - 1; i >= 0; i--)
            {
                if (zajete[i])
                    Monitor.Exit(blokady[i]);
            }
        }

        lock (blokadaKonsoli)
        {
            kopiaWjazdu = (bool[])wjechaly.Clone();
            kopiaZjazdu = (bool[])zjechaly.Clone();
            kopiaKomunikatu = komunikat;
        }

        StringBuilder przed = new StringBuilder();
        StringBuilder drogaTekst = new StringBuilder();
        StringBuilder po = new StringBuilder();

        for (int i = 0; i < liczbaAut; i++)
        {
            if (!kopiaWjazdu[i])
                przed.Append("[" + (i + 1).ToString("D2") + "]");
        }

        if (przed.Length == 0)
            przed.Append("brak");

        for (int i = 0; i < liczbaOdcinkow; i++)
        {
            drogaTekst.Append(kopiaDrogi[i] == 0
                ? "[--]"
                : "[" + kopiaDrogi[i].ToString("D2") + "]");
        }

        for (int i = 0; i < liczbaAut; i++)
        {
            if (kopiaZjazdu[i])
                po.Append("[" + (i + 1).ToString("D2") + "]");
        }

        if (po.Length == 0)
            po.Append("brak");

        lock (blokadaKonsoli)
        {
            Console.SetCursorPosition(0, 3);
            Console.Write(przed.ToString().PadRight(100));

            Console.SetCursorPosition(0, 6);
            Console.Write(drogaTekst.ToString().PadRight(100));

            Console.SetCursorPosition(0, 9);
            Console.Write(po.ToString().PadRight(100));

            Console.SetCursorPosition(0, 12);
            Console.Write(kopiaKomunikatu.PadRight(100));
        }
    }
}
