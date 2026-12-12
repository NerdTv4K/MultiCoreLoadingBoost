using System;
using System.IO;
using CitiesHarmony.API;
using ColossalFramework.IO;
using ICities;
using UnityEngine;

namespace Wczytywanie
{
    public sealed class Mod : IUserMod
    {
        internal const string Nazwa = "Multi-Core Loading Boost";
        internal const string Wersja = "1.0.3 TEST";
        public string Name => Nazwa + " " + Wersja;
        public string Description => T("Wspomaga Loading Screen Mod: szybsze wczytywanie miasta na wielu rdzeniach – miasto identyczne jak bez moda.", "Supports Loading Screen Mod: faster city loading on many CPU cores – the city is identical to loading without the mod.");

        // Język ustawiony w grze (2 litery: pl, en, de, es, fr, ko, pt, ru, zh) – tylko odczyt, mod nigdy go nie zmienia.
        internal static string Jezyk
        {
            get
            {
                try
                {
                    // Tylko gdy gra SAMA utworzyła LocaleManager – wczesne .instance (lista modów przy starcie) potrafi przestawić język gry (lekcja z Limit Changer).
                    if (!ColossalFramework.Globalization.LocaleManager.exists) return "en";
                    var j = ColossalFramework.Globalization.LocaleManager.instance.language;
                    return string.IsNullOrEmpty(j) ? "en" : j.Substring(0, Math.Min(2, j.Length)).ToLowerInvariant();
                }
                catch { return "en"; }
            }
        }
        internal static bool PL => Jezyk == "pl";
        // PL i EN w kodzie; pozostałe języki gry z Tlumaczenia.cs (klucz = tekst angielski), brak → angielski.
        internal static string T(string pl, string en) { var j = Jezyk; return j == "pl" ? pl : j == "en" ? en : Tlumaczenia.Daj(en, j); }

        public Mod() { Ustawienia.Wczytaj(); }

        public void OnEnabled()
        {
            Ustawienia.Wczytaj();
            HarmonyHelper.DoOnHarmonyReady(Teren.Zastosuj);
            HarmonyHelper.DoOnHarmonyReady(Profil.Zastosuj);
            HarmonyHelper.DoOnHarmonyReady(Mody.Zastosuj);
            HarmonyHelper.DoOnHarmonyReady(Etap.Zastosuj);
            HarmonyHelper.DoOnHarmonyReady(Krok.Zastosuj);
            HarmonyHelper.DoOnHarmonyReady(Pasek.Zastosuj);
            HarmonyHelper.DoOnHarmonyReady(SzybkieWyjscie.Zastosuj);
            Powitanie.PokazWMenu();
            Okienko.Utworz();
            Autotest.Utworz();
        }

        public void OnDisabled()
        {
            Powitanie.Usun();
            Okienko.Usun();
            if (HarmonyHelper.IsHarmonyInstalled) { Teren.Cofnij(); Klatka.Cofnij(); Mody.Cofnij(); Etap.Cofnij(); Krok.Cofnij(); Pasek.Cofnij(); SzybkieWyjscie.Cofnij(); }
        }

        public void OnSettingsUI(UIHelperBase helper)
        {
            try { OpcjeNerdTV(helper); return; }
            catch (Exception e) { Log.Info("opcje NerdTV – zwykłe opcje gry: " + e); }
            OpcjeGry(helper);
        }

