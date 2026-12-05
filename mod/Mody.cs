using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.Plugins;
using HarmonyLib;
using ICities;

namespace Wczytywanie
{
    // Raport „które mody wydłużają koniec wczytywania”: czas OnLevelLoaded każdego moda (gra woła je po kolei,
    // w jednej klatce – to ten przestój tuż przed końcem wczytywania). Tylko pomiar, nic nie zmienia w działaniu modów.
    internal static class Mody
    {
        private const string Id = "nerdtv.wczytywanie.mody";
        static readonly FieldInfo fRozszerzenia = AccessTools.Field(typeof(LoadingWrapper), "m_LoadingExtensions");
        static readonly HashSet<MethodBase> zalatane = new HashSet<MethodBase>();
        static readonly Dictionary<Assembly, long> naZestaw = new Dictionary<Assembly, long>();
        static long tWszystkie;

        internal struct Wpis { public string Nazwa; public float Sekundy; }
        internal static List<Wpis> Wynik = new List<Wpis>();   // posortowane od najwolniejszego (ostatnie wczytanie)
        internal static float Razem;                            // suma OnLevelLoaded wszystkich modów
        internal static bool Gotowe;

        internal static void Zastosuj()
        {
            try
            {
                new Harmony(Id).Patch(AccessTools.Method(typeof(LoadingWrapper), "OnLevelLoaded"),
                    new HarmonyMethod(typeof(Mody), nameof(Przed)), new HarmonyMethod(typeof(Mody), nameof(Po)));
            }
            catch (Exception e) { Log.Info("mody: " + e.Message); }
        }

        internal static void Cofnij() { try { new Harmony(Id).UnpatchAll(Id); } catch { } zalatane.Clear(); }

        // Nowe wczytanie: wynik poprzedniego zostaje do pokazania („ostatnio”), dopóki nie będzie nowego.
        internal static void Zeruj() { Gotowe = false; }

        // Przed wywołaniem OnLevelLoaded wszystkich modów: zakładamy stoper na OnLevelLoaded każdego typu rozszerzenia.
        static void Przed(LoadingWrapper __instance, out long __state)
        {
            naZestaw.Clear();
            if (Ustawienia.Mody)
            {
                try
                {
                    var h = new Harmony(Id);
                    if (fRozszerzenia.GetValue(__instance) is System.Collections.IEnumerable lista)
                        foreach (var r in lista)
                        {
                            var m = r?.GetType().GetMethod("OnLevelLoaded", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(LoadMode) }, null);
                            if (m == null || m.GetMethodBody() == null || !zalatane.Add(m)) continue;
                            try { h.Patch(m, new HarmonyMethod(typeof(Mody), nameof(Start)), new HarmonyMethod(typeof(Mody), nameof(Koniec))); } catch { }
                        }
                }
                catch (Exception e) { Log.Info("mody: " + e.Message); }
            }
            __state = Stopwatch.GetTimestamp();
        }

        static void Start(out long __state) => __state = Stopwatch.GetTimestamp();

        static void Koniec(object __instance, long __state)
        {
            if (!Ustawienia.Mody || __instance == null) return;
            long dt = Stopwatch.GetTimestamp() - __state;
            var a = __instance.GetType().Assembly;
            naZestaw.TryGetValue(a, out long t); naZestaw[a] = t + dt;
        }

        static void Po(long __state)
        {
            tWszystkie = Stopwatch.GetTimestamp() - __state;
            if (!Ustawienia.Mody) return;
            try
            {
                var nazwy = NazwyModow();
                var w = new List<Wpis>();
                foreach (var p in naZestaw)
                {
                    string n;
                    if (!nazwy.TryGetValue(p.Key, out n)) n = p.Key.GetName().Name;
                    w.Add(new Wpis { Nazwa = n, Sekundy = (float)(p.Value / (double)Stopwatch.Frequency) });
                }
                w.Sort((x, y) => y.Sekundy.CompareTo(x.Sekundy));
                Wynik = w;
                Razem = (float)(tWszystkie / (double)Stopwatch.Frequency);
                Gotowe = true;
                var sb = new System.Text.StringBuilder("koniec wczytywania (OnLevelLoaded modów): " + Razem.ToString("0.0") + " s; najwolniejsze:");
                for (int i = 0; i < w.Count && i < 10; i++) sb.Append(" ").Append(w[i].Nazwa).Append(" ").Append(w[i].Sekundy.ToString("0.00")).Append(" s;");
                Log.Info(sb.ToString());
            }
            catch (Exception e) { Log.Info("mody: " + e.Message); }
        }

        // „Nazwa – 1,6 s” dla n najwolniejszych (pomija mody poniżej 0,05 s).
        internal static string Najwolniejsze(int n)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Wynik.Count && i < n; i++)
            {
                if (Wynik[i].Sekundy < 0.05f) break;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(Wynik[i].Nazwa).Append(" – ").Append(Wynik[i].Sekundy.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append(" s");
            }
            return sb.Length > 0 ? sb.ToString() : Mod.T("żaden mod nie wydłuża końca wczytywania", "no mod slows down the end of loading");
        }

        // Nazwa moda z menedżera treści (IUserMod.Name) dla zestawu, w którym jest jego rozszerzenie wczytywania.
        internal static Dictionary<Assembly, string> NazwyModow()
        {
            var d = new Dictionary<Assembly, string>();
            try
            {
                foreach (PluginManager.PluginInfo p in Singleton<PluginManager>.instance.GetPluginsInfo())
                {
                    try
                    {
                        if (!p.isEnabled || p.userModInstance == null) continue;
                        var a = p.userModInstance.GetType().Assembly;
                        string n = (p.userModInstance as IUserMod)?.Name;
                        if (!string.IsNullOrEmpty(n) && !d.ContainsKey(a)) d[a] = n;
                    }
                    catch { }
                }
            }
            catch { }
            return d;
        }
    }
}
