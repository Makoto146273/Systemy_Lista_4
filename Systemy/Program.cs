
using System;
using System.Text;
using System.Threading;

class Program
{
    const int liczbaOdcinkow = 20;
    const int liczbaAut = 5;
    const int liczbaRuchow = 6;

    static int[] droga = new int[liczbaOdcinkow];
    static object[] blokady = new object[liczbaOdcinkow];

    static object blokadaKonsoli = new object();

    static void Main()
    {
        for (int i = 0; i < liczbaOdcinkow; i++)
        {
            blokady[i] = new object();
        }

        int[] pozycjeStartowe = { 0, 3, 6, 9, 12 };

        Thread[] watki = new Thread[liczbaAut];

        for (int i = 0; i < liczbaAut; i++)
        {
            droga[pozycjeStartowe[i]] = i + 1;
        }

        Console.WriteLine("ZADANIE 3 - RUCH SAMOCHODOW");
        Console.WriteLine("Droga poczatkowa:");
        WyswietlStan();

        for (int i = 0; i < liczbaAut; i++)
        {
            int numerAuta = i + 1;
            int pozycjaStartowa = pozycjeStartowe[i];

            watki[i] = new Thread(() =>
            {
                Przemieszczaj(numerAuta, pozycjaStartowa);
            });

            watki[i].Name = "Auto-" + numerAuta.ToString("D2");
            watki[i].Start();
        }

        foreach (Thread watek in watki)
        {
            watek.Join();
        }

        Console.WriteLine("\nWszystkie samochody zakonczyly ruch.");

        WyswietlStan();

        Console.WriteLine("\n========== ODPOWIEDZI NA PYTANIA ==========");

        Console.WriteLine("\n1. Dlaczego kazdy odcinek ma osobna blokade?");
        Console.WriteLine(
            "Dzieki temu rozne watki moga jednoczesnie korzystac " +
            "z roznych odcinkow drogi. Blokowany jest tylko odcinek, " +
            "na ktorym znajduje sie samochod, oraz nastepny odcinek."
        );

        Console.WriteLine("\n2. Do czego sluzy Monitor.Enter()?");
        Console.WriteLine(
            "Monitor.Enter() pozwala watkowi przejac blokade " +
            "wybranego odcinka. Jesli blokada jest zajeta, watek " +
            "czeka na jej zwolnienie."
        );

        Console.WriteLine("\n3. Do czego sluzy Monitor.Exit()?");
        Console.WriteLine(
            "Monitor.Exit() zwalnia przejeta blokade, dzieki czemu " +
            "inne watki moga korzystac z danego odcinka."
        );

        Console.WriteLine("\n4. Na czym polega hand-over-hand locking?");
        Console.WriteLine(
            "Watek najpierw blokuje aktualny odcinek, nastepnie " +
            "przejmuje blokade kolejnego odcinka. Po wykonaniu " +
            "przejazdu zwalnia poprzednia blokade."
        );

        Console.WriteLine("\n5. Co sprawdza niezmiennik?");
        Console.WriteLine(
            "Niezmiennik sprawdza, czy kazdy samochod znajduje sie " +
            "dokladnie na jednym odcinku drogi i czy nie wystepuja " +
            "nieprawidlowe wartosci w tablicy."
        );

        Console.WriteLine("\n6. Jak zapobiegamy zakleszczeniu?");
        Console.WriteLine(
            "Blokady sa przejmowane zawsze w kolejnosci rosnacych " +
            "indeksow odcinkow. Dzieki temu watki nie tworza cyklu " +
            "oczekiwania na blokady."
        );

        Console.WriteLine("\n7. Wniosek:");
        Console.WriteLine(
            "Zastosowanie osobnych blokad dla odcinkow pozwala " +
            "na bezpieczna prace wielu watkow. Mechanizm " +
            "hand-over-hand locking zapewnia bezpieczne przejscie " +
            "miedzy odcinkami, a kontrola niezmiennika pozwala " +
            "sprawdzic poprawnosc stanu drogi."
        );
    }

    static void Przemieszczaj(int numerAuta, int pozycja)
    {
        for (int ruch = 1; ruch <= liczbaRuchow; ruch++)
        {
            bool przesunieto = false;

            while (!przesunieto)
            {
                int zrodlo = pozycja;
                int cel = pozycja + 1;

                bool blokadaZrodla = false;
                bool blokadaCelu = false;

                try
                {
                    Monitor.Enter(blokady[zrodlo], ref blokadaZrodla);
                    Monitor.Enter(blokady[cel], ref blokadaCelu);

                    if (droga[cel] == 0)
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

                if (!przesunieto)
                    Thread.Sleep(10);
            }

            string stan;
            bool poprawny = SprawdzNiezmiennik(out stan);

            lock (blokadaKonsoli)
            {
                Console.WriteLine(
                    Thread.CurrentThread.Name +
                    " wykonalo ruch " + ruch +
                    " | " + stan
                );

                Console.WriteLine(
                    poprawny
                        ? "Niezmiennik: OK"
                        : "BLAD: naruszono niezmiennik!"
                );
            }

            Thread.Sleep(50);
        }
    }

    static bool SprawdzNiezmiennik(out string stan)
    {
        bool[] zajeteBlokady = new bool[liczbaOdcinkow];
        int[] liczbaWystapien = new int[liczbaAut];

        StringBuilder tekst = new StringBuilder();

        try
        {
            for (int i = 0; i < liczbaOdcinkow; i++)
            {
                Monitor.Enter(blokady[i], ref zajeteBlokady[i]);
            }

            for (int i = 0; i < liczbaOdcinkow; i++)
            {
                int numerAuta = droga[i];

                tekst.Append(numerAuta == 0 ? "- " : numerAuta + " ");

                if (numerAuta > 0 && numerAuta <= liczbaAut)
                {
                    liczbaWystapien[numerAuta - 1]++;
                }
                else if (numerAuta != 0)
                {
                    stan = tekst.ToString();
                    return false;
                }
            }

            stan = tekst.ToString();

            for (int i = 0; i < liczbaAut; i++)
            {
                if (liczbaWystapien[i] != 1)
                    return false;
            }

            return true;
        }
        finally
        {
            for (int i = liczbaOdcinkow - 1; i >= 0; i--)
            {
                if (zajeteBlokady[i])
                    Monitor.Exit(blokady[i]);
            }
        }
    }

    static void WyswietlStan()
    {
        string stan;
        bool poprawny = SprawdzNiezmiennik(out stan);

        Console.WriteLine(stan);

        Console.WriteLine(
            poprawny
                ? "Niezmiennik: OK"
                : "BLAD: naruszono niezmiennik!"
        );
    }
}