        // Strona opcji w zielonym stylu NerdTV (_ModWspolne\WspolneOpcje.cs), układ liczony ręcznie.
        static void OpcjeNerdTV(UIHelperBase helper)
        {
            var s = new NerdTVWspolne.StronaOpcji(helper);
            s.Grupa(T("Wczytywanie miasta", "City loading"));
            s.Checkbox(T("Teren liczony na wielu rdzeniach", "Terrain computed on many cores"),
                Ustawienia.Teren, v => { Ustawienia.Teren = v; Ustawienia.Zapisz(); });
            s.Opis(T(
                "Przy wczytywaniu gra po kolei dopasowuje teren do budynków, dróg i stref w 81 kwadratach mapy (w dużym mieście ok. 20–25 s). Mod liczy te kwadraty jednocześnie na kilku rdzeniach, a wyniki zatwierdza w tej samej kolejności co gra – miasto jest identyczne co do bitu. Gdy coś nie pozwala liczyć równolegle (np. inny mod zmienia ten kod), mod sam wraca do zwykłego liczenia gry. Zmiana działa przy następnym wczytaniu.",
                "While loading, the game fits the terrain to buildings, roads and zones in the 81 map tiles one after another (about 20–25 s in a big city). The mod computes these tiles at the same time on several cores and commits the results in the same order as the game – the city is bit-for-bit identical. If something prevents parallel work (e.g. another mod changes this code), the mod falls back to the game's normal code by itself. Applies on the next load."));
            s.Checkbox(T("Szybszy pasek narzędzi przy wczytywaniu", "Faster toolbar build while loading"),
                Ustawienia.Pasek, v => { Ustawienia.Pasek = v; Ustawienia.Zapisz(); });
            s.Opis(T(
                "Pod koniec wczytywania gra buduje pasek narzędzi (drogi, strefy, usługi…) – ok. 100 zakładek, w każdej rząd przycisków filtrów. Gra po każdym dodanym przycisku od nowa układa cały rząd, a to lawinowo przelicza układ pozostałych przycisków: w dużym mieście z wieloma zasobami trwa to ok. 15 s. Mod wstrzymuje układanie na czas dodawania przycisków i układa rząd raz, tą samą metodą gry – pasek wygląda i działa tak samo (sprawdzone na wszystkich 105 panelach). Działa przy następnym wczytaniu.",
                "Near the end of loading the game builds the toolbar (roads, zones, services…) – about 100 tabs, each with a row of filter buttons. After every added button the game re-arranges the whole row, which cascades into recalculating the layout of all other buttons: in a big city with many assets this takes about 15 s. The mod pauses arranging while the buttons are added and arranges the row once, with the game's own method – the toolbar looks and works the same (checked on all 105 panels). Applies on the next load."));
            s.Checkbox(T("Okienko postępu przy wczytywaniu", "Progress window while loading"),
                Ustawienia.Okno, v => { Ustawienia.Okno = v; Ustawienia.Zapisz(); });
            s.Opis(T(
                "Małe okienko w prawym górnym rogu ekranu wczytywania pokazuje, co w tej chwili robi mod (ile kwadratów terenu policzono, na ilu rdzeniach, ile to trwało). Ekran Loading Screen Mod działa obok bez zmian. Nie wpływa na szybkość wczytywania.",
                "A small window in the top-right corner of the loading screen shows what the mod is doing (terrain tiles done, how many cores, how long it took). The Loading Screen Mod screen works next to it unchanged. Does not affect loading speed."));
            s.Checkbox(T("Pokaż mody, które wydłużają wczytywanie", "Show mods that slow down loading"),
                Ustawienia.Mody, v => { Ustawienia.Mody = v; Ustawienia.Zapisz(); });
            s.Opis(T(
                "Na samym końcu wczytywania gra uruchamia po kolei wszystkie mody (to chwila, gdy ekran wczytywania na kilka sekund staje). Mod mierzy, ile czasu zajmuje każdy z nich, i pokazuje najwolniejsze – na ekranie wczytywania i tutaj. Jeśli wolny mod jest Ci niepotrzebny, możesz go wyłączyć w Content Manager. Tylko pomiar – nie zmienia działania żadnego moda.",
                "At the very end of loading the game starts all mods one after another (the moment the loading screen stops for a few seconds). The mod measures how long each of them takes and shows the slowest – on the loading screen and here. If you don't need a slow mod, you can disable it in Content Manager. Measuring only – it doesn't change how any mod works."));
            s.Checkbox(T("Szybsze wychodzenie z gry", "Faster game exit"),
                Ustawienia.SzybkieWyjscie, v => { Ustawienia.SzybkieWyjscie = v; Ustawienia.Zapisz(); });
            s.Opis(T(
                "Przy wychodzeniu gra długo sprząta pamięć. Mod czeka, aż gra zwolni miasto i wyłączy mody, zapisuje ustawienia i od razu kończy grę – resztę sprząta system. Nie działa w trakcie zapisywania miasta. Działa od razu.",
                "On exit the game spends a long time cleaning up memory. The mod waits until the game unloads the city and disables the mods, saves the settings and ends the game at once – the system cleans up the rest. Not used while a city is being saved. Applies immediately."));
            bool czas = !string.IsNullOrEmpty(Rownolegle.Czas);
            if (czas || Mody.Gotowe)
            {
                s.Grupa(T("Ostatnie wczytanie", "Last load"));
                if (czas)
                    s.Tekst(T("Ostatnie wczytanie: teren ", "Last load: terrain ") + Rownolegle.Czas
                        + (Okienko.OstatnieWczytanie > 0f ? T("; całe wczytanie ", "; whole load ") + Okienko.OstatnieWczytanie.ToString("0.0") + " s" : ""));
                if (Mody.Gotowe)
                    s.Opis(T("Najwolniejsze mody na końcu wczytywania (razem ", "Slowest mods at the end of loading (total ") + Mody.Razem.ToString("0.0") + " s):\n" + Mody.Najwolniejsze(8), false);
            }
            s.Zakoncz();
        }

