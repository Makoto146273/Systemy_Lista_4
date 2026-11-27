using System;
using System.Diagnostics;
using System.Threading;

class Program
{
    const int liczbaWatkow = 8;
    const int liczbaInkrementacji = 1_000_000;
    const int liczbaProb = 5;

    static void Main()
    {
        Console.WriteLine("Liczba watkow: " + liczbaWatkow);
        Console.WriteLine("Inkrementacje na watek: " + liczbaInkrementacji);
        Console.WriteLine("Oczekiwana wartosc licznika: " + (liczbaWatkow * liczbaInkrementacji));

        Zmierz("BEZ SYNCHRONIZACJI", ProbaBezSynchronizacji);
        Zmierz("Z UZYCIEM LOCK", ProbaLock);
        Zmierz("Z UZYCIEM INTERLOCKED", ProbaInterlocked);

        WyswietlWnioski();
    }

    static long Zmierz(string tytul, Func<int> jednaProba)
    {
        long sumaCzasu = 0;

        Console.WriteLine("\n--- " + tytul + " ---");

        for (int proba = 1; proba <= liczbaProb; proba++)
        {
            Stopwatch stoper = Stopwatch.StartNew();
            int licznik = jednaProba();
            stoper.Stop();

            sumaCzasu += stoper.ElapsedMilliseconds;

            Console.WriteLine(
                "Proba " + proba +
                ": licznik = " + licznik +
                ", czas = " + stoper.ElapsedMilliseconds + " ms"
            );
        }

        long sredniCzas = sumaCzasu / liczbaProb;
        Console.WriteLine("Sredni czas: " + sredniCzas + " ms");

        return sredniCzas;
    }

    static int ProbaBezSynchronizacji()
    {
        int licznik = 0;
        Thread[] watki = new Thread[liczbaWatkow];

        for (int i = 0; i < liczbaWatkow; i++)
        {
            watki[i] = new Thread(() =>
            {
                for (int j = 0; j < liczbaInkrementacji; j++)
                    licznik++;
            });
            watki[i].Start();
        }

        foreach (Thread watek in watki)
            watek.Join();

        return licznik;
    }

    static int ProbaLock()
    {
        int licznik = 0;
        object blokada = new object();
        Thread[] watki = new Thread[liczbaWatkow];

        for (int i = 0; i < liczbaWatkow; i++)
        {
            watki[i] = new Thread(() =>
            {
                for (int j = 0; j < liczbaInkrementacji; j++)
                    lock (blokada)
                        licznik++;
            });
            watki[i].Start();
        }

        foreach (Thread watek in watki)
            watek.Join();

        return licznik;
    }

    static int ProbaInterlocked()
    {
        int licznik = 0;
        Thread[] watki = new Thread[liczbaWatkow];

        for (int i = 0; i < liczbaWatkow; i++)
        {
            watki[i] = new Thread(() =>
            {
                for (int j = 0; j < liczbaInkrementacji; j++)
                    Interlocked.Increment(ref licznik);
            });
            watki[i].Start();
        }

        foreach (Thread watek in watki)
            watek.Join();

        return licznik;
    }

    static void WyswietlWnioski()
    {
        Console.WriteLine("\n========== ODPOWIEDZI NA PYTANIA ==========");

        Console.WriteLine("\n1. Dlaczego operacja licznik++ nie jest atomowa? Gdzie moze wystapic przelaczenie watkow?");
        Console.WriteLine("Operacja licznik++ sklada sie z kilku instrukcji: odczytania wartosci, dodania 1 i zapisania wyniku. Jesli drugi watek wykona odczytywanie zanim pierwszy wykona zapisanie, oba odczytaja te sama wartosc i zapisza ten sam wynik, przez co jedna inkrementacja zostanie utracona.");

        Console.WriteLine("\n2. Dlaczego lock jest wolniejszy od Interlocked, a mimo to w projekcie bedzie potrzebny czesciej?");
        Console.WriteLine("Interlocked.Increment wykorzystuje pojedyncza sprzetowa instrukcje procesora, natomiast lock ma narzut zarzadzania blokada i przy rywalizacji usypia watki. Mimo to lock bedzie potrzebny czesciej, poniewaz Interlocked obsluguje tylko pojedyncze proste operacje na jednej zmiennej, a lock pozwala atomowo zabezpieczyc cale sekcje krytyczne na wielu zmiennych i strukturach.");
    }
}
