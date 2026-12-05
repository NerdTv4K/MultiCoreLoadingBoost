using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;

namespace Wczytywanie
{
    // Pierwsze kroki symulacji po wczytaniu: zaraz po wczytaniu miasto stoi kilka sekund, bo pierwszy krok jest bardzo długi.
    // Tu tylko mierzymy (rozbicie w output_log) i dajemy znać okienku, kiedy symulacja ruszyła. Nic nie zmienia w grze.
    internal static class Krok
    {
        private const string Id = "nerdtv.wczytywanie.krok";
        internal static volatile bool Ruszyla;      // pierwszy krok po wczytaniu się skończył
        internal static volatile float DlugoscPierwszego; // s
        internal static volatile string ZadaniaModu;        // mod, którego zadania czekały w kolejce (np. Find It!)
        internal static volatile int ZadaniaIle;
        internal static volatile float ZadaniaSek, GrafikaSek;   // czas zadań przed tickiem / grafiki miasta w pierwszym kroku
        static int mierzone;                        // ile kroków po wczytaniu jeszcze mierzyć
        static volatile bool wKroku;               // też na wątkach roboczych Wątków (menedżery równolegle)
        static long tKrok, tAkcje, tWatki, t0, t1, t2, tp;
        static readonly Dictionary<string, long> menedzery = new Dictionary<string, long>();
        static readonly Dictionary<string, long> akcje = new Dictionary<string, long>();