        // Zapasowe zwykłe opcje gry – gdy strona NerdTV się nie zbuduje.
        static void OpcjeGry(UIHelperBase helper)
        {
            var g = helper.AddGroup(T("Wczytywanie miasta", "City loading"));
            g.AddCheckbox(T("Teren liczony na wielu rdzeniach", "Terrain computed on many cores"),
                Ustawienia.Teren, v => { Ustawienia.Teren = v; Ustawienia.Zapisz(); });
            Opis(g, T(
                "Przy wczytywaniu gra po kolei dopasowuje teren do budynków, dróg i stref w 81 kwadratach mapy (w dużym mieście ok. 20–25 s). Mod liczy te kwadraty jednocześnie na kilku rdzeniach, a wyniki zatwierdza w tej samej kolejności co gra – miasto jest identyczne co do bitu. Gdy coś nie pozwala liczyć równolegle (np. inny mod zmienia ten kod), mod sam wraca do zwykłego liczenia gry. Zmiana działa przy następnym wczytaniu.",
                "While loading, the game fits the terrain to buildings, roads and zones in the 81 map tiles one after another (about 20–25 s in a big city). The mod computes these tiles at the same time on several cores and commits the results in the same order as the game – the city is bit-for-bit identical. If something prevents parallel work (e.g. another mod changes this code), the mod falls back to the game's normal code by itself. Applies on the next load."));
            g.AddCheckbox(T("Szybszy pasek narzędzi przy wczytywaniu", "Faster toolbar build while loading"),
                Ustawienia.Pasek, v => { Ustawienia.Pasek = v; Ustawienia.Zapisz(); });
            Opis(g, T(
                "Pod koniec wczytywania gra buduje pasek narzędzi (drogi, strefy, usługi…) – ok. 100 zakładek, w każdej rząd przycisków filtrów. Gra po każdym dodanym przycisku od nowa układa cały rząd, a to lawinowo przelicza układ pozostałych przycisków: w dużym mieście z wieloma zasobami trwa to ok. 15 s. Mod wstrzymuje układanie na czas dodawania przycisków i układa rząd raz, tą samą metodą gry – pasek wygląda i działa tak samo (sprawdzone na wszystkich 105 panelach). Działa przy następnym wczytaniu.",
                "Near the end of loading the game builds the toolbar (roads, zones, services…) – about 100 tabs, each with a row of filter buttons. After every added button the game re-arranges the whole row, which cascades into recalculating the layout of all other buttons: in a big city with many assets this takes about 15 s. The mod pauses arranging while the buttons are added and arranges the row once, with the game's own method – the toolbar looks and works the same (checked on all 105 panels). Applies on the next load."));
            g.AddCheckbox(T("Okienko postępu przy wczytywaniu", "Progress window while loading"),
                Ustawienia.Okno, v => { Ustawienia.Okno = v; Ustawienia.Zapisz(); });
            Opis(g, T(
                "Małe okienko w prawym górnym rogu ekranu wczytywania pokazuje, co w tej chwili robi mod (ile kwadratów terenu policzono, na ilu rdzeniach, ile to trwało). Ekran Loading Screen Mod działa obok bez zmian. Nie wpływa na szybkość wczytywania.",
                "A small window in the top-right corner of the loading screen shows what the mod is doing (terrain tiles done, how many cores, how long it took). The Loading Screen Mod screen works next to it unchanged. Does not affect loading speed."));
            g.AddCheckbox(T("Pokaż mody, które wydłużają wczytywanie", "Show mods that slow down loading"),
                Ustawienia.Mody, v => { Ustawienia.Mody = v; Ustawienia.Zapisz(); });
            Opis(g, T(
                "Na samym końcu wczytywania gra uruchamia po kolei wszystkie mody (to chwila, gdy ekran wczytywania na kilka sekund staje). Mod mierzy, ile czasu zajmuje każdy z nich, i pokazuje najwolniejsze – na ekranie wczytywania i tutaj. Jeśli wolny mod jest Ci niepotrzebny, możesz go wyłączyć w Content Manager. Tylko pomiar – nie zmienia działania żadnego moda.",
                "At the very end of loading the game starts all mods one after another (the moment the loading screen stops for a few seconds). The mod measures how long each of them takes and shows the slowest – on the loading screen and here. If you don't need a slow mod, you can disable it in Content Manager. Measuring only – it doesn't change how any mod works."));
            g.AddCheckbox(T("Szybsze wychodzenie z gry", "Faster game exit"),
                Ustawienia.SzybkieWyjscie, v => { Ustawienia.SzybkieWyjscie = v; Ustawienia.Zapisz(); });
            Opis(g, T(
                "Przy wychodzeniu gra długo sprząta pamięć. Mod czeka, aż gra zwolni miasto i wyłączy mody, zapisuje ustawienia i od razu kończy grę – resztę sprząta system. Nie działa w trakcie zapisywania miasta. Działa od razu.",
                "On exit the game spends a long time cleaning up memory. The mod waits until the game unloads the city and disables the mods, saves the settings and ends the game at once – the system cleans up the rest. Not used while a city is being saved. Applies immediately."));
            if (!string.IsNullOrEmpty(Rownolegle.Czas))
                Opis(g, T("Ostatnie wczytanie: teren ", "Last load: terrain ") + Rownolegle.Czas
                    + (Okienko.OstatnieWczytanie > 0f ? T("; całe wczytanie ", "; whole load ") + Okienko.OstatnieWczytanie.ToString("0.0") + " s" : ""));
            if (Mody.Gotowe)
                Opis(g, T("Najwolniejsze mody na końcu wczytywania (razem ", "Slowest mods at the end of loading (total ") + Mody.Razem.ToString("0.0") + " s):\n" + Mody.Najwolniejsze(8));
        }

