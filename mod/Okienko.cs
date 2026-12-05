using System;
using System.Globalization;
using ColossalFramework;
using CitiesHarmony.API;
using HarmonyLib;
using UnityEngine;

namespace Wczytywanie
{
    // Panel na ekranie wczytywania: co w tej chwili robi nasz mod.
    // Wygląd i położenie dopasowane do paneli Loading Screen Mod (prawa kolumna, pod panelem „Wątek”),
    // rysowany przez IMGUI – nic w Loading Screen Mod nie zmieniamy.
    internal sealed class Okienko : MonoBehaviour
    {
        static GameObject obiekt;
        static Texture2D tlo, pasekTlo, pasek;
        static GUIStyle sNaglowek, sZnaczek, sEtykieta, sWartosc, sSzary;
        static int stylDla;

        // Widoczne tylko przy wczytywaniu miasta/edytora (LoadingManager.LoadLevel) – razem z ekranem Loading Screen Mod.
        // Start gry i menu też ustawiają m_currentlyLoading, więc samo to nie wystarcza.
        const string IdLatki = "nerdtv.wczytywanie.okienko";
        static volatile bool wczytujeMiasto;
        internal static bool WczytujeMiasto => wczytujeMiasto;
        static bool widzialWczytywanie;

        // Prawa kolumna LSMR (zmierzone na 2560×1440, w ułamkach ekranu).
        const float KolX = 0.7852f, KolW = 0.1953f, PodWatkiem = 0.520f;

        internal static void Utworz()
        {
            if (obiekt != null) return;
            obiekt = new GameObject("Wczytywanie.Okienko");
            DontDestroyOnLoad(obiekt);
            obiekt.AddComponent<Okienko>();
            HarmonyHelper.DoOnHarmonyReady(Lataj);
        }

        static void Lataj()
        {
            try
            {
                var h = new Harmony(IdLatki);
                var przed = new HarmonyMethod(typeof(Okienko), nameof(PrzedLoadLevel));
                foreach (var m in AccessTools.GetDeclaredMethods(typeof(LoadingManager)))
                    if (m.Name == "LoadLevel") h.Patch(m, prefix: przed);
            }
            catch (Exception e) { Log.Info("okienko: " + e.Message); }
        }

        static void PrzedLoadLevel()
        {
            wczytujeMiasto = true; widzialWczytywanie = false; grafStart = grafKoniec = 0f; startWczytania = Time.realtimeSinceStartup;
            Rownolegle.Stan = 0;
            Profil.Zeruj();
            Mody.Zeruj();
            Etap.Zeruj();
            Krok.Zeruj();
        }

        internal static void Usun()
        {
            if (obiekt != null) Destroy(obiekt);
            obiekt = null;
            wczytujeMiasto = false;
            try { if (HarmonyHelper.IsHarmonyInstalled) new Harmony(IdLatki).UnpatchAll(IdLatki); } catch { }
        }

        static bool Wczytuje()
        {
            // Ekran wczytywania (także Loading Screen Mod) trwa, dopóki gra wczytuje albo działa jej animacja wczytywania
            // – ta wyłącza się dopiero na samym końcu, razem z ekranem LSMR.
            try
            {
                if (!Singleton<LoadingManager>.exists) return false;
                var lm = Singleton<LoadingManager>.instance;
                if (lm.m_currentlyLoading) return true;
                var anim = lm.LoadingAnimationComponent;
                return anim != null && anim.enabled && anim.gameObject.activeInHierarchy;
            }
            catch { return false; }
        }

