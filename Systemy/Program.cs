using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

class Program
{
    static void Main(string[] args)
    {
        int liczbaWatkow = args.Length > 0 && int.TryParse(args[0], out int n) && n > 0 ? n : 8;

        List<int[]> wyniki = new List<int[]>();
        List<long> czasy = new List<long>();

        for (int powtorzenie = 1; powtorzenie <= 5; powtorzenie++)
        {
            Thread[] watki = new Thread[liczbaWatkow];
            List<int> kolejnosc = new List<int>();
            object blokada = new object();

            Stopwatch stoper = Stopwatch.StartNew();

            for (int i = 0; i < liczbaWatkow; i++)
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
            wyniki.Add(kolejnosc.ToArray());
            czasy.Add(stoper.ElapsedMilliseconds);
        }

        Console.WriteLine("\n          KOLEJNOSC WYKONYWANIA WATKOW\n");

        for (int i = 0; i < wyniki.Count; i++)
            Console.WriteLine("Proba " + (i + 1) + ": " + string.Join(" ", wyniki[i]));

        Console.WriteLine("\nCzasy wykonania:");

        for (int i = 0; i < czasy.Count; i++)
            Console.WriteLine("Proba " + (i + 1) + ": " + czasy[i] + " ms");

        Console.WriteLine("\n========== ODPOWIEDZI NA PYTANIA ==========");

        Console.WriteLine("\n1. Z czego wynika roznica w kolejnosci wypisow miedzy uruchomieniami?");
        Console.WriteLine("Kolejnosc wykonywania watkow jest rozna (czesto oprocz pierwszego kroku ze wzgledu na kolejnosc wywolan Start), poniewaz steruje nia niedeterministyczny planista systemu operacyjnego, a Thread.Sleep(10) usypia watek na co najmniej 10 ms i watki budza sie w roznej kolejnosci.");

        Console.WriteLine("\n2. Co sie dzieje po ustawieniu IsBackground = true i usunieciu Join? Dlaczego nie wolno tak konczyc watkow w projekcie?");
        Console.WriteLine("Gdy watek glowny (Main) sie konczy i nie ma juz zadnego watku pierwszoplanowego, CLR natychmiast zamyka proces i zabija wszystkie watki tla bez dokonczenia ich pracy. W projekcie nie wolno tak robic, poniewaz pomija to bloki finally, nie zamyka zasobow i moze zostawic wspolne dane w niespojnym stanie.");
    }
}
