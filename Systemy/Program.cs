using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

class Program
{
    const int liczbaOdcinkow = 20;
    const int liczbaAut = 10;

    enum Tryb
    {
        HandOverHand,
        BezHandOverHand
    }

    static int[] droga = new int[liczbaOdcinkow];
    static int[] pozycje = new int[liczbaAut];
    static List<int> kolejnoscWjazdu = new List<int>();
    static object[] blokady = new object[liczbaOdcinkow];
    static bool[] wjechaly = new bool[liczbaAut];
    static bool[] zjechaly = new bool[liczbaAut];
    static object stanLock = new object();
    static object blokadaKonsoli = new object();
    static volatile bool kontrolerDziala = true;
    static int naruszenia = 0;
    static string komunikat = "Oczekiwanie na samochody...";

    static void Main()
    {
        if (!Console.IsOutputRedirected)
            Console.CursorVisible = false;

        int naruszeniaOk = UruchomTryb(Tryb.HandOverHand);

        if (!Console.IsOutputRedirected)
            Console.SetCursorPosition(0, 14);
        Console.WriteLine("Nacisnij dowolny klawisz, aby uruchomic tryb BezHandOverHand...");
        if (!Console.IsInputRedirected)
            Console.ReadKey(true);

        int naruszeniaZle = UruchomTryb(Tryb.BezHandOverHand);

        if (!Console.IsOutputRedirected)
        {
            Console.SetCursorPosition(0, 14);
            Console.CursorVisible = true;
        }

        Console.WriteLine();
        Console.WriteLine("=== PODSUMOWANIE ZADANIA 3 ===");
        Console.WriteLine("Naruszenia (reka za reke): " + naruszeniaOk);
        Console.WriteLine("Naruszenia (zwolnij przed zajeciem): " + naruszeniaZle);
        WyswietlOdpowiedzi();
    }

    static int UruchomTryb(Tryb tryb)
    {
        droga = new int[liczbaOdcinkow];
        pozycje = new int[liczbaAut];
        Array.Fill(pozycje, -1);
        kolejnoscWjazdu = new List<int>();
        blokady = new object[liczbaOdcinkow];
        wjechaly = new bool[liczbaAut];
        zjechaly = new bool[liczbaAut];
        kontrolerDziala = true;
        naruszenia = 0;
        komunikat = "Start symulacji: " + tryb;

        for (int i = 0; i < liczbaOdcinkow; i++)
            blokady[i] = new object();

        if (!Console.IsOutputRedirected)
        {
            Console.Clear();
            Console.WriteLine("Tryb: " + tryb + "\n");
            Console.WriteLine("Samochody przed wjazdem:\n\n");
            Console.WriteLine("Droga:\n\n");
            Console.WriteLine("Samochody po zjezdzie:\n\n");
            Console.WriteLine("Ostatnie zdarzenie:\n\n");
        }
        else
        {
            Console.WriteLine("\n--- Tryb: " + tryb + " ---");
        }

        Renderuj();

        Thread kontroler = new Thread(KontrolujDroge);
        kontroler.Start();

        Thread[] watki = new Thread[liczbaAut];

        for (int i = 0; i < liczbaAut; i++)
        {
            int numerAuta = i + 1;
            watki[i] = new Thread(() => Przemieszczaj(numerAuta, tryb));
            watki[i].Name = "Auto-" + numerAuta.ToString("D2");
            watki[i].Start();
            if (i < liczbaAut - 1)
                Thread.Sleep(200);
        }

        foreach (Thread watek in watki)
            watek.Join();

        kontrolerDziala = false;
        kontroler.Join();

        UstawKomunikat("Zakonczono (" + tryb + "). Liczba naruszen: " + naruszenia);
        Renderuj();

        return naruszenia;
    }

    static void Przemieszczaj(int numerAuta, Tryb tryb)
    {
        int id = numerAuta - 1;
        int aktualny = 0;
        bool maAktualny = false;
        int nastepny = -1;
        bool maNastepny = false;

        try
        {
            Monitor.Enter(blokady[0], ref maAktualny);
            lock (stanLock)
            {
                droga[0] = numerAuta;
                pozycje[id] = 0;
                wjechaly[id] = true;
                kolejnoscWjazdu.Add(id);
            }
            UstawKomunikat("Auto-" + numerAuta.ToString("D2") + " wjechalo na odcinek 0.");
            Renderuj();
            Thread.Sleep(Random.Shared.Next(50, 301));

            for (int cel = 1; cel < liczbaOdcinkow; cel++)
            {
                if (tryb == Tryb.HandOverHand)
                {
                    nastepny = cel;
                    Monitor.Enter(blokady[nastepny], ref maNastepny);
                    lock (stanLock)
                    {
                        droga[cel] = numerAuta;
                        if (droga[aktualny] == numerAuta)
                            droga[aktualny] = 0;
                        pozycje[id] = cel;
                    }
                    Monitor.Exit(blokady[aktualny]);
                    maAktualny = false;
                    aktualny = nastepny;
                    maAktualny = true;
                    maNastepny = false;
                }
                else
                {
                    lock (stanLock)
                    {
                        if (droga[aktualny] == numerAuta)
                            droga[aktualny] = 0;
                    }
                    Monitor.Exit(blokady[aktualny]);
                    maAktualny = false;

                    Thread.Yield();

                    aktualny = cel;
                    Monitor.Enter(blokady[aktualny], ref maAktualny);
                    lock (stanLock)
                    {
                        droga[cel] = numerAuta;
                        pozycje[id] = cel;
                    }
                }

                UstawKomunikat("Auto-" + numerAuta.ToString("D2") + " na odcinku " + cel + ".");
                Renderuj();
                Thread.Sleep(Random.Shared.Next(50, 301));
            }

            lock (stanLock)
            {
                if (droga[aktualny] == numerAuta)
                    droga[aktualny] = 0;
                pozycje[id] = liczbaOdcinkow;
                zjechaly[id] = true;
            }
        }
        finally
        {
            if (maNastepny)
                Monitor.Exit(blokady[nastepny]);
            if (maAktualny)
                Monitor.Exit(blokady[aktualny]);
        }

        UstawKomunikat("Auto-" + numerAuta.ToString("D2") + " zjechalo z drogi.");
        Renderuj();
    }

    static void KontrolujDroge()
    {
        while (kontrolerDziala)
        {
            int[] kopiaPozycji;
            int[] kopiaKolejnosci;

            lock (stanLock)
            {
                kopiaPozycji = (int[])pozycje.Clone();
                kopiaKolejnosci = kolejnoscWjazdu.ToArray();
            }

            for (int i = 0; i < kopiaKolejnosci.Length - 1; i++)
            {
                int poprzednik = kopiaPozycji[kopiaKolejnosci[i]];
                int nastepnik = kopiaPozycji[kopiaKolejnosci[i + 1]];

                if (nastepnik < liczbaOdcinkow && nastepnik >= poprzednik)
                {
                    Interlocked.Increment(ref naruszenia);
                    break;
                }
            }

            Thread.Sleep(10);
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
        if (Console.IsOutputRedirected)
            return;

        int[] kopiaDrogi = new int[liczbaOdcinkow];
        bool[] kopiaWjazdu;
        bool[] kopiaZjazdu;
        string kopiaKomunikatu;

        lock (stanLock)
        {
            Array.Copy(droga, kopiaDrogi, liczbaOdcinkow);
            kopiaWjazdu = (bool[])wjechaly.Clone();
            kopiaZjazdu = (bool[])zjechaly.Clone();
        }

        lock (blokadaKonsoli)
        {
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
            Console.Write(przed.ToString().PadRight(90));

            Console.SetCursorPosition(0, 6);
            Console.Write(drogaTekst.ToString().PadRight(90));

            Console.SetCursorPosition(0, 9);
            Console.Write(po.ToString().PadRight(90));

            Console.SetCursorPosition(0, 12);
            Console.Write(kopiaKomunikatu.PadRight(90));
        }
    }

    static void WyswietlOdpowiedzi()
    {
        Console.WriteLine("\n=== ODPOWIEDZI NA PYTANIA ===");
        Console.WriteLine("\n1. Jak watek kontrolny musi czytac stan, aby nie zglaszac falszywych naruszen?");
        Console.WriteLine("Watek kontrolny musi pobrac spojna migawke (snapshot) pozycji wszystkich samochodow pod wspolna blokada (lock). Odczyt bez blokady moze zobaczyc niespojny stan: pozycje poprzednika sprzed ruchu i nastepnika juz po ruchu, co da falszywy alarm wyprzedzenia.");
        Console.WriteLine("\n2. Co sie stanie, jesli samochod najpierw zwolni biezacy odcinek, a dopiero potem zajmie nastepny?");
        Console.WriteLine("Miedzy zwolnieniem biezacego odcinka a zajeciem nastepnego powstaje okno czasowe, w ktorym kolejny samochod moze wejsc na zwolniony odcinek, a przy kolejce oczekujacych na nastepny odcinek nawet wyprzedzic poprzednika (Monitor.Enter nie gwarantuje scislej kolejnosci FIFO). Powoduje to realne naruszenia niezmiennika kolejnosci.");
    }
}
