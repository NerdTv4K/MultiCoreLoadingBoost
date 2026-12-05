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
        internal const string Wersja = "1.0 TEST";
        public string Name => Nazwa + " " + Wersja;
        public string Description => T("Wspomaga Loading Screen Mod: szybsze wczytywanie miasta na wielu rdzeniach – miasto identyczne jak bez moda.", "Supports Loading Screen Mod: faster city loading on many CPU cores – the city is identical to loading without the mod.");

        internal static bool PL
        {
            get
            {
                try { var j = ColossalFramework.Globalization.LocaleManager.instance.language; return j != null && j.StartsWith("pl", StringComparison.OrdinalIgnoreCase); }
                catch { return false; }
            }
        }
        internal static string T(string pl, string en) => PL ? pl : en;

        public Mod() { Ustawienia.Wczytaj(); }

        public void OnEnabled()
        {
            Ustawienia.Wczytaj();
            HarmonyHelper.DoOnHarmonyReady(Teren.Zastosuj);
            HarmonyHelper.DoOnHarmonyReady(Profil.Zastosuj);
            HarmonyHelper.DoOnHarmonyReady(Mody.Zastosuj);
            HarmonyHelper.DoOnHarmonyReady(Etap.Zastosuj);
            HarmonyHelper.DoOnHarmonyReady(Krok.Zastosuj);
            Powitanie.PokazWMenu();
            Okienko.Utworz();
        }

        public void OnDisabled()
        {
            Powitanie.Usun();
            Okienko.Usun();
            if (HarmonyHelper.IsHarmonyInstalled) { Teren.Cofnij(); Klatka.Cofnij(); Mody.Cofnij(); Etap.Cofnij(); Krok.Cofnij(); }
        }

        public void OnSettingsUI(UIHelperBase helper)
        {
            var g = helper.AddGroup(T("Wczytywanie miasta", "City loading"));
            g.AddCheckbox(T("Teren liczony na wielu rdzeniach", "Terrain computed on many cores"),
                Ustawienia.Teren, v => { Ustawienia.Teren = v; Ustawienia.Zapisz(); });
            Opis(g, T(
                "Przy wczytywaniu gra po kolei dopasowuje teren do budynków, dróg i stref w 81 kwadratach mapy (w dużym mieście ok. 20–25 s). Mod liczy te kwadraty jednocześnie na kilku rdzeniach, a wyniki zatwierdza w tej samej kolejności co gra – miasto jest identyczne co do bitu. Gdy coś nie pozwala liczyć równolegle (np. inny mod zmienia ten kod), mod sam wraca do zwykłego liczenia gry. Zmiana działa przy następnym wczytaniu.",
                "While loading, the game fits the terrain to buildings, roads and zones in the 81 map tiles one after another (about 20–25 s in a big city). The mod computes these tiles at the same time on several cores and commits the results in the same order as the game – the city is bit-for-bit identical. If something prevents parallel work (e.g. another mod changes this code), the mod falls back to the game's normal code by itself. Applies on the next load."));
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
                    if (p.Length == 2 && p[0].Trim() == "diag") Diag = p[1].Trim() == "1";
                }
            }
            catch (Exception e) { Debug.Log("[Wczytywanie] ustawienia: " + e.Message); }
        }

        internal static void Zapisz()
        {
            try { File.WriteAllText(Plik, "teren=" + (Teren ? "1" : "0") + "\nklatka=" + (Klatka ? "1" : "0") + "\nokno=" + (Okno ? "1" : "0") + "\nmody=" + (Mody ? "1" : "0") + "\n" + (Diag ? "diag=1\n" : "")); } catch { }
        }
    }

    internal static class Log
    {
        internal static void Info(string s) => Debug.Log("[Wczytywanie] " + s);
    }
}