        static void Opis(UIHelperBase g, string tekst)
        {
            try
            {
                var panel = (g as UIHelper)?.self as ColossalFramework.UI.UIComponent;
                if (panel == null) return;
                var l = panel.AddUIComponent<ColossalFramework.UI.UILabel>();
                l.autoSize = false; l.wordWrap = true; l.autoHeight = true;
                l.width = 680f; l.textScale = .8f; l.textColor = new Color32(185, 200, 185, 255);
                l.text = tekst;
            }
            catch { }
        }
    }
    internal static class Ustawienia
    {
        internal static bool Teren = true;
        internal static bool Klatka = true;  // więcej czasu na klatkę dla kolejki wczytywania
        internal static bool Okno = true;  // okienko postępu przy wczytywaniu
        internal static bool Mody = true;  // pomiar modów na końcu wczytywania
        internal static bool Pasek = true; // pasek narzędzi bez lawiny przeliczeń układu (Pasek.cs)
        internal static bool SzybkieWyjscie = true; // wyjście z gry bez długiego sprzątania (SzybkieWyjscie.cs)
        internal static string Autotest;  // autotest=<nazwa zapisu>: tylko dla dewelopera (Autotest.cs)
        internal static bool DiagUI;      // diagui=1: ciężki pomiar UI (tylko dewelopera)
        internal static bool Diag;        // diag=1 w pliku: sumy kafli i szczegóły w logu (pomoc przy zgłoszeniach)
        static bool wczytane;
        static string Plik => Path.Combine(DataLocation.localApplicationData, "Wczytywanie.txt");

        internal static void Wczytaj()
        {
            if (wczytane) return;
            wczytane = true;
            try
            {
                if (!File.Exists(Plik)) return;
                foreach (var l in File.ReadAllLines(Plik))
                {
                    var p = l.Split('=');
                    if (p.Length == 2 && p[0].Trim() == "teren") Teren = p[1].Trim() != "0";
                    if (p.Length == 2 && p[0].Trim() == "klatka") Klatka = p[1].Trim() != "0";
                    if (p.Length == 2 && p[0].Trim() == "okno") Okno = p[1].Trim() != "0";
                    if (p.Length == 2 && p[0].Trim() == "mody") Mody = p[1].Trim() != "0";
                    if (p.Length == 2 && p[0].Trim() == "pasek") Pasek = p[1].Trim() != "0";
                    if (p.Length == 2 && p[0].Trim() == "wyjscie") SzybkieWyjscie = p[1].Trim() != "0";
                    if (p.Length == 2 && p[0].Trim() == "diag") Diag = p[1].Trim() == "1";
                    if (p.Length == 2 && p[0].Trim() == "diagui") DiagUI = p[1].Trim() == "1";
                    if (p.Length == 2 && p[0].Trim() == "autotest") Autotest = p[1].Trim();
                }
            }
            catch (Exception e) { Debug.Log("[Wczytywanie] ustawienia: " + e.Message); }
        }

        internal static void Zapisz()
        {
            try { File.WriteAllText(Plik, "teren=" + (Teren ? "1" : "0") + "\nklatka=" + (Klatka ? "1" : "0") + "\nokno=" + (Okno ? "1" : "0") + "\nmody=" + (Mody ? "1" : "0") + "\npasek=" + (Pasek ? "1" : "0") + "\nwyjscie=" + (SzybkieWyjscie ? "1" : "0") + "\n" + (Diag ? "diag=1\n" : "") + (string.IsNullOrEmpty(Autotest) ? "" : "autotest=" + Autotest + "\n")); } catch { }
        }
    }

    internal static class Log
    {
        internal static void Info(string s) => Debug.Log("[Wczytywanie] " + s);
    }
}
