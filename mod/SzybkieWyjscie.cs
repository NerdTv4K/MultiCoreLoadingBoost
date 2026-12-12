using System;
using System.Collections;
using System.Reflection;
using System.Runtime.InteropServices;
using ColossalFramework;
using ColossalFramework.Plugins;
using HarmonyLib;
using UnityEngine;

namespace Wczytywanie
{
    // Szybkie wyjście z gry. Po zwolnieniu miasta gra wyłącza kolejno mody, a potem Unity niszczy obiekt po obiekcie
    // i oddaje kilkanaście GB pamięci. System robi to samo od razu po zakończeniu procesu. Tu: gdy ostatni mod został
    // wyłączony (OnDisabled – tam mody zapisują ustawienia, a Limit Changer przywraca pliki DLL), robimy to, co gra
    // zrobiłaby jeszcze ważnego (OnReleased modów, zapis ustawień), i kończymy proces. Coś nie tak → zwykłe wyjście.
    internal sealed class SzybkieWyjscie : MonoBehaviour
    {
        const string Id = "nerdtv.wczytywanie.wyjscie";
        static GameObject obiekt;
        static bool wychodzimy;
        static int zostalo;
        static float start;
        static LoadingManager wczytywanie;
        static SimulationManager symulacja;
        static GameSettings ustawienia;

        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint kod);

        internal static void Zastosuj()
        {
            if (obiekt != null || Application.platform != RuntimePlatform.WindowsPlayer) return;
            try
            {
                var m = AccessTools.Method(typeof(PluginManager.PluginInfo), "Unload");
                if (m == null) return;
                var h = new Harmony(Id);
                h.Patch(m, prefix: new HarmonyMethod(typeof(SzybkieWyjscie), nameof(PrzedWylaczeniem)),
                    postfix: new HarmonyMethod(typeof(SzybkieWyjscie), nameof(PoWylaczeniu)));
                BezZdejmowaniaLatek(h);
                obiekt = new GameObject("WczytywanieSzybkieWyjscie");
                DontDestroyOnLoad(obiekt);
                obiekt.AddComponent<SzybkieWyjscie>();
            }
            catch (Exception e) { Log.Info("szybkie wyjście: " + e); }
        }

        internal static void Cofnij()
        {
            if (wychodzimy || obiekt == null) return;   // przy wychodzeniu łatka musi zostać do końca
            try { new Harmony(Id).UnpatchAll(Id); } catch { }
            Destroy(obiekt); obiekt = null;
        }

        void OnApplicationQuit()
        {
            try
            {
                wychodzimy = false;
                if (!Ustawienia.SzybkieWyjscie || SavePanel.isSaving) return;
                wczytywanie = Singleton<LoadingManager>.exists ? Singleton<LoadingManager>.instance : null;
                // Z miasta gra najpierw anuluje wyjście i zwalnia miasto – wtedy to jeszcze nie koniec.
                if (wczytywanie == null || wczytywanie.m_currentlyLoading || wczytywanie.m_loadingComplete || wczytywanie.m_applicationQuitting) return;
                symulacja = Singleton<SimulationManager>.exists ? Singleton<SimulationManager>.instance : null;
                ustawienia = Singleton<GameSettings>.exists ? Singleton<GameSettings>.instance : null;
                if (symulacja == null || ustawienia == null || !Singleton<PluginManager>.exists) return;
                var mody = AccessTools.Field(typeof(PluginManager), "m_Plugins")?.GetValue(Singleton<PluginManager>.instance) as IDictionary;
                if (mody == null || mody.Count == 0) return;
                zostalo = mody.Count;
                start = Time.realtimeSinceStartup;
                wychodzimy = true;
                Log.Info("szybkie wyjście: modów do wyłączenia " + zostalo);
            }
            catch (Exception e) { wychodzimy = false; Log.Info("szybkie wyjście: " + e); }
        }

        // Każdy mod przy wyłączaniu zdejmuje swoje łatki Harmony, a każde zdjęcie to przebudowa łatanej metody (10.12: 2900
        // przebudów, 11–12 s z 24 s wychodzenia). Proces zaraz się kończy, więc przy wychodzeniu łatki zostają.
        // Stary Harmony 1.x przechodzi przez te same metody (przekierowuje go mod Harmony).
        static void BezZdejmowaniaLatek(Harmony h)
        {
            try
            {
                h.Patch(AccessTools.Method(typeof(Harmony), "UnpatchAll", new[] { typeof(string) }),
                    prefix: new HarmonyMethod(typeof(SzybkieWyjscie), nameof(UnpatchAllPre)));
                foreach (var typy in new[] { new[] { typeof(HarmonyPatchType), typeof(string) }, new[] { typeof(MethodInfo) } })
                    h.Patch(AccessTools.Method(typeof(PatchProcessor), "Unpatch", typy),
                        prefix: new HarmonyMethod(typeof(SzybkieWyjscie), nameof(UnpatchPre)));
            }
            catch (Exception e) { Log.Info("szybkie wyjście, zdejmowanie łatek: " + e.Message); }
        }
        static int pominiete;
        static bool UnpatchAllPre() { if (!wychodzimy) return true; pominiete++; return false; }
        static bool UnpatchPre(PatchProcessor __instance, ref PatchProcessor __result)
        {
            if (!wychodzimy) return true;
            pominiete++; __result = __instance; return false;
        }

        static readonly System.Text.StringBuilder czasy = new System.Text.StringBuilder();
        static void PrzedWylaczeniem(out float __state) { __state = Time.realtimeSinceStartup; }

        static void PoWylaczeniu(PluginManager.PluginInfo __instance, float __state)
        {
            if (!wychodzimy) return;
            float t = Time.realtimeSinceStartup - __state;
            if (t > 0.2f) czasy.Append(' ').Append(__instance.name).Append(' ').Append(t.ToString("0.0")).Append(" s;");
            if (--zostalo > 0) return;
            try
            {
                if (SavePanel.isSaving) { Log.Info("szybkie wyjście: trwa zapis – zwykłe wyjście"); return; }
                // OnDestroy obu menedżerów jest bezpieczne przy ponownym wywołaniu; zniszczony już to zrobił.
                if (symulacja != null) Wywolaj(symulacja, "OnDestroy");
                if (wczytywanie != null) Wywolaj(wczytywanie, "OnDestroy");
                ustawienia.InternalSaveAll();
                Log.Info("szybkie wyjście: zakończenie po " + (Time.realtimeSinceStartup - start).ToString("0.0") + " s od zamknięcia miasta, pominięte zdejmowanie łatek " + pominiete + ", najdłuższe mody:" + czasy);
                TerminateProcess(GetCurrentProcess(), 0);
            }
            catch (Exception e) { Log.Info("szybkie wyjście – zwykłe wyjście: " + e); }
        }

        static void Wywolaj(object o, string nazwa)
        {
            o.GetType().GetMethod(nazwa, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(o, null);
        }
    }
}