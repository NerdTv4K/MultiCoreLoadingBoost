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
            wczytujeMiasto = true; widzialWczytywanie = false; wysTresci = 0f; grafStart = grafKoniec = 0f; startWczytania = Time.realtimeSinceStartup;
            Rownolegle.Stan = 0;
            Profil.Zeruj();
            Mody.Zeruj();
            Etap.Zeruj();
            Krok.Zeruj();
            Wczytywanie.Teren.Zaloz();   // łatki terenu tylko na czas wczytywania (zdejmowane w Update po końcu wczytywania)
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
            // Wczytywanie się nie zaczęło (inny mod zatrzymał LoadLevel, np. Limit Changer przy zapisie wymagającym
            // wyłączonego limitu): gra od razu ustawia m_currentlyLoading, więc po 3 s bez wczytywania chowamy okienko.
            else if (!widzialWczytywanie && Time.realtimeSinceStartup - startWczytania > 3f)
            {
                wczytujeMiasto = false;
                Wczytywanie.Teren.Cofnij();
                Log.Info("wczytywanie nie wystartowało (LoadLevel zatrzymany przez inny mod) – okienko schowane");
            }
            else if (widzialWczytywanie)
            {
                wczytujeMiasto = false;
                Wczytywanie.Teren.Cofnij();   // gra po wczytaniu działa na czystym kodzie terenu (Move It, edycja dróg)
                if (grafStart > 0f && grafKoniec <= 0f) grafKoniec = Time.realtimeSinceStartup;
                OstatnieWczytanie = (float)(Time.realtimeSinceStartup - startWczytania);
                if (Ustawienia.Mody && Mody.Gotowe) wynikDo = Time.realtimeSinceStartup + WynikSekund;
                Log.Info("wczytanie miasta: " + S(OstatnieWczytanie) + "; teren " + (Rownolegle.Czas ?? "-")
                    + "; mody na końcu " + (Mody.Gotowe ? S(Mody.Razem) : "-"));
                Profil.Raport();
            }   // koniec wczytywania = znika razem z LSMR
        }

        // ── Wygląd: ten sam co okna Limit Changera i Multi-Core Simulation Boost (UIPanel gry) ──
        // Tamte okna to panele interfejsu gry (sprite „GenericPanelWhite” z zaokrąglonymi rogami, czcionka gry,
        // nagłówek 44, znaczek 62×20, przycisk „buttonclose” 32, stopka 24 – w jednostkach interfejsu 1080p).
        // Tu rysujemy IMGUI (interfejs gry przy wczytywaniu nie działa), ale tymi samymi spritami z atlasu gry,
        // czcionką gry i w tych samych wymiarach przeskalowanych do ekranu – więc wygląda tak samo.
        // Kolory: biała tekstura zabarwiona GUI.color (kolor wierzchołków nie przechodzi przez krzywą gamma,
        // inaczej niż kolorowa tekstura – stąd wcześniej ciemniejszy nagłówek #0b2700 zamiast #3b6d11).
        static readonly Color32 Zielony = new Color32(151, 196, 89, 255);      // #97c459
        static readonly Color32 KolorSekcji = new Color32(192, 221, 151, 255); // #c0dd97
        static readonly Color32 KolorOpisu = new Color32(234, 243, 222, 255);  // #eaf3de
        static readonly Color32 TloOkna = new Color32(31, 42, 34, 255);        // #1f2a22
        static readonly Color32 TloNaglowka = new Color32(59, 109, 17, 255);   // #3b6d11
        static readonly Color32 TloStopki = new Color32(24, 33, 26, 255);      // #18211a
        static readonly Color32 TekstZnaczka = new Color32(39, 80, 10, 255);   // #27500a
        static readonly Color32 TloPaska = new Color32(51, 64, 47, 255);       // #33402f

        static ColossalFramework.UI.UITextureAtlas atlas;
        static Font czcionka;
        static float nastepneSzukanie;

        // Atlas i czcionka gry – szukane raz na sekundę, aż się znajdą (są wczytane od menu głównego).
        static void SzukajZasobow()
        {
            if ((atlas != null && czcionka != null) || Time.realtimeSinceStartup < nastepneSzukanie) return;
            nastepneSzukanie = Time.realtimeSinceStartup + 1f;
            try
            {
                if (atlas == null)
                {
                    var v = ColossalFramework.UI.UIView.GetAView();
                    if (v != null && v.defaultAtlas != null && v.defaultAtlas["GenericPanelWhite"] != null) atlas = v.defaultAtlas;
                    else foreach (var a in Resources.FindObjectsOfTypeAll<ColossalFramework.UI.UITextureAtlas>())
                        if (a != null && a.texture != null && a["GenericPanelWhite"] != null && a["buttonclose"] != null) { atlas = a; break; }
                }
                if (czcionka == null)
                {
                    // Etykiety LC i MCSB (UILabel) używają półgrubej czcionki gry „OpenSans-Semibold”.
                    foreach (var f in Resources.FindObjectsOfTypeAll<Font>())
                        if (f != null && f.name == "OpenSans-Semibold") { czcionka = f; break; }
                    var v = ColossalFramework.UI.UIView.GetAView();
                    if (czcionka == null && v != null && v.defaultFont is ColossalFramework.UI.UIDynamicFont df && df.baseFont != null) czcionka = df.baseFont;
                    if (czcionka != null) stylDla = 0;   // przebuduj style z czcionką gry
                }
            }
            catch { }
        }

        static GUIStyle Styl(int rozmiar, Color c)
        {
            var s = new GUIStyle(GUI.skin.label) { fontSize = rozmiar, fontStyle = FontStyle.Normal, wordWrap = true, richText = false, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
            if (czcionka != null) s.font = czcionka;
            s.normal.textColor = c;
            return s;
        }

        // Skala interfejsu gry: wymiary okien są w jednostkach ekranu 1080p.
        static float Sk => Screen.height / 1080f;
        static int Rozmiar(float skala) => Mathf.Max(9, Mathf.RoundToInt(16f * skala * Sk));   // czcionka gry: 16 × textScale

        static void Przygotuj(int _)
        {
            SzukajZasobow();
            int klucz = Screen.height * 2 + (czcionka != null ? 1 : 0);
            if (stylDla == klucz && sNaglowek != null) return;
            stylDla = klucz;
            sNaglowek = Styl(Rozmiar(1.15f), KolorOpisu); sNaglowek.alignment = TextAnchor.MiddleLeft; sNaglowek.wordWrap = false;
            sEtykieta = Styl(Rozmiar(.8f), KolorSekcji);                // nagłówek sekcji jak w MCSB
            sWartosc = Styl(Rozmiar(.85f), Zielony);
            sSzary = Styl(Rozmiar(.85f), KolorOpisu);                   // zwykły opis jak w MCSB
            sZnaczek = Styl(Rozmiar(.75f), TekstZnaczka); sZnaczek.alignment = TextAnchor.MiddleCenter; sZnaczek.wordWrap = false;
            sStopka = Styl(Rozmiar(.75f), KolorSekcji); sStopka.alignment = TextAnchor.MiddleLeft; sStopka.wordWrap = false;
        }

        static GUIStyle sStopka;

        // Panel jak UIPanel z backgroundSprite „GenericPanelWhite” i kolorem: 9-częściowy sprite z atlasu gry (zaokrąglone rogi).
        static void Panel(Rect r, Color32 kolor)
        {
            var stary = GUI.color;
            GUI.color = kolor;
            var sp = atlas != null ? atlas["GenericPanelWhite"] : null;
            if (sp == null || atlas.texture == null) { GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = stary; return; }
            var t = atlas.texture; var reg = sp.region; var b = sp.border;
            float tw = t.width, th = t.height, s = Sk;
            float L = Mathf.Min(b.left * s, r.width / 2f), R = Mathf.Min(b.right * s, r.width / 2f), T = Mathf.Min(b.top * s, r.height / 2f), B = Mathf.Min(b.bottom * s, r.height / 2f);
            float[] xs = { r.x, r.x + L, r.xMax - R, r.xMax }, ys = { r.y, r.y + T, r.yMax - B, r.yMax };
            float[] us = { reg.x, reg.x + b.left / tw, reg.xMax - b.right / tw, reg.xMax };
            float[] vs = { reg.yMax, reg.yMax - b.top / th, reg.y + b.bottom / th, reg.y };   // od góry ekranu (UV rośnie w górę)
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    var poz = new Rect(xs[i], ys[j], xs[i + 1] - xs[i], ys[j + 1] - ys[j]);
                    if (poz.width <= 0f || poz.height <= 0f) continue;
                    GUI.DrawTextureWithTexCoords(poz, t, new Rect(us[i], vs[j + 1], us[i + 1] - us[i], vs[j] - vs[j + 1]));
                }
            GUI.color = stary;
        }

        static bool Sprite(Rect r, string nazwa)
        {
            var sp = atlas != null ? atlas[nazwa] : null;
            if (sp == null || atlas.texture == null) return false;
            GUI.DrawTextureWithTexCoords(r, atlas.texture, sp.region);
            return true;
        }

        // Wymiary wspólne z MCSB (jednostki 1080p).
        const float WysNaglowka = 44f, WysStopki = 24f, Margines = 16f;
        static float Pad => Mathf.Round(Margines * Sk);
        static float Wiersz => Mathf.Round(22f * Sk);
        static float NaglowekH => Mathf.Round(WysNaglowka * Sk);
        static float StopkaH => Mathf.Round(WysStopki * Sk);

        // Okno w szablonie NerdTV: tło, zielony nagłówek z nazwą i znaczkiem „NerdTV”, przycisk zamknięcia i stopka z wersją.
        // H = cała wysokość (ze stopką). Zwraca wysokość nagłówka.
        static float Okno(float x, float y, float w, float H, bool zamknij)
        {
            float s = Sk, hn = NaglowekH;
            Panel(new Rect(x, y, w, H), TloOkna);
            Panel(new Rect(x, y, w, hn), TloNaglowka);
            GUI.Label(new Rect(x + Pad, y, w - 2 * Pad, hn), "Multi-Core Loading Boost", sNaglowek);
            var zn = new Rect(x + w - Mathf.Round((zamknij ? 112f : 78f) * s), y + Mathf.Round(12f * s), Mathf.Round(62f * s), Mathf.Round(20f * s));
            Panel(zn, KolorOpisu);
            GUI.Label(zn, "NerdTV", sZnaczek);
            if (zamknij)
            {
                var zr = new Rect(x + w - Mathf.Round(40f * s), y + Mathf.Round(6f * s), Mathf.Round(32f * s), Mathf.Round(32f * s));
                bool nad = zr.Contains(Event.current.mousePosition);
                if (!Sprite(zr, nad ? "buttonclosehover" : "buttonclose")) GUI.Label(zr, "×", sNaglowek);
                if (GUI.Button(zr, GUIContent.none, GUIStyle.none)) wynikDo = 0f;
            }
            var st = new Rect(x, y + H - StopkaH, w, StopkaH);
            Panel(st, TloStopki);
            GUI.Label(new Rect(st.x + Pad, st.y, st.width - 2 * Pad, st.height), "v" + Mod.Wersja + " · " + Mod.T("ekran wczytywania", "loading screen"), sStopka);
            return hn;
        }

        static void Pasek(float x, float y, float w, float h, float postep)
        {
            Panel(new Rect(x, y, w, h), TloPaska);
            if (postep > 0f) Panel(new Rect(x, y, Mathf.Max(h, w * Mathf.Clamp01(postep)), h), Zielony);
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

        static float wynikDo, wysTresci;
        // Jedno odliczanie od końca wczytywania, bez zatrzymywania i bez resetu. 20 s, bo miasto po wczytaniu potrafi
        // stać ~10 s – informacja o postoju musi zdążyć się pokazać i dać się przeczytać.
        const float WynikSekund = 20f;

        void RysujWynik()
        {
            float SW = Screen.width, SH = Screen.height;
            int font = Mathf.Max(11, Mathf.RoundToInt(SH * 0.0142f));
            Przygotuj(font);
            float w = Mathf.Max(SW * KolW, SW * 0.28f), x = Mathf.Round((SW - w) / 2f);   // na środku ekranu
            float pad = Pad, wiersz = Wiersz, sz = w - 2 * pad;
            string czasy = Mod.T("Wczytanie ", "Loading ") + S(OstatnieWczytanie) + (Rownolegle.Czas != null ? Mod.T(" · teren ", " · terrain ") + Rownolegle.Czas : "");
            string lista = Mody.Najwolniejsze(3);
            // Miejsce na informację o postoju (3 wiersze) rezerwujemy od początku – okienko nie rośnie, gdy ona dochodzi.
            string zapas = lista + "\n\n" + Mod.T("Po wczytaniu miasto stało 00.0 s:", "After loading the city was paused for 00.0 s:")
                + "\n" + Mod.T("grafika miasta (gra) – 0.0 s", "city graphics (game) – 0.0 s") + "\nX";
            // Pierwszy krok symulacji po wczytaniu trwa kilka sekund – miasto wtedy stoi. Mówimy graczowi, że to normalne.
            if (!Krok.Ruszyla)
            {
                lista += Mod.T("\n\nSymulacja ruszy za chwilę – gra dokańcza przygotowanie miasta…", "\n\nSimulation starts in a moment – the game is finishing preparing the city…");
            }
            else if (Krok.DlugoscPierwszego >= 1f)
            {
                // Po wczytaniu miasto stało – mówimy dlaczego (pomiar pierwszego kroku symulacji).
                lista += Mod.T("\n\nPo wczytaniu miasto stało ", "\n\nAfter loading the city was paused for ") + S(Krok.DlugoscPierwszego) + ":\n"
                    + Mod.T("grafika miasta (gra) – ", "city graphics (game) – ") + S(Krok.GrafikaSek);
                if (Krok.ZadaniaModu != null && Krok.ZadaniaSek >= 0.5f)
                    lista += "\n" + Krok.ZadaniaModu + " – " + S(Krok.ZadaniaSek) + string.Format(Mod.T(" ({0} zadań odłożonych na start)", " ({0} tasks queued for start)"), Krok.ZadaniaIle);
            }
            // Wysokość treści tylko rośnie (od początku z zapasem) – okienko ma stały rozmiar przez całe odliczanie.
            float hl = Mathf.Max(wysTresci, sSzary.CalcHeight(new GUIContent(lista), sz), sSzary.CalcHeight(new GUIContent(zapas), sz));
            wysTresci = hl;
            float hp = Mathf.Round(12f * Sk);
            float H = NaglowekH + Mathf.Round(10f * Sk) + wiersz * 2f + hl + Mathf.Round(8f * Sk) + hp + Mathf.Round(12f * Sk) + StopkaH;
            float y = Mathf.Round(SH * 0.42f - H / 2f);
            float cy = y + Okno(x, y, w, H, true) + Mathf.Round(10f * Sk);
            GUI.Label(new Rect(x + pad, cy, sz, wiersz), czasy, sWartosc); cy += wiersz;
            GUI.Label(new Rect(x + pad, cy, sz, wiersz), Mod.T("Najwolniej uruchamiane mody:", "Slowest-starting mods:"), sEtykieta); cy += wiersz;
            GUI.Label(new Rect(x + pad, cy, sz, hl), lista, sSzary); cy += hl + Mathf.Round(8f * Sk);
            // Pasek odliczania do zniknięcia (jak paski w MCSB: 12 px, tło #33402f, wypełnienie #97c459).
            float zostalo = Mathf.Clamp01((wynikDo - Time.realtimeSinceStartup) / WynikSekund);
            Pasek(x + pad, cy, sz, hp, zostalo);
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
            float pad = Pad, wiersz = Wiersz, sz = w - 2 * pad;

            // Sekcje jak w LSMR: etykieta (biała) + wartość (zielona) lub opis (szary) + pasek postępu.
            var sekcje = new[] { TerazSekcja(), Teren(), ModySekcja() };
            float H = NaglowekH + Mathf.Round(10f * Sk);
            foreach (var s in sekcje) H += Wysokosc(s, sz, wiersz, font);
            H += StopkaH;

            float cy = y + Okno(x, y, w, H, false) + Mathf.Round(10f * Sk);
            foreach (var s in sekcje)
            {
                GUI.Label(new Rect(x + pad, cy, sz, wiersz), s.Etykieta, sEtykieta); cy += wiersz;
                if (s.Wartosc != null) { GUI.Label(new Rect(x + pad, cy, sz, wiersz), s.Wartosc, sWartosc); cy += wiersz; }
                if (s.Opis != null) { float h = sSzary.CalcHeight(new GUIContent(s.Opis), sz); GUI.Label(new Rect(x + pad, cy, sz, h), s.Opis, sSzary); cy += h; }
                if (s.Postep >= 0)
                {
                    float hp = Mathf.Round(12f * Sk);
                    cy += Mathf.Round(4f * Sk);
                    Pasek(x + pad, cy, sz, hp, s.Postep);
                    cy += hp;
                }
                cy += Mathf.Round(10f * Sk);
            }
        }

        sealed class Sekcja { public string Etykieta, Wartosc, Opis; public float Postep = -1f; }

        float Wysokosc(Sekcja s, float sz, float wiersz, int font)
            => wiersz + (s.Wartosc != null ? wiersz : 0f) + (s.Opis != null ? sSzary.CalcHeight(new GUIContent(s.Opis), sz) : 0f)
               + (s.Postep >= 0 ? Mathf.Round(4f * Sk) + Mathf.Round(12f * Sk) : 0f) + Mathf.Round(10f * Sk);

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
                s.Etykieta = Mod.T("Wczytywanie modów", "Loading mods");
                s.Opis = Mod.T("Gra uruchamia teraz po kolei wszystkie mody. To może potrwać kilka sekund, a obraz w tym czasie stoi – gra się nie zawiesiła.",
                               "The game is now starting all mods one by one. This may take a few seconds and the picture stands still meanwhile – the game has not frozen.");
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