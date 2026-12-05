using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using HarmonyLib;

namespace Wczytywanie
{
    // Pomiar etapu grafiki (tylko diag=1 w Wczytywanie.txt): ile czasu idzie na liczenie siatek grup
    // (RenderGroup.UpdateMeshData, wątek wczytywania) a ile na ich przesłanie (RenderGroup.Refresh, wątek główny)
    // i ile klatek wątku głównego to trwa. Nic nie zmienia w działaniu gry.
    internal static class Profil
    {
        private const string Id = "nerdtv.wczytywanie.profil";
        static long tLicz, tPrzes, tKlatek, tRmUpdate;
        static int nLicz, nPrzes, nKlatek;
        static int watekGlowny = -1;

        internal static void Zastosuj()
        {
            if (!Ustawienia.Diag) return;
            try
            {
                var h = new Harmony(Id);
                var pre = new HarmonyMethod(typeof(Profil), nameof(Start));
                h.Patch(AccessTools.Method(typeof(RenderGroup), "UpdateMeshData", Type.EmptyTypes), pre, new HarmonyMethod(typeof(Profil), nameof(KoniecLicz)));
                h.Patch(AccessTools.Method(typeof(RenderGroup), "Refresh"), pre, new HarmonyMethod(typeof(Profil), nameof(KoniecPrzes)));
                h.Patch(AccessTools.Method(typeof(RenderManager), "UpdateData"), pre, new HarmonyMethod(typeof(Profil), nameof(KoniecRm)));
                foreach (var m in typeof(LoadingManager).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                    if ((m.Name == "Update" || m.Name == "FpsBoosterUpdate") && m.GetParameters().Length == 0)
                    {
                        h.Patch(m, pre, new HarmonyMethod(typeof(Profil), nameof(KoniecKlatki)));
                        h.Patch(m, new HarmonyMethod(typeof(Profil), nameof(Glowa)));
                    }
                var rp = AccessTools.Method(typeof(PoliciesPanel), "RefreshPanel");
                if (rp != null) h.Patch(rp, pre, new HarmonyMethod(typeof(Profil), nameof(KoniecPolityk)));
                Log.Info("profil: założony");
            }
            catch (Exception e) { Log.Info("profil: " + e.Message); }
        }

        internal static void Zeruj() { tLicz = tPrzes = tKlatek = tRmUpdate = 0; nLicz = nPrzes = nKlatek = 0; naZadanie.Clear(); tPolityk = 0; }

        static void Start(out long __state) => __state = Stopwatch.GetTimestamp();
        static void KoniecLicz(long __state) { Interlocked.Add(ref tLicz, Stopwatch.GetTimestamp() - __state); Interlocked.Increment(ref nLicz); }
        static void KoniecPrzes(long __state) { tPrzes += Stopwatch.GetTimestamp() - __state; nPrzes++; }
        static void KoniecRm(long __state) { tRmUpdate += Stopwatch.GetTimestamp() - __state; }
        static readonly FieldInfo fKolejka = AccessTools.Field(typeof(LoadingManager), "m_mainThreadQueue");
        static readonly System.Collections.Generic.Dictionary<string, long[]> naZadanie = new System.Collections.Generic.Dictionary<string, long[]>();

        // Czas klatki przypisany do zadania z czoła kolejki wątku głównego (nazwa typu korutyny = metoda gry/moda).
        static void KoniecKlatki(long __state)
        {
            long dt = Stopwatch.GetTimestamp() - __state;
            if (Klatka.Grupy <= 0 || Klatka.Grupy >= 2025) return;   // tylko etap grafiki
            tKlatek += dt; nKlatek++;
            string nazwa = ostatniaGlowa ?? "?";
            if (!naZadanie.TryGetValue(nazwa, out var w)) naZadanie[nazwa] = w = new long[2];
            w[0] += dt; w[1]++;
        }

        static long tPolityk;
        static void KoniecPolityk(long __state) => tPolityk += Stopwatch.GetTimestamp() - __state;

        static string ostatniaGlowa;
        static void Glowa(LoadingManager __instance)
        {
            try
            {
                var q = fKolejka.GetValue(__instance) as System.Collections.Generic.Queue<System.Collections.IEnumerator>;
                ostatniaGlowa = q != null && q.Count > 0 ? q.Peek().GetType().FullName : null;
            }
            catch { ostatniaGlowa = "blad"; }
        }

        static string S(long t) => (t / (double)Stopwatch.Frequency).ToString("0.0") + " s";

        internal static void Raport()
        {
            if (!Ustawienia.Diag) return;
            Log.Info("profil grafiki: liczenie siatek " + S(tLicz) + " (" + nLicz + " grup, wątek wczytywania); RenderManager.UpdateData " + S(tRmUpdate)
                + "; przesyłanie Refresh " + S(tPrzes) + " (" + nPrzes + "); kolejka wątku głównego " + S(tKlatek) + " w " + nKlatek + " klatkach");
            var lista = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, long[]>>(naZadanie);
            lista.Sort((a, b) => b.Value[0].CompareTo(a.Value[0]));
            for (int i = 0; i < lista.Count && i < 10; i++)
                Log.Info("profil zadanie: " + S(lista[i].Value[0]) + " w " + lista[i].Value[1] + " klatkach – " + lista[i].Key);
            Log.Info("profil: panel polityk (LSMR CheckPolicies) " + S(tPolityk));
        }
    }
}
