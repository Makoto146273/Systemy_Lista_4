# Lista 4 — Wątki, wyścigi i sekcje krytyczne

Każde zadanie znajduje się na osobnym branchu (`Zad1`–`Zad7`, dodatkowo `Zad3_Grafika`). Odpowiedzi na pytania z treści zadań oraz wnioski wypisywane są bezpośrednio przez programy. Wszystkie pomiary wykonano w konfiguracji `Release` (`dotnet run -c Release`, .NET 10).

## Podsumowanie pomiarów (Release)

### Zadanie 2 — Wyścig na liczniku (8 wątków × 1 000 000, średnia z 5 prób)

| Wersja | Średni wynik (oczekiwano 8 000 000) | Średni czas (ms) |
|---|---:|---:|
| Bez synchronizacji | ~3 122 546 | 10 |
| `lock` | 8 000 000 | 1115 |
| `Interlocked.Increment` | 8 000 000 | 116 |

### Zadanie 3 — Odcinki drogi (20 odcinków, 10 aut)

| Tryb | Liczba naruszeń |
|---|---:|
| Ręka za rękę (`Monitor.Enter` następnego przed `Monitor.Exit` bieżącego) | 0 |
| Zwolnienie bieżącego przed zajęciem następnego | 30 |

### Zadanie 4 — Zakleszczenie i hierarchia blokad

- Wykrycie zakleszczenia przez wątek-strażnik: po 2 s bez postępu (cykl `N -> W -> S -> E -> N`).
- Globalna kolejność blokad (`N < E < S < W`): 120 ms, 0 zakleszczeń.
- `Monitor.TryEnter` + losowe wycofanie: 467 ms, 5 wycofań.

### Zadanie 5 — Aktywne czekanie a usypianie (16 wątków, 5 s pauzy)

| Wersja | CPU podczas pauzy (ms) | Śr. opóźnienie (ms) | Maks. opóźnienie (ms) |
|---|---:|---:|---:|
| A (`while (pauza) { }`) | 54 531,2 | 0,047 | 0,176 |
| B (`Thread.Sleep(1)`) | 171,9 | 13,600 | 14,197 |
| C (`Monitor.Wait` / `PulseAll`) | 0,0 | 0,660 | 0,984 |

- Wersja A bez `volatile` w `Release`: wątek zawieszony (JIT wynosi odczyt flagi przed pętlę do rejestru).
- Wersja C z `if` zamiast `while`: wątek wyszedł z oczekiwania mimo aktywnej pauzy.

### Zadanie 6 — `ZegarSymulacji` (8 wątków, 10 s, zmiany co 300 ms)

- Liczba odczytów: ~56 099 513
- Skoki wstecz: **0**
- Przeskoki do przodu: **0**

### Zadanie 7\* — Rondo z 5 segmentami (10 wątków, 5 s, 1–4 segmenty)

| Strategia | Przejazdy | Przepustowość (aut/s) | Wycofania |
|---|---:|---:|---:|
| Globalna kolejność blokad (`0 < 1 < 2 < 3 < 4`) | 398 | 77,0 | 0 |
| `Monitor.TryEnter` + backoff | 322 | 63,8 | 1446 |

---

## Odpowiedzi na pytania kontrolne

### 1. Czym różni się wątek pierwszoplanowy od wątku tła i jak wpływa to na zakończenie procesu?
Wątek pierwszoplanowy (`IsBackground = false`, domyślny dla `Thread`) utrzymuje proces przy życiu — CLR zamknie proces dopiero po zakończeniu wszystkich wątków pierwszoplanowych. Wątek tła (`IsBackground = true`) nie blokuje zamknięcia procesu: gdy zakończą się wszystkie wątki pierwszoplanowe (w tym `Main`), środowisko uruchomieniowe natychmiast przerywa wątki tła bez wykonania bloków `finally` i bez zwalniania zasobów. Dlatego w projekcie wątków nie kończy się jako wątków tła, tylko zatrzymuje kontrolowanie i doczekuje przez `Join()`.

### 2. Na czym polega wyścig? Podaj przykład z Twojego kodu, który go eliminuje.
Wyścig (*race condition*) polega na tym, że co najmniej dwa wątki równocześnie korzystają ze wspólnych danych (co najmniej jeden je zapisuje) bez synchronizacji, przez co wynik zależy od nieprzewidywalnej kolejności przełączania wątków.  
Przykłady z kodu:
- w `Zad2`: `licznik++` bez synchronizacji traci inkrementacje — eliminuje to `Interlocked.Increment(ref licznik)` albo `lock (blokada) { licznik++; }`;
- w `Zad3`: odczyt i aktualizacja tablicy `pozycje` pod wspólnym `lock (stanLock)` eliminuje wyścig powodujący fałszywe naruszenia w wątku kontrolnym.

### 3. Wymień cztery warunki Coffmana i wskaż, który łamie Twoje rozwiązanie zadania 4.
Cztery warunki Coffmana:
1. **Wzajemne wykluczanie** — zasób może w danej chwili używać tylko jeden wątek.
2. **Przetrzymywanie i oczekiwanie** — wątek trzyma co najmniej jeden zasób i czeka na kolejny.
3. **Brak wywłaszczania** — zasobu nie można odebrać wątkowi siłowo; zwalnia go sam.
4. **Cykliczne oczekiwanie** — istnieje zamknięty cykl wątków czekających na zasoby trzymane przez kolejne wątki.

Rozwiązanie z globalną kolejnością blokad (`N=0 < E=1 < S=2 < W=3`) łamie **cykliczne oczekiwanie** (wszystkie wątki rezerwują zasoby w rosnącej kolejności numerów, więc cykl w grafie oczekiwań jest niemożliwy). Drugie rozwiązanie (`Monitor.TryEnter` z limitem czasu i wycofaniem) łamie **przetrzymywanie i oczekiwanie** (gdy drugi zasób jest zajęty, wątek zwalnia pierwszy).

### 4. Dlaczego `volatile` nie zastępuje `lock` przy operacji `licznik++`?
`volatile` gwarantuje jedynie widoczność pojedynczych odczytów i zapisów w pamięci (zapobiega trzymaniu wartości w rejestrze CPU), ale nie czyni operacji złożonej atomową. `licznik++` składa się z trzech osobnych kroków: odczytu, dodania `1` i zapisu (`ldfld` → `add` → `stfld`). Nawet z `volatile` dwa wątki mogą odczytać tę samą aktualną wartość, oba dodać `1` i oba zapisać ten sam wynik, tracąc jedną inkrementację. Do atomowości potrzebny jest `Interlocked.Increment` lub `lock`.

### 5. Jak `ZegarSymulacji` zachowuje monotoniczność przy zmianie mnożnika?
Zamiast liczyć czas jako `czasRzeczywisty * Mnoznik` (co przy zmniejszeniu mnożnika cofałoby zegar, a przy zwiększeniu powodowało przeskok do przodu), `ZegarSymulacji` akumuluje czas odcinkami w polu `zakumulowanyMs` względem punktu odniesienia `ostatniTick`. Przed każdą zmianą `Mnoznik`, przed `Pauza()` oraz przy odczycie `Teraz` wywoływane jest `Aktualizuj()`, które dolicza wyłącznie upływ od ostatniego punktu pomnożony przez stary mnożnik (`deltaMs * mnoznik`) i przesuwa `ostatniTick` na bieżący `Stopwatch.GetTimestamp()`. Przy `Wznow()` aktualizowany jest wyłącznie `ostatniTick` (czas pauzy jest pomijany), a wspólny `lock` gwarantuje spójny, monotoniczny odczyt dla wszystkich wątków.