        internal static void Zastosuj()
        {
            try
            {
                var h = new Harmony(Id);
                var start = new HarmonyMethod(typeof(Krok), nameof(Start));
                h.Patch(AccessTools.Method(typeof(SimulationManager), "SimulationStep"), new HarmonyMethod(typeof(Krok), nameof(PrzedKrokiem)) { priority = Priority.First + 1 }, new HarmonyMethod(typeof(Krok), nameof(PoKroku)) { priority = Priority.Last - 1 });
                h.Patch(AccessTools.Method(typeof(SimulationManager), "SimulationStep"), new HarmonyMethod(typeof(Krok), nameof(PoPrefiksach)) { priority = Priority.Last - 1 });
                h.Patch(AccessTools.Method(typeof(ThreadingWrapper), "OnBeforeSimulationTick"), new HarmonyMethod(typeof(Krok), nameof(WejscieTick)) { priority = Priority.First + 1 });
                h.Patch(AccessTools.Method(typeof(ThreadingWrapper), "OnAfterSimulationTick"), null, new HarmonyMethod(typeof(Krok), nameof(WyjscieTick)) { priority = Priority.Last - 1 });
                // Każdy menedżer gry osobno (SimulationStepImpl). TerrainModify NIE – to kod liczony równolegle przez Teren.
                var koniecM = new HarmonyMethod(typeof(Krok), nameof(KoniecMenedzera));
                foreach (var t in typeof(SimulationManager).Assembly.GetTypes())
                {
                    if (t.IsAbstract || t.IsGenericTypeDefinition || !typeof(ISimulationManager).IsAssignableFrom(t)) continue;
                    var m = t.GetMethod("SimulationStepImpl", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                    if (m != null) try { h.Patch(m, start, koniecM); } catch { }
                }
                foreach (var n in new[] { "OnBeforeSimulationTick", "OnBeforeSimulationFrame", "OnAfterSimulationFrame", "OnAfterSimulationTick" })
                    h.Patch(AccessTools.Method(typeof(ThreadingWrapper), n), start, new HarmonyMethod(typeof(Krok), nameof(KoniecWatkow)));
                // Zadania odłożone do wątku symulacji (SimulationManager.AddAction) – wszystkie konkretne Execute.
                foreach (var t in new[] { typeof(AsyncTask), typeof(AsyncTaskWrapper) })
                {
                    var m = AccessTools.Method(t, "Execute");
                    if (m != null && !m.IsAbstract) h.Patch(m, start, new HarmonyMethod(typeof(Krok), nameof(KoniecAkcji)));
                }
            }
            catch (Exception e) { Log.Info("krok: " + e.Message); }
        }

        internal static void Cofnij() { try { new Harmony(Id).UnpatchAll(Id); } catch { } }

        internal static void Zeruj() { Ruszyla = false; DlugoscPierwszego = 0f; mierzone = 3; ZadaniaModu = null; ZadaniaIle = 0; ZadaniaSek = GrafikaSek = 0f; }

        static void Start(out long __state) => __state = Stopwatch.GetTimestamp();

        static void PrzedKrokiem(out long __state)
        {
            __state = Stopwatch.GetTimestamp();
            wKroku = mierzone > 0 && StanGry.LoadingKoniec;
            if (wKroku) { kolejka = Kolejka(); t0 = __state; t1 = t2 = tp = 0; tAkcje = tWatki = 0; akcje.Clear(); menedzery.Clear(); }
        }

        static void PoKroku(long __state)
        {
            if (!wKroku) return;
            wKroku = false;
            long t3 = Stopwatch.GetTimestamp();
            tKrok = t3 - __state;
            mierzone--;
            if (!Ruszyla)
            {
                if (t1 > 0 && tp > 0) ZadaniaSek = (float)S(t1 - tp);
                long g; lock (menedzery) menedzery.TryGetValue("RenderManager", out g); GrafikaSek = (float)S(g);
                DlugoscPierwszego = (float)S(tKrok);
                Ruszyla = true;
            }
            if (S(tKrok) < 0.2) return;
            var sb = new System.Text.StringBuilder();
            sb.Append("krok symulacji po wczytaniu: ").Append(S(tKrok).ToString("0.00")).Append(" s = zadania modów/gry ").Append(S(tAkcje).ToString("0.00"))
              .Append(" s, rozszerzenia wątków modów ").Append(S(tWatki).ToString("0.00")).Append(" s");
            long suma = tAkcje + tWatki;
            List<KeyValuePair<string, long>> lm; lock (menedzery) lm = new List<KeyValuePair<string, long>>(menedzery);
            lm.Sort((a, b) => b.Value.CompareTo(a.Value));
            foreach (var kv in lm) { suma += kv.Value; if (S(kv.Value) >= 0.05) sb.Append(", ").Append(kv.Key).Append(" ").Append(S(kv.Value).ToString("0.00")).Append(" s"); }
            if (t1 > 0 && t2 > 0) sb.Append(" | odcinki: prefiksy modów ").Append(S(tp - t0).ToString("0.00")).Append(" s, gra przed tickiem (zadania, blokady) ").Append(S(t1 - tp).ToString("0.00")).Append(" s, tick (menedżery) ").Append(S(t2 - t1).ToString("0.00")).Append(" s, po ticku ").Append(S(t3 - t2).ToString("0.00")).Append(" s");
            sb.Append(" | menedżery mogą iść równolegle").Append(", reszta ").Append(S(tKrok - suma).ToString("0.00")).Append(" s");
            var l = new List<KeyValuePair<string, long>>(akcje);
            l.Sort((a, b) => b.Value.CompareTo(a.Value));
            for (int i = 0; i < l.Count && i < 6; i++) sb.Append("; ").Append(l[i].Key).Append(" ").Append(S(l[i].Value).ToString("0.00")).Append(" s");
            sb.Append(" | kolejka zadań na starcie: ").Append(kolejka);
            try
            {
                var pi = Harmony.GetPatchInfo(AccessTools.Method(typeof(SimulationManager), "SimulationStep"));
                if (pi != null) { sb.Append(" | łatki kroku:"); foreach (var p in pi.Prefixes) sb.Append(" pre ").Append(p.owner).Append(":").Append(p.PatchMethod.Name); foreach (var p in pi.Postfixes) sb.Append(" post ").Append(p.owner).Append(":").Append(p.PatchMethod.Name); foreach (var p in pi.Transpilers) sb.Append(" trans ").Append(p.owner); }
            }
            catch { }
            Log.Info(sb.ToString());
        }

        static void PoPrefiksach() { if (wKroku && tp == 0) tp = Stopwatch.GetTimestamp(); }
        static void WejscieTick() { if (wKroku && t1 == 0) t1 = Stopwatch.GetTimestamp(); }
        static void WyjscieTick() { if (wKroku) t2 = Stopwatch.GetTimestamp(); }

        static double S(long t) => t / (double)Stopwatch.Frequency;

        static void KoniecMenedzera(object __instance, long __state)
        {
            if (!wKroku) return;
            long dt = Stopwatch.GetTimestamp() - __state;
            string n = __instance.GetType().Name;
            lock (menedzery) { menedzery.TryGetValue(n, out long t); menedzery[n] = t + dt; }
        }
        static void KoniecWatkow(long __state) { if (wKroku) tWatki += Stopwatch.GetTimestamp() - __state; }

        static string kolejka;
        static readonly FieldInfo fKolejkaAkcji = AccessTools.Field(typeof(SimulationManager), "m_simulationActions");
        // Spis zadań czekających w kolejce symulacji (tylko odczyt kopii pod blokadą gry).
        static string Kolejka()
        {
            try
            {
                var q = fKolejkaAkcji.GetValue(ColossalFramework.Singleton<SimulationManager>.instance) as Queue<AsyncTaskBase>;
                if (q == null) return "";
                AsyncTaskBase[] t;
                if (!System.Threading.Monitor.TryEnter(q, 50)) return "?";
                try { t = q.ToArray(); } finally { System.Threading.Monitor.Exit(q); }
                // Który mod dorzucił najwięcej zadań (do okienka po wczytaniu).
                var ile = new Dictionary<Assembly, int>();
                foreach (var z in t)
                {
                    var d0 = z is AsyncAction ? fAkcja.GetValue(z) as Delegate : null;
                    var a = d0?.Method.DeclaringType?.Assembly;
                    if (a == null || a == typeof(SimulationManager).Assembly) continue;
                    ile.TryGetValue(a, out int c); ile[a] = c + 1;
                }
                Assembly naj = null; int najIle = 0;
                foreach (var kv in ile) if (kv.Value > najIle) { naj = kv.Key; najIle = kv.Value; }
                if (!Ruszyla && naj != null && najIle * 2 >= t.Length)
                {
                    string nm = null;
                    try { Mody.NazwyModow().TryGetValue(naj, out nm); } catch { }
                    ZadaniaModu = nm ?? naj.GetName().Name; ZadaniaIle = najIle;
                }
                var sb = new System.Text.StringBuilder().Append(t.Length);
                for (int i = 0; i < t.Length && i < 3; i++)
                {
                    string n = t[i].GetType().Name + "/" + t[i].name;
                    var d = t[i] is AsyncAction ? fAkcja.GetValue(t[i]) as Delegate : null;
                    if (d != null) n += "=" + d.Method.DeclaringType?.Assembly.GetName().Name + ":" + d.Method.DeclaringType?.FullName + "." + d.Method.Name;
                    sb.Append(" [").Append(n).Append("]");
                }
                return sb.ToString();
            }
            catch (Exception e) { return "błąd " + e.Message; }
        }

        static readonly FieldInfo fAkcja = AccessTools.Field(typeof(AsyncAction), "m_Action");

        static void KoniecAkcji(AsyncTaskBase __instance, long __state)
        {
            if (!wKroku) return;
            long dt = Stopwatch.GetTimestamp() - __state;
            tAkcje += dt;
            string n = "?";
            try
            {
                n = __instance.name;
                if (__instance is AsyncAction)
                {
                    var d = fAkcja.GetValue(__instance) as Delegate;
                    if (d != null) n = d.Method.DeclaringType?.Assembly.GetName().Name + ":" + d.Method.DeclaringType?.Name + "." + d.Method.Name;
                }
                if (n == null) n = __instance.GetType().Name;
            }
            catch { }
            akcje.TryGetValue(n, out long t); akcje[n] = t + dt;
        }
    }

    internal static class StanGry
    {
        // Wczytywanie skończone (gra liczy już normalne kroki symulacji).
        internal static bool LoadingKoniec
        {
            get
            {
                try { return ColossalFramework.Singleton<LoadingManager>.exists && ColossalFramework.Singleton<LoadingManager>.instance.m_loadingComplete; }
                catch { return false; }
            }
        }
    }
}

