using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

class Program
{
    static void Main(string[] args)
    {
        int n = args.Length > 0 && int.TryParse(args[0], out int parsed) && parsed > 0 ? parsed : 8;

        Console.WriteLine("=== ZADANIE 1: WATKI NAZWANE I JOIN (N = " + n + ") ===");
        UruchomSzczegolowo(n);

        Console.WriteLine("\n=== POROWNANIE KOLEJNOSCI (5 URUCHOMIEN) ===");
        for (int proba = 1; proba <= 5; proba++)
        {
            var (kolejnosc, czasMs) = UruchomPorownanie(n);
            Console.WriteLine("Proba " + proba + " (" + czasMs + " ms): " + string.Join(" ", kolejnosc));
        }

        Console.WriteLine("\n=== ODPOWIEDZI NA PYTANIA ===");
        Console.WriteLine("\n1. Z czego wynika roznica w kolejnosci wypisow miedzy uruchomieniami?");
        Console.WriteLine("Kolejnoscia wykonywania watkow steruje niedeterministyczny planista systemu operacyjnego. Start() tylko zglasza watek jako gotowy, a Thread.Sleep(10) oznacza minimalny czas uspienia (zalezny od rozdzielczosci zegara systemowego, ok. 15.6 ms w Windows). Watki budza sie w roznej kolejnosci i rywalizuja o rdzenie CPU oraz dostep do konsoli.");
        Console.WriteLine("\n2. Co sie dzieje po ustawieniu IsBackground = true i usunieciu Join, i dlaczego nie wolno tak konczyc watkow w projekcie?");
        Console.WriteLine("Po zakonczeniu metody Main nie ma juz zadnego watku pierwszoplanowego, wiec CLR natychmiast zabija proces wraz ze wszystkimi watkami tla - nie zdaza one wykonac swoich krokow (wypisy sa urwane lub brak ich wcale). W projekcie jest to niedopuszczalne, poniewaz brutalne przerwanie watkow tla pomija bloki finally, nie zamyka zasobow i moze zostawic wspolny stan symulacji w niespojnym stanie. Watki nalezy zatrzymywac kontrolowanie i doczekac przez Join.");
    }

    static void UruchomSzczegolowo(int n)
    {
        Thread[] watki = new Thread[n];
        Stopwatch stoper = Stopwatch.StartNew();

        for (int i = 0; i < n; i++)
        {
            watki[i] = new Thread(() =>
            {
                Thread t = Thread.CurrentThread;
                Console.WriteLine(t.Name + " (ManagedThreadId=" + t.ManagedThreadId + ") start");
                for (int krok = 1; krok <= 5; krok++)
                {
                    Console.WriteLine("  " + t.Name + " (id=" + t.ManagedThreadId + ") - krok " + krok);
                    Thread.Sleep(10);
                }
            });
            watki[i].Name = "Auto-" + (i + 1).ToString("D2");
            watki[i].Start();
        }

        foreach (Thread w in watki)
            w.Join();

        stoper.Stop();
        Console.WriteLine("Laczny czas: " + stoper.ElapsedMilliseconds + " ms");
    }

    static (int[] kolejnosc, long czasMs) UruchomPorownanie(int n)
    {
        Thread[] watki = new Thread[n];
        List<int> kolejnosc = new List<int>(n * 5);
        object blokada = new object();
        Stopwatch stoper = Stopwatch.StartNew();

        for (int i = 0; i < n; i++)
        {
            int numer = i + 1;
            watki[i] = new Thread(() =>
            {
                for (int krok = 1; krok <= 5; krok++)
                {
                    lock (blokada)
                        kolejnosc.Add(numer);
                    Thread.Sleep(10);
                }
            });
            watki[i].Name = "Auto-" + numer.ToString("D2");
            watki[i].Start();
        }

        foreach (Thread w in watki)
            w.Join();

        stoper.Stop();
        return (kolejnosc.ToArray(), stoper.ElapsedMilliseconds);
    }
}