        void Update()
        {
            if (!wczytujeMiasto) return;
            bool teraz = Wczytuje();
            int g = Klatka.Grupy;
            // Etap grafiki idzie po terenie (RenderManager.UpdateData zeruje licznik grup) – wcześniej licznik ma starą wartość.
            if (g > 1 && grafStart <= 0f && (Rownolegle.Stan >= 2 || !Ustawienia.Teren)) grafStart = Time.realtimeSinceStartup;
            if (g >= 2025 && grafKoniec <= 0f) grafKoniec = Time.realtimeSinceStartup;
            if (teraz) widzialWczytywanie = true;
            else if (widzialWczytywanie)
            {
                wczytujeMiasto = false;
                if (grafStart > 0f && grafKoniec <= 0f) grafKoniec = Time.realtimeSinceStartup;
                OstatnieWczytanie = (float)(Time.realtimeSinceStartup - startWczytania);
                if (Ustawienia.Mody && Mody.Gotowe) wynikDo = Time.realtimeSinceStartup + WynikSekund;
                Log.Info("wczytanie miasta: " + S(OstatnieWczytanie) + "; teren " + (Rownolegle.Czas ?? "-")
                    + "; mody na końcu " + (Mody.Gotowe ? S(Mody.Razem) : "-"));
                Profil.Raport();
            }   // koniec wczytywania = znika razem z LSMR
        }

        static Texture2D Kolor(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c); t.Apply();
            return t;
        }

