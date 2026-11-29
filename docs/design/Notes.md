## Błędy do naprawy:

1. **Aktualizacja aplikacji na liście** – po zaktualizowaniu aplikacji z listy wyboru, mimo że jest wybrana/dozwolona w aktywnej sesji, dalej pozostaje zablokowana.
2. **Blokowanie podstron** – reguły dla stron działają tylko dla domeny głównej (np. przy `google` można wejść tylko na stronę główną, a podstrony są blokowane).
3. **Passes nie odblokowują stron** – po użyciu passa (w zakładce `Passes`) w trakcie sesji wszystkie aplikacje zaczynają działać, ale strony internetowe nadal są zablokowane.
4. **Brak zapisu zakończonych sesji** – po upływie czasu sesji wszystko się odblokowuje, ale sesja nie kończy się prawidłowo i nie dopisuje do statystyk (brak nowych sesji w statystykach).
5. **Licznik czasu w limitach** – nie działa zliczanie wykorzystanego czasu w limitach (nie pokazuje, ile czasu już zużyto).
6. **Pluginy** – bardzo często w ogóle się nie uruchamiają.

---

## Poprawki wyglądu i funkcji:

1. **Mniej boxów i brak kolorowego tła** – usuń większość boxów/kart z interfejsu. W tych, które zostaną, nie dawaj kolorowego tła.
2. **Kolor zielony tylko jako akcent** – zielony ma być wyłącznie drobnym akcentem, a nie głównym kolorem wypełnień czy tła.
   ![Przykład złego użycia koloru](kolor.png)
3. **Ekran ustawiania pól i czasu blokowania** – zmień układ i wygląd tego miejsca. Usuń wszystkie niestandardowe (customowe) układy, które wcześniej dodałeś, i zrób to prościej.
   ![Brzydki układ](blokada.png)
4. **Zmiana priorytetów myszką** – dodaj możliwość zmiany priorytetów dla każdej aplikacji przez przeciąganie myszką (drag & drop).
   ![Priorytety](piorytety.png)
5. **Mniej tekstu (o 50–70%)** – usuń większość zbędnych opisów i tekstów w interfejsie, szczególnie w pluginie Forest, gdzie jest ich zdecydowanie za dużo.
   ![Zbędny tekst 1](1.png)
   ![Zbędny tekst 2](2.png)
   ![Zbędny tekst 3](3.png)
6. **Nowe powiadomienie o zablokowaniu** – domyślnie ma pojawiać się tylko mała ikonka zablokowanej aplikacji w ramce/obramowaniu. Dopiero po najechaniu myszką ma wysuwać się w prawo zakładka z wiadomością.
   ![Jak to ma wyglondać](wiz.png)
7. **Minimalistyczne ikonki (własne SVG)** – zaprojektuj sam spójne, mniej typowe ikonki dla całej aplikacji:
   - maksymalnie 2–3 proste linie, minimalistyczny styl jak na wzorze poniżej,
   - zmniejsz ogólną liczbę ikonek, szczególnie w pluginach (nie dawaj ikonki do każdej sekcji/elementu).
   ![Ikonka wzór](icon.png)
8. **Docelowy styl aplikacji i delikatny glassmorfizm** – przerób ogólny wygląd (kolory, typografię, odstępy), wzorując się na tych screenach. Dodaj też **trochę delikatnego glassmorfizmu** w wybranych miejscach (subtelna półprzezroczystość, lekkie rozmycie tła `backdrop-blur` i cienka, delikatna ramka – z umiarem i bez kolorowych teł):
   ![Styl 1](s1.png)
   ![Styl 2](s2.png)
   ![Styl 3](s3.png)
   ![Styl 4](s4.png)
9. **Ekran główny** – przebuduj ekran główny zgodnie z nowym stylem ze zdjęć `s1–s4` (bez zbędnych boxów i nadmiaru tekstu).
   ![Ekran główny](main.png)
