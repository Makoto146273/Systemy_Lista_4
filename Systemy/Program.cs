using System;
using System.Diagnostics;
using System.Threading;

class Program
{
    const int LiczbaWatkow = 8;
    const int Inkrementacje = 1_000_000;
    const int LiczbaProb = 5;

    static void Main()
    {
        Console.WriteLine("Watki: " + LiczbaWatkow + ", inkrementacje/watek: " + Inkrementacje + ", oczekiwano: " + (LiczbaWatkow * Inkrementacje));

        var bez = Zmierz("Bez synchronizacji", ProbaBezSynchronizacji);
        var zLock = Zmierz("Z lock", ProbaLock);
        var zInterlocked = Zmierz("Z Interlocked", ProbaInterlocked);

        Console.WriteLine("\n=== TABELA WYNIKOW (srednia z " + LiczbaProb + " uruchomien) ===");
        Console.WriteLine("Wersja             | Sredni wynik | Sredni czas (ms)");
        Console.WriteLine("-------------------+--------------+-----------------");
        Console.WriteLine($"Bez synchronizacji | {bez.srWynik,12:F0} | {bez.srCzasMs,16:F1}");
        Console.WriteLine($"lock               | {zLock.srWynik,12:F0} | {zLock.srCzasMs,16:F1}");
        Console.WriteLine($"Interlocked        | {zInterlocked.srWynik,12:F0} | {zInterlocked.srCzasMs,16:F1}");

        Console.WriteLine("\n=== ODPOWIEDZI NA PYTANIA ===");
        Console.WriteLine("\n1. Dlaczego licznik++ nie jest operacja atomowa? Kod IL i miejsce wejscia drugiego watku:");
        Console.WriteLine("licznik++ sklada sie z 3 krokow: odczytu, dodania 1 i zapisu. W kodzie IL (dla pola w domknieciu lambdy):");
        Console.WriteLine("  ldarg.0");
        Console.WriteLine("  dup");
        Console.WriteLine("  ldfld   int32 ...::licznik   (1. odczyt z pamieci)");
        Console.WriteLine("  ldc.i4.1");
        Console.WriteLine("  add                          (2. dodanie 1 na stosie/w rejestrze)");
        Console.WriteLine("  <-- TU drugi watek moze wejsc pomiedzy i odczytac stara wartosc! -->");
        Console.WriteLine("  stfld   int32 ...::licznik   (3. zapis do pamieci)");
        Console.WriteLine("Jesli watek B wykona ldfld zanim watek A wykona stfld, oba odczytaja te sama wartosc, oba dodadza 1 i zapisza ten sam wynik - jedna inkrementacja ginie.");

        Console.WriteLine("\n2. Dlaczego lock jest wolniejszy od Interlocked, a mimo to w projekcie bedzie potrzebny czesciej?");
        Console.WriteLine("Interlocked.Increment mapuje sie na pojedyncza sprzetowa instrukcje procesora (np. LOCK XADD na x64), ktora blokuje na chwile tylko linie cache bez angazowania systemu operacyjnego. lock (Monitor.Enter/Exit) wymaga zarzadzania naglowkiem obiektu, bloku try/finally, a przy rywalizacji wielu watkow powoduje usypianie i budzenie watkow przez jadro OS (drogie przelaczenia kontekstu). Mimo to lock bedzie potrzebny czesciej, bo Interlocked dziala tylko na jednej prostej zmiennej, a w projekcie trzeba atomowo chronić cale sekcje krytyczne obejmujace wiele zmiennych, warunki i kolekcje.");
    }

    static (double srWynik, double srCzasMs) Zmierz(string nazwa, Func<int> jednaProba)
    {
        Console.WriteLine("\n--- " + nazwa + " ---");
        long sumaWynikow = 0;
        double sumaCzasu = 0;

        for (int p = 1; p <= LiczbaProb; p++)
        {
            Stopwatch stoper = Stopwatch.StartNew();
            int wynik = jednaProba();
            stoper.Stop();

            sumaWynikow += wynik;
            sumaCzasu += stoper.Elapsed.TotalMilliseconds;
            Console.WriteLine($"  Proba {p}: licznik = {wynik}, czas = {stoper.Elapsed.TotalMilliseconds:F1} ms");
        }

        return ((double)sumaWynikow / LiczbaProb, sumaCzasu / LiczbaProb);
    }

    static int ProbaBezSynchronizacji()
    {
        int licznik = 0;
        Thread[] watki = new Thread[LiczbaWatkow];
        for (int i = 0; i < LiczbaWatkow; i++)
        {
            watki[i] = new Thread(() =>
            {
                for (int j = 0; j < Inkrementacje; j++)
                    licznik++;
            });
            watki[i].Start();
        }
        foreach (Thread w in watki)
            w.Join();
        return licznik;
    }

    static int ProbaLock()
    {
        int licznik = 0;
        object blokada = new object();
        Thread[] watki = new Thread[LiczbaWatkow];
        for (int i = 0; i < LiczbaWatkow; i++)
        {
            watki[i] = new Thread(() =>
            {
                for (int j = 0; j < Inkrementacje; j++)
                    lock (blokada)
                        licznik++;
            });
            watki[i].Start();
        }
        foreach (Thread w in watki)
            w.Join();
        return licznik;
    }

    static int ProbaInterlocked()
    {
        int licznik = 0;
        Thread[] watki = new Thread[LiczbaWatkow];
        for (int i = 0; i < LiczbaWatkow; i++)
        {
            watki[i] = new Thread(() =>
            {
                for (int j = 0; j < Inkrementacje; j++)
                    Interlocked.Increment(ref licznik);
            });
            watki[i].Start();
        }
        foreach (Thread w in watki)
            w.Join();
        return licznik;
    }
}