        static GUIStyle Styl(int rozmiar, Color c, FontStyle f)
        {
            var s = new GUIStyle(GUI.skin.label) { fontSize = rozmiar, fontStyle = f, wordWrap = true, richText = false, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
            s.normal.textColor = c;
            return s;
        }

        static void Przygotuj(int font)
        {
            if (tlo == null)
            {
                // Szablon NerdTV (zielony „miejski”), tło lekko przezroczyste jak panele LSMR.
                tlo = Kolor(new Color32(0x1f, 0x2a, 0x22, 230));          // #1f2a22
                ramka = Kolor(new Color32(0x3b, 0x6d, 0x11, 255));        // #3b6d11 (ramka i pasek nagłówka)
                znaczekTlo = Kolor(new Color32(0xea, 0xf3, 0xde, 255));   // #eaf3de
                pasekTlo = Kolor(new Color(0.20f, 0.25f, 0.18f, 1f));     // #33402f
                pasek = Kolor(new Color(0.592f, 0.769f, 0.349f, 1f));     // #97c459
            }
            if (stylDla == font && sNaglowek != null) return;
            stylDla = font;
            sNaglowek = Styl(font, new Color32(0xea, 0xf3, 0xde, 255), FontStyle.Bold);        // #eaf3de
            sNaglowek.alignment = TextAnchor.MiddleLeft; sNaglowek.wordWrap = false;
            sEtykieta = Styl(font, new Color32(0xea, 0xf3, 0xde, 255), FontStyle.Bold);
            sWartosc = Styl(font, new Color32(0x97, 0xc4, 0x59, 255), FontStyle.Bold);         // #97c459
            sSzary = Styl(font, new Color32(0xc0, 0xdd, 0x97, 255), FontStyle.Normal);         // #c0dd97
            sZnaczek = Styl(Mathf.RoundToInt(font * 0.75f), new Color32(0x27, 0x50, 0x0a, 255), FontStyle.Bold);   // #27500a na #eaf3de
            sZnaczek.alignment = TextAnchor.MiddleCenter; sZnaczek.wordWrap = false;
            sZamknij = Styl(font, new Color32(0xea, 0xf3, 0xde, 255), FontStyle.Bold);
            sZamknij.alignment = TextAnchor.MiddleCenter; sZamknij.wordWrap = false;
        }

        static Texture2D ramka, znaczekTlo;
        static GUIStyle sZamknij;

        // Okno w szablonie NerdTV: ramka 1 px, tło, zielony pasek nagłówka z nazwą i znaczkiem „NerdTV”. Zwraca wysokość nagłówka.
        static float Okno(float x, float y, float w, float H, float pad, float wiersz, bool zamknij)
        {
            GUI.DrawTexture(new Rect(x - 1, y - 1, w + 2, H + 2), ramka);
            GUI.DrawTexture(new Rect(x, y, w, H), tlo);
            float hn = Mathf.Round(wiersz * 1.5f);
            GUI.DrawTexture(new Rect(x, y, w, hn), ramka);
            GUI.Label(new Rect(x + pad, y, w - 2 * pad, hn), "Multi-Core Loading Boost", sNaglowek);
            float zw = Mathf.Round(sZnaczek.CalcSize(new GUIContent("NerdTV")).x + pad), zh = Mathf.Round(wiersz * 0.95f);
            float zx = x + w - pad - zw - (zamknij ? hn : 0f);
            GUI.DrawTexture(new Rect(zx, y + (hn - zh) / 2f, zw, zh), znaczekTlo);
            GUI.Label(new Rect(zx, y + (hn - zh) / 2f, zw, zh), "NerdTV", sZnaczek);
            if (zamknij && GUI.Button(new Rect(x + w - hn, y, hn, hn), "×", sZamknij)) wynikDo = 0f;
            return hn;
        }

        static string S(double s) => s.ToString("0.0", CultureInfo.InvariantCulture) + " s";

        void OnGUI()
        {
            if (!Ustawienia.Okno) return;
            if (!wczytujeMiasto)
            {
                // Po wczytaniu: krótkie podsumowanie (~10 s) – wynik pomiaru modów jest gotowy dopiero na samym końcu.
                if (Time.realtimeSinceStartup < wynikDo) try { RysujWynik(); } catch { }
                return;
            }
            try { Rysuj(); } catch { }
        }

        static float wynikDo;
        static bool pokazanoPostoj;
        const float WynikSekund = 10f;

        void RysujWynik()
        {
            float SW = Screen.width, SH = Screen.height;
            int font = Mathf.Max(11, Mathf.RoundToInt(SH * 0.0142f));
            Przygotuj(font);
            float w = Mathf.Max(SW * KolW, SW * 0.28f), x = Mathf.Round((SW - w) / 2f);   // na środku ekranu
            float pad = Mathf.Round(SH * 0.0085f), wiersz = Mathf.Round(font * 1.3f), sz = w - 2 * pad;
            string czasy = Mod.T("Wczytanie ", "Loading ") + S(OstatnieWczytanie) + (Rownolegle.Czas != null ? Mod.T(" · teren ", " · terrain ") + Rownolegle.Czas : "");
            string lista = Mody.Najwolniejsze(3);
            // Pierwszy krok symulacji po wczytaniu trwa kilka sekund – miasto wtedy stoi. Mówimy graczowi, że to normalne.
            if (!Krok.Ruszyla)
            {
                wynikDo = Mathf.Max(wynikDo, Time.realtimeSinceStartup + 3f);   // okienko czeka, aż symulacja ruszy
                lista += Mod.T("\n\nSymulacja ruszy za chwilę – gra dokańcza przygotowanie miasta…", "\n\nSimulation starts in a moment – the game is finishing preparing the city…");
                pokazanoPostoj = false;
            }
            else if (Krok.DlugoscPierwszego >= 1f)
            {
                if (!pokazanoPostoj) { pokazanoPostoj = true; wynikDo = Mathf.Max(wynikDo, Time.realtimeSinceStartup + WynikSekund); }
                // Po wczytaniu miasto stało – mówimy dlaczego (pomiar pierwszego kroku symulacji).
                lista += Mod.T("\n\nPo wczytaniu miasto stało ", "\n\nAfter loading the city was paused for ") + S(Krok.DlugoscPierwszego) + ":\n"
                    + Mod.T("grafika miasta (gra) – ", "city graphics (game) – ") + S(Krok.GrafikaSek);
                if (Krok.ZadaniaModu != null && Krok.ZadaniaSek >= 0.5f)
                    lista += "\n" + Krok.ZadaniaModu + " – " + S(Krok.ZadaniaSek) + Mod.T(" (" + Krok.ZadaniaIle + " zadań odłożonych na start)", " (" + Krok.ZadaniaIle + " tasks queued for start)");
            }
            float hl = sSzary.CalcHeight(new GUIContent(lista), sz);
            float H = Mathf.Round(wiersz * 1.5f) + pad + wiersz * 2f + hl + pad + Mathf.Round(font * 0.9f);
            float y = Mathf.Round(SH * 0.42f - H / 2f);
            float cy = y + Okno(x, y, w, H, pad, wiersz, true) + pad;
            GUI.Label(new Rect(x + pad, cy, sz, wiersz), czasy, sWartosc); cy += wiersz;
            GUI.Label(new Rect(x + pad, cy, sz, wiersz), Mod.T("Najwolniej uruchamiane mody:", "Slowest-starting mods:"), sEtykieta); cy += wiersz;
            GUI.Label(new Rect(x + pad, cy, sz, hl), lista, sSzary); cy += hl + Mathf.Round(font * 0.4f);
            // Pasek odliczania do zniknięcia.
            float hp = Mathf.Max(2f, Mathf.Round(font * 0.2f));
            float zostalo = Mathf.Clamp01((wynikDo - Time.realtimeSinceStartup) / WynikSekund);
            GUI.DrawTexture(new Rect(x + pad, cy, sz, hp), pasekTlo);
            GUI.DrawTexture(new Rect(x + pad, cy, sz * zostalo, hp), pasek);
        }

        // Czas etapu grafiki (od pierwszej wysłanej grupy do ostatniej) – liczony w Update.
        static float grafStart, grafKoniec, startWczytania;
        internal static float OstatnieWczytanie;   // całe wczytanie miasta (od LoadLevel do zniknięcia ekranu), sekundy

        void Rysuj()
        {
            float SW = Screen.width, SH = Screen.height;
            int font = Mathf.Max(11, Mathf.RoundToInt(SH * 0.0142f));
            Przygotuj(font);
            float x = SW * KolX, w = SW * KolW, y = SH * PodWatkiem;
            float pad = Mathf.Round(SH * 0.0085f), wiersz = Mathf.Round(font * 1.3f), sz = w - 2 * pad;

            // Sekcje jak w LSMR: etykieta (biała) + wartość (zielona) lub opis (szary) + pasek postępu.
            var sekcje = new[] { TerazSekcja(), Teren(), ModySekcja() };
            float H = Mathf.Round(wiersz * 1.5f) + pad;
            foreach (var s in sekcje) H += Wysokosc(s, sz, wiersz, font);
            H += pad - wiersz * 0.6f;

            float cy = y + Okno(x, y, w, H, pad, wiersz, false) + pad;
            foreach (var s in sekcje)
            {
                GUI.Label(new Rect(x + pad, cy, sz, wiersz), s.Etykieta, sEtykieta); cy += wiersz;
                if (s.Wartosc != null) { GUI.Label(new Rect(x + pad, cy, sz, wiersz), s.Wartosc, sWartosc); cy += wiersz; }
                if (s.Opis != null) { float h = sSzary.CalcHeight(new GUIContent(s.Opis), sz); GUI.Label(new Rect(x + pad, cy, sz, h), s.Opis, sSzary); cy += h; }
                if (s.Postep >= 0)
                {
                    float hp = Mathf.Max(3f, Mathf.Round(font * 0.3f));
                    cy += Mathf.Round(font * 0.3f);
                    GUI.DrawTexture(new Rect(x + pad, cy, sz, hp), pasekTlo);
                    GUI.DrawTexture(new Rect(x + pad, cy, sz * Mathf.Clamp01(s.Postep), hp), pasek);
                    cy += Mathf.Round(font * 0.6f);
                }
                cy += wiersz * 0.6f;
            }
        }

        sealed class Sekcja { public string Etykieta, Wartosc, Opis; public float Postep = -1f; }

        float Wysokosc(Sekcja s, float sz, float wiersz, int font)
            => wiersz + (s.Wartosc != null ? wiersz : 0f) + (s.Opis != null ? sSzary.CalcHeight(new GUIContent(s.Opis), sz) : 0f)
               + (s.Postep >= 0 ? Mathf.Round(font * 0.9f) : 0f) + wiersz * 0.6f;

        static Sekcja Teren()
        {
            var s = new Sekcja();
            int stan = Rownolegle.Stan;
            if (!Ustawienia.Teren) { s.Etykieta = Mod.T("Teren na wielu rdzeniach", "Terrain on many cores"); s.Opis = Mod.T("wyłączony w opcjach moda", "turned off in the mod options"); }
            else if (stan == 1)
            {
                int k = Rownolegle.Zatwierdzone;
                s.Postep = k / 81f;
                s.Etykieta = Mod.T("Teren", "Terrain") + " (" + Rownolegle.Watkow + Mod.T(" wątków)", " threads)");
                s.Wartosc = k + "/81 " + Mod.T("kwadratów", "tiles") + " · " + S(Rownolegle.Sekundy);
            }
            else if (stan == 2) { s.Postep = 1f; s.Etykieta = Mod.T("Teren gotowy", "Terrain done"); s.Wartosc = Rownolegle.Czas; }
            else if (stan == 3) { s.Etykieta = Mod.T("Teren: zwykły kod gry", "Terrain: game's normal code"); s.Opis = Rownolegle.Powod; }
            else { s.Etykieta = Mod.T("Teren na wielu rdzeniach", "Terrain on many cores"); s.Opis = Mod.T("czeka na swój etap…", "waiting for its step…"); }
            return s;
        }

        // Bieżący etap gry (wątek główny); przed uruchomieniem modów – zapowiedź przestoju ekranu.
        static Sekcja TerazSekcja()
        {
            var s = new Sekcja();
            if (Etap.UruchamianieModow && Mody.Gotowe)
            {
                s.Etykieta = Mod.T("Mody uruchomione", "Mods started");
                s.Wartosc = Mod.T("kończenie wczytywania…", "finishing loading…");
                return s;
            }
            if (Etap.UruchamianieModow)
            {
                s.Etykieta = Mod.T("Uruchamianie modów", "Starting mods");
                string ile = Mody.Wynik.Count > 0 ? Mod.T("ok. ", "about ") + S(Math.Max(1f, Mody.Razem)) : Mod.T("kilka sekund", "a few seconds");
                s.Opis = Mod.T("Gra uruchamia teraz po kolei wszystkie mody – ekran stanie na ", "The game is now starting all mods one by one – the screen will freeze for ")
                         + ile + Mod.T(". To normalne, wczytywanie trwa.", ". This is normal, loading continues.");
                return s;
            }
            s.Etykieta = Mod.T("Gra teraz", "Game is now");
            s.Wartosc = Etap.Teraz ?? Mod.T("wczytywanie zapisu…", "loading the save…");
            return s;
        }

        // Najwolniejsze mody na końcu wczytywania (OnLevelLoaded) – widać tuż przed zniknięciem ekranu i w opcjach moda.
        static Sekcja ModySekcja()
        {
            var s = new Sekcja { Etykieta = Mod.T("Najwolniej uruchamiane mody", "Slowest-starting mods") };
            if (!Ustawienia.Mody) { s.Opis = Mod.T("pomiar wyłączony w opcjach moda", "measuring turned off in the mod options"); return s; }
            if (Mody.Wynik.Count == 0) { s.Opis = Mod.T("Na końcu wczytywania gra uruchamia wszystkie mody (ekran na chwilę staje). Zmierzę, które trwają najdłużej – wynik pokaże się tu i w opcjach moda.", "At the end of loading the game starts all mods (the screen stops for a moment). I will measure which take longest – the result shows here and in the mod options."); return s; }
            s.Wartosc = (Mody.Gotowe ? Mod.T("razem ", "total ") : Mod.T("przy ostatnim wczytaniu ", "last load ")) + S(Mody.Razem);
            s.Opis = Mody.Najwolniejsze(3) + "\n" + Mod.T("Tyle wydłużają wczytywanie. Nieużywane możesz wyłączyć.", "This is how much they add to loading. You can disable unused ones.");
            return s;
        }
    }
}