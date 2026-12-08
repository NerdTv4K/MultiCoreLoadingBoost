using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Wczytywanie
{
    // Co gra robi teraz na wątku głównym podczas wczytywania (zadanie z czoła kolejki LoadingManager) – do panelu.
    // Przed uruchomieniem modów (LoadLevelComplete → OnLevelLoaded wszystkich modów w JEDNEJ klatce, ekran wtedy stoi)
    // wstrzymujemy kolejkę o jedną klatkę, żeby panel zdążył narysować „Uruchamianie modów…” – ten napis zostaje
    // na ekranie przez cały przestój. Kolejność i działanie gry bez zmian (jedna klatka później, ~16 ms).
    internal static class Etap
    {
        private const string Id = "nerdtv.wczytywanie.etap";
        static readonly FieldInfo fKolejka = AccessTools.Field(typeof(LoadingManager), "m_mainThreadQueue");
        internal static volatile string Teraz;          // przyjazna nazwa etapu
        internal static volatile bool UruchamianieModow; // trwa / zaraz zacznie się OnLevelLoaded modów
        static bool wstrzymano;

        internal static void Zastosuj()
        {
            try
            {
                var h = new Harmony(Id);
                foreach (var m in typeof(LoadingManager).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                    if ((m.Name == "Update" || m.Name == "FpsBoosterUpdate") && m.GetParameters().Length == 0)
                        h.Patch(m, new HarmonyMethod(typeof(Etap), nameof(Przed)));
            }
            catch (Exception e) { Log.Info("etap: " + e.Message); }
        }

        internal static void Cofnij() { try { new Harmony(Id).UnpatchAll(Id); } catch { } }

        internal static void Zeruj() { Teraz = null; UruchamianieModow = false; wstrzymano = false; }

        static bool Przed(LoadingManager __instance)
        {
            if (!Okienko.WczytujeMiasto) return true;
            try
            {
                var q = fKolejka.GetValue(__instance) as Queue<IEnumerator>;
                if (q == null || q.Count == 0) return true;
                string typ = q.Peek().GetType().FullName ?? "";
                Teraz = Nazwa(typ);
                if (typ.Contains("LoadLevelComplete") || typ.Contains("CheckPolicies"))
                {
                    UruchamianieModow = true;
                    if (!wstrzymano && Ustawienia.Okno)
                    {
                        wstrzymano = true; return false;   // jedna klatka na narysowanie napisu
                    }
                }
            }
            catch { }
            return true;
        }

        static string Nazwa(string typ)
        {
            if (typ.Contains("LoadLevelComplete") || typ.Contains("CheckPolicies")) return Mod.T("Wczytywanie modów", "Loading mods");
            if (typ.Contains("InitializePrefabs"))
            {
                string kol = typ.Substring(0, Math.Max(0, typ.IndexOf("Collection", StringComparison.Ordinal)));
                kol = kol.Substring(kol.LastIndexOf('.') + 1);
                return Mod.T("Przygotowanie obiektów gry: ", "Preparing game objects: ") + Obiekty(kol);
            }
            if (typ.Contains("InitRenderData")) return Mod.T("Grafika budynków", "Building graphics");
            if (typ.Contains("UpdateTerrainPatch")) return Mod.T("Grafika terenu", "Terrain graphics");
            if (typ.Contains("UpdateRenderGroup")) return Mod.T("Grafika miasta", "City graphics");
            if (typ.Contains("LoadingScreenMod") || typ.Contains("AssetLoader")) return Mod.T("Zasoby z Warsztatu (Loading Screen Mod)", "Workshop assets (Loading Screen Mod)");
            if (typ.Contains("Removals")) return Mod.T("Loading Screen Mod: porządki", "Loading Screen Mod: cleanup");
            int plus = typ.IndexOf('+');
            string t = plus > 0 ? typ.Substring(0, plus) : typ;
            return t.Substring(t.LastIndexOf('.') + 1);
        }

        static string Obiekty(string kol)
        {
            switch (kol)
            {
                case "Building": return Mod.T("budynki", "buildings");
                case "Citizen": return Mod.T("mieszkańcy", "citizens");
                case "Prop": return Mod.T("rekwizyty", "props");
                case "Net": return Mod.T("drogi i sieci", "roads and networks");
                case "Event": return Mod.T("wydarzenia", "events");
                case "Tree": return Mod.T("drzewa", "trees");
                case "Vehicle": return Mod.T("pojazdy", "vehicles");
                case "Transport": return Mod.T("transport", "transport");
                default: return kol;
            }
        }
    }
}
