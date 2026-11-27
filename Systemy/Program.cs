using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

class Program
{
    const int LiczbaOdcinkow = 20;
    const int LiczbaAut = 10;

    static void Main()
    {
        int naruszeniaOk = UruchomSymulacje(true);
        int naruszeniaZle = UruchomSymulacje(false);

        Console.WriteLine("\n=== PODSUMOWANIE ===");
        Console.WriteLine("Reka za reke - naruszenia: " + naruszeniaOk);
        Console.WriteLine("Zwolnij przed zajeciem - naruszenia: " + naruszeniaZle);

        Console.WriteLine("\n=== ODPOWIEDZI NA PYTANIA ===");
        Console.WriteLine("\n1. Jak watek kontrolny musi czytac stan, aby nie zglaszac falszywych naruszen?");
        Console.WriteLine("Musi odczytac spojna migawke (snapshot) pozycji wszystkich aut pod wspolna blokada (lock). Bez tego moglby odczytac pozycje poprzednika sprzed ruchu i nastepnika juz po ruchu, zglaszajac falszywe wyprzedzenie.");
        Console.WriteLine("\n2. Co sie stanie, jesli samochod najpierw zwolni biezacy odcinek, a dopiero potem zajmie nastepny?");
        Console.WriteLine("Powstaje okno czasowe miedzy zwolnieniem biezacego a zajeciem nastepnego odcinka. Kolejne auto moze wejsc na zwolniony odcinek i wyprzedzic poprzednika w kolejce do nastepnego (Monitor.Enter nie jest scisle FIFO), co widac po rosnacym liczniku naruszen.");
    }

    static int UruchomSymulacje(bool rekaZaReke)
    {
        object[] blokady = new object[LiczbaOdcinkow];
        for (int i = 0; i < LiczbaOdcinkow; i++)
            blokady[i] = new object();

        int[] pozycje = new int[LiczbaAut];
        Array.Fill(pozycje, -1);
        List<int> kolejnosc = new List<int>();
        object stanLock = new object();
        bool kontrolerDziala = true;
        int naruszenia = 0;

        string nazwaTrybu = rekaZaReke
            ? "Reka za reke (Enter nastepny przed Exit biezacy)"
            : "Bez reki za reke (Exit biezacy przed Enter nastepny)";

        Console.WriteLine("\n--- " + nazwaTrybu + " ---");

        Stopwatch stoper = Stopwatch.StartNew();

        Thread kontroler = new Thread(() =>
        {
            while (Volatile.Read(ref kontrolerDziala))
            {
                int[] kopiaPozycji;
                int[] kopiaKolejnosci;
                lock (stanLock)
                {
                    kopiaPozycji = (int[])pozycje.Clone();
                    kopiaKolejnosci = kolejnosc.ToArray();
                }

                for (int i = 0; i < kopiaKolejnosci.Length - 1; i++)
                {
                    int pop = kopiaPozycji[kopiaKolejnosci[i]];
                    int nast = kopiaPozycji[kopiaKolejnosci[i + 1]];
                    if (nast < LiczbaOdcinkow && nast >= pop)
                    {
                        Interlocked.Increment(ref naruszenia);
                        break;
                    }
                }

                Thread.Sleep(10);
            }
        });
        kontroler.Start();

        Thread[] auta = new Thread[LiczbaAut];
        for (int i = 0; i < LiczbaAut; i++)
        {
            int id = i;
            auta[i] = new Thread(() => Jedz(id, rekaZaReke, blokady, pozycje, kolejnosc, stanLock));
            auta[i].Name = "Auto-" + (i + 1).ToString("D2");
            auta[i].Start();
            if (i < LiczbaAut - 1)
                Thread.Sleep(20);
        }

        foreach (Thread auto in auta)
            auto.Join();

        Volatile.Write(ref kontrolerDziala, false);
        kontroler.Join();
        stoper.Stop();

        Console.WriteLine("Czas przejazdu wszystkich aut: " + stoper.ElapsedMilliseconds + " ms");
        Console.WriteLine("Liczba naruszen: " + naruszenia);

        return naruszenia;
    }

    static void Jedz(int id, bool rekaZaReke, object[] blokady, int[] pozycje, List<int> kolejnosc, object stanLock)
    {
        int aktualny = 0;
        bool maAktualny = false;
        int nastepny = -1;
        bool maNastepny = false;

        try
        {
            Monitor.Enter(blokady[0], ref maAktualny);
            lock (stanLock)
            {
                pozycje[id] = 0;
                kolejnosc.Add(id);
            }
            Thread.Sleep(Random.Shared.Next(5, 31));

            for (int cel = 1; cel < LiczbaOdcinkow; cel++)
            {
                if (rekaZaReke)
                {
                    nastepny = cel;
                    Monitor.Enter(blokady[nastepny], ref maNastepny);
                    lock (stanLock)
                        pozycje[id] = cel;
                    Monitor.Exit(blokady[aktualny]);
                    maAktualny = false;
                    aktualny = nastepny;
                    maAktualny = true;
                    maNastepny = false;
                }
                else
                {
                    Monitor.Exit(blokady[aktualny]);
                    maAktualny = false;
                    Thread.Yield();
                    aktualny = cel;
                    Monitor.Enter(blokady[aktualny], ref maAktualny);
                    lock (stanLock)
                        pozycje[id] = cel;
                }

                Thread.Sleep(Random.Shared.Next(5, 31));
            }

            lock (stanLock)
                pozycje[id] = LiczbaOdcinkow;
        }
        finally
        {
            if (maNastepny)
                Monitor.Exit(blokady[nastepny]);
            if (maAktualny)
                Monitor.Exit(blokady[aktualny]);
        }
    }
}
