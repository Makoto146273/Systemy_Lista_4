
using System;
using System.Text;
using System.Threading;

class Program
{
    const int liczbaOdcinkow = 20, liczbaAut = 10;
    enum Tryb
    {
        HandOverHand,
        BezHandOverHand
    }

    // Zmien tryb na Tryb.BezHandOverHand
    static Tryb tryb = Tryb.HandOverHand;

    static int[] droga = new int[liczbaOdcinkow];
    static object[] blokady = new object[liczbaOdcinkow];
    static bool[] wjechaly = new bool[liczbaAut], zjechaly = new bool[liczbaAut];
    static object blokadaKonsoli = new object(), blokadaWjazdu = new object();
    static ManualResetEventSlim stop = new ManualResetEventSlim(false);
    static volatile bool kontrolerDziala = true;
    static int kolejnyNumerWjazdu = 1, naruszenia = 0;
    static string komunikat = "Oczekiwanie na samochody...";

    static void Main()
    {
        Console.CursorVisible = false;

        for (int i = 0; i < liczbaOdcinkow; i++)
            blokady[i] = new object();

        Console.WriteLine("Tryb: " + tryb + "\n");
        Console.WriteLine("Samochody przed wjazdem:\n\n");
        Console.WriteLine("Droga:\n\n");
        Console.WriteLine("Samochody po zjezdzie:\n\n");
        Console.WriteLine("Ostatnie zdarzenie:\n\n\n");

        Renderuj();

        Thread kontroler = new Thread(KontrolujDroge);
        kontroler.Start();

        Thread[] watki = new Thread[liczbaAut];

        for (int i = 0; i < liczbaAut; i++)
        {
            if (stop.Wait(200))
                break;

            int numerAuta = i + 1;

            watki[i] = new Thread(() => Przemieszczaj(numerAuta));
            watki[i].Name = "Auto-" + numerAuta.ToString("D2");
            watki[i].Start();
        }

        foreach (Thread watek in watki)
        {
            if (watek != null)
                watek.Join();
        }

        kontrolerDziala = false;
        kontroler.Join();

        if (stop.IsSet)
        {
            Console.SetCursorPosition(0, 13);
            Console.WriteLine("BLAD! Program zostal zatrzymany.");
            Console.WriteLine("Nacisnij dowolny klawisz...");
            Console.ReadKey(true);
        }
        else
        {
            UstawKomunikat("Wszystkie samochody zakonczyly ruch.");
            Renderuj();

            Console.SetCursorPosition(0, 13);
            Console.WriteLine("Liczba naruszen: " + naruszenia + "   ");
        }

        Console.CursorVisible = true;
    }
    static void Przemieszczaj(int numerAuta)
    {
        Random random = Random.Shared;
        int pozycja = -1;

        while (pozycja < liczbaOdcinkow - 1 && !stop.IsSet)
        {
            if (stop.Wait(random.Next(100, 301)))
                return;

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

                if (stop.Wait(random.Next(100, 301)))
                    return;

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

                    if (!przesunieto && stop.Wait(random.Next(100, 301)))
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

            int numerAuta = 0;
            int numerAutaPoprzedniego = 0;
            int odcinek = -1;
            int odcinekPoprzedni = -1;

            try
            {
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

                            numerAuta = droga[i];
                            numerAutaPoprzedniego = poprzedniNumer;
                            odcinek = i;
                            odcinekPoprzedni = odcinekPoprzedni == -1
                                ? -1
                                : odcinekPoprzedni;

                            break;
                        }

                        poprzedniNumer = droga[i];
                        odcinekPoprzedni = i;
                    }
                }

                if (naruszenie)
                {
                    for (int i = 0; i < odcinek; i++)
                    {
                        if (droga[i] == numerAutaPoprzedniego)
                        {
                            odcinekPoprzedni = i;
                            break;
                        }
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

                UstawKomunikat(
                    "BLAD: Auto-" + numerAuta.ToString("D2") +
                    " na odcinku " + (odcinek + 1) +
                    " wyprzedzilo Auto-" + numerAutaPoprzedniego.ToString("D2") +
                    " na odcinku " + (odcinekPoprzedni + 1) + "!"
                );

                stop.Set();
                Renderuj();
                return;
            }

            if (stop.Wait(50))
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
                ? "----"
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
