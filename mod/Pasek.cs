using System;
using System.Reflection;
using ColossalFramework.UI;
using HarmonyLib;

namespace Wczytywanie
{
    // Pasek narzędzi gry (drogi, strefy, usługi…) budowany przy wczytywaniu: ok. 100 zakładek, w każdej panel filtrów
    // z ~60 przyciskami. Gra po KAŻDYM dodanym przycisku przestawia cały panel filtrów (AutoArrange), zmienia jego szerokość,
    // a to przelicza zakotwiczenia wszystkich przycisków i znów przestawia panel – lawina ~700 tys. przeliczeń, ok. 17 s
    // zatrzymania wątku gry pod koniec wczytywania (zmierzone na dużym mieście).
    // Poprawka: na czas dodawania przycisków (GeneratedScrollPanel.Awake) panel filtrów nie układa się sam, a po dodaniu
    // wszystkich gra układa go RAZ – tą samą metodą co zawsze. Wygląd i działanie paska bez zmian.
    internal static class Pasek
    {
        private const string Id = "nerdtv.wczytywanie.pasek";
        static readonly FieldInfo fAuto = AccessTools.Field(typeof(UIPanel), "m_AutoLayout");
        static readonly MethodInfo mUloz = AccessTools.Method(typeof(UIPanel), "AutoArrange");
        static bool zalozone;
        internal static int Ulozonych;

        internal static void Zastosuj()
        {
            if (!Ustawienia.Pasek || zalozone) return;
            try
            {
                if (fAuto == null || mUloz == null) { Log.Info("pasek: brak pól gry – bez zmian"); return; }
                var m = AccessTools.Method(typeof(GeneratedScrollPanel), "Awake");
                new Harmony(Id).Patch(m, new HarmonyMethod(typeof(Pasek), nameof(Przed)), new HarmonyMethod(typeof(Pasek), nameof(Po)),
                    finalizer: new HarmonyMethod(typeof(Pasek), nameof(Zawsze)));
                zalozone = true;
            }
            catch (Exception e) { Log.Info("pasek: " + e.Message); }
        }

        internal static void Cofnij()
        {
            try { if (zalozone) new Harmony(Id).UnpatchAll(Id); } catch { }
            zalozone = false;
        }

        static void Przed(GeneratedScrollPanel __instance, out UIPanel __state)
        {
            __state = null;
            try
            {
                var p = __instance.GetComponent<UIComponent>()?.Find<UIPanel>("FilterPanel");
                if (p != null && p.autoLayout) { fAuto.SetValue(p, false); __state = p; }
            }
            catch { __state = null; }
        }

        static void Po(UIPanel __state)
        {
            if (__state == null) return;
            Przywroc(__state);
            Ulozonych++;
        }

        // Także przy wyjątku w Awake – panel nigdy nie zostaje bez autoukładu.
        static Exception Zawsze(Exception __exception, UIPanel __state)
        {
            if (__exception != null && __state != null && !__state.autoLayout) Przywroc(__state);
            return __exception;
        }

        static void Przywroc(UIPanel p)
        {
            fAuto.SetValue(p, true);
            mUloz.Invoke(p, null);           // ułożenie raz, jak gra po ostatnim przycisku
            p.FitChildrenHorizontally();     // jak na końcu Awake w grze
        }
    }
}
