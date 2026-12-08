using System;
using System.Collections.Generic;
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
                // UpdateData/LateUpdateData każdego menedżera (wątek wczytywania symulacji) – oś czasu.
                var preM = new HarmonyMethod(typeof(Profil), nameof(Start));
                var poM = new HarmonyMethod(typeof(Profil), nameof(KoniecMenedzera));
                foreach (var t in typeof(SimulationManager).Assembly.GetTypes())
                {
                    if (t.IsAbstract || t.IsGenericTypeDefinition || !typeof(ISimulationManager).IsAssignableFrom(t)) continue;
                    foreach (var n in new[] { "UpdateData", "LateUpdateData", "EarlyUpdateData" })
                    {
                        var m = t.GetMethod(n, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                        if (m != null && m.GetMethodBody() != null) try { h.Patch(m, preM, poM); } catch { }
                    }
                }
                // Każde zadanie kolejki wątku głównego opakowane miarką (tylko diag): długie kroki MoveNext do osi czasu.
                h.Patch(AccessTools.Method(typeof(LoadingManager), "QueueLoadingAction"), new HarmonyMethod(typeof(Profil), nameof(Opakuj)));
                // Obsługi zdarzenia „dane symulacji gotowe” (wołane wprost w korutynie wczytywania, w jednej klatce) – każda osobno.
                h.Patch(AccessTools.Method(typeof(LoadingManager), "SetSceneProgress"), null, new HarmonyMethod(typeof(Profil), nameof(OpakujGotowe)));
                foreach (var m in AccessTools.GetDeclaredMethods(typeof(PopsManager)))
                    if (!m.IsAbstract && !m.IsGenericMethodDefinition && m.GetMethodBody() != null && m.DeclaringType == typeof(PopsManager)) try { h.Patch(m, preM, new HarmonyMethod(typeof(Profil), nameof(KoniecPops))); } catch { }
                // Długie wywołania na wątku głównym (≥ 0,3 s): metody Update/LateUpdate (też kopie FPS Boostera) kluczowych obiektów.
                var poDl = new HarmonyMethod(typeof(Profil), nameof(KoniecDlugie));
                foreach (var t in new[] { typeof(RenderManager), typeof(LoadingManager), typeof(SimulationManager), typeof(TerrainManager), typeof(CameraController), typeof(ColossalFramework.Threading.ThreadHelper), typeof(ColossalFramework.Threading.Dispatcher) })
                    foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if ((m.Name.Contains("Update") && !m.Name.Contains("Data") && !m.Name.Contains("RenderGroup") && m.GetParameters().Length == 0) || m.Name == "ProcessTasks" || m.Name == "OnGUI")
                            if (m.GetMethodBody() != null) try { h.Patch(m, preM, poDl); } catch { }
                var mu = AccessTools.Method(typeof(UnlockManager), "MilestonesUpdated");
                if (mu != null) h.Patch(mu, new HarmonyMethod(typeof(Profil), nameof(OpakujMilestones)));
                var ie = AccessTools.Method(typeof(ColossalFramework.Threading.Task), "InternalExecute");
                if (ie != null) h.Patch(ie, preM, new HarmonyMethod(typeof(Profil), nameof(KoniecZadania)));
                var fb = Type.GetType("BehaviourUpdater.Updater, FPS_Booster");
                if (fb != null) foreach (var n in new[] { "Update", "LateUpdate" }) { var m = AccessTools.Method(fb, n); if (m != null) try { h.Patch(m, preM, poDl); } catch { } }
                var lud = AccessTools.Method(typeof(SimulationManager), "Managers_LateUpdateData");
                if (lud != null) h.Patch(lud, new HarmonyMethod(typeof(Profil), nameof(ZnacznikA)) { priority = Priority.First }, new HarmonyMethod(typeof(Profil), nameof(ZnacznikB)) { priority = Priority.Last });
                var ssp = AccessTools.Method(typeof(LoadingManager), "SetSimulationProgress");
                if (ssp != null) h.Patch(ssp, new HarmonyMethod(typeof(Profil), nameof(PostepSym)) { priority = Priority.First }, new HarmonyMethod(typeof(Profil), nameof(PostepSymKoniec)) { priority = Priority.Last });
                // Śnieg na budynkach (mapy zimowe): zadania w tle, każde 2× czeka na wątek główny.
                var gs = AccessTools.Method(typeof(BuildingPropertiesWinter), "GenerateSnowImpl");
                if (gs != null) h.Patch(gs, preM, new HarmonyMethod(typeof(Profil), nameof(KoniecSniegu)));
                var sd = AccessTools.Method(typeof(BuildingPropertiesWinter), "SimulationDataReady");
                if (sd != null) h.Patch(sd, new HarmonyMethod(typeof(Profil), nameof(SniegCzeka)));
                var rp = AccessTools.Method(typeof(PoliciesPanel), "RefreshPanel");
                if (rp != null) h.Patch(rp, pre, new HarmonyMethod(typeof(Profil), nameof(KoniecPolityk)));
                // Pasek narzędzi: każdy RefreshPanel paneli (GeneratedPanel) osobno, z właścicielami łatek.
                var poGr = new HarmonyMethod(typeof(Profil), nameof(KoniecGrupy));
                foreach (var t in typeof(RenderManager).Assembly.GetTypes())
                    if (!t.IsAbstract && typeof(IRenderableManager).IsAssignableFrom(t))
                        foreach (var n in new[] { "CalculateGroupData", "PopulateGroupData" })
                        {
                            var m = t.GetMethod(n, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                            if (m != null && m.GetMethodBody() != null) try { h.Patch(m, preM, poGr); } catch { }
                        }
                var poPan = new HarmonyMethod(typeof(Profil), nameof(KoniecPanelu));
                if (Ustawienia.DiagUI) {
                foreach (var t in typeof(GeneratedPanel).Assembly.GetTypes())
                    if (typeof(GeneratedPanel).IsAssignableFrom(t))
                    {
                        var m = t.GetMethod("RefreshPanel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                        if (m != null && m.GetMethodBody() != null) try { h.Patch(m, preM, poPan); } catch { }
                    }
                foreach (var t in new[] { typeof(MainToolbar), typeof(GameMainToolbar), typeof(ColossalFramework.UI.UITabstrip), typeof(ColossalFramework.UI.UITabContainer), typeof(ColossalFramework.UI.UITemplateManager), typeof(GeneratedGroupPanel), typeof(GeneratedPanel), typeof(GeneratedScrollPanel), typeof(ColossalFramework.UI.UIComponent), typeof(ColossalFramework.UI.UIView) })
                    foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (!m.IsGenericMethodDefinition && !m.IsAbstract && m.GetMethodBody() != null && m.Name != "SpawnSubEntry" && !m.Name.StartsWith("Render") && !m.Name.StartsWith("Update") && !m.Name.StartsWith("LateUpdate") && !m.Name.StartsWith("Raycast") && !m.Name.StartsWith("OnGUI") && !m.Name.StartsWith("get_") && !m.Name.StartsWith("set_"))
                            try { h.Patch(m, preM, poPan); } catch { }
                var fch = AccessTools.Method(typeof(ColossalFramework.UI.UIComponent), "FitChildrenHorizontally", new[] { typeof(float) });
                if (fch != null) h.Patch(fch, new HarmonyMethod(typeof(Profil), nameof(ProbkaStosu)));
                var psz = AccessTools.Method(typeof(ColossalFramework.UI.UIComponent), "PerformLayout");
                if (psz != null) h.Patch(psz, new HarmonyMethod(typeof(Profil), nameof(ProbkaStosu2)));
                }
                h.Patch(AccessTools.Method(typeof(GeneratedScrollPanel), "Awake"), null, new HarmonyMethod(typeof(Profil), nameof(SumaFiltrow)) { priority = Priority.Last });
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
        // Oś czasu kolejki wątku głównego: przy każdej zmianie zadania z czoła – czas wg profilera gry, ile klatek, ile pracy, ile ścian.
        static readonly System.Text.StringBuilder menedzeryLog = new System.Text.StringBuilder();
        static void KoniecMenedzera(object __instance, MethodBase __originalMethod, long __state)
        {
            long dt = Stopwatch.GetTimestamp() - __state;
            if (dt < Stopwatch.Frequency / 20) return;   // ≥ 50 ms
            lock (menedzeryLog) menedzeryLog.Append(((CzasProfilera() - dt * 1000 / Stopwatch.Frequency) / 1000.0).ToString("0.0").PadLeft(7)).Append((dt / (double)Stopwatch.Frequency).ToString("0.0").PadLeft(7))
                .Append(" ").Append(__instance.GetType().Name).Append(".").AppendLine(__originalMethod.Name);
        }
        static readonly FieldInfo fGotowe = AccessTools.Field(typeof(LoadingManager), "m_simulationDataReady");
        static void OpakujGotowe(LoadingManager __instance, float progress)
        {
            if (progress < 1f || fGotowe == null) return;
            Znacznik("SetSceneProgress(1) – korutyna czeka na symulację");
            var d = fGotowe.GetValue(__instance) as LoadingManager.SimulationDataReadyHandler;
            if (d == null) return;
            LoadingManager.SimulationDataReadyHandler nowy = null;
            foreach (var x in d.GetInvocationList())
            {
                if (x.Target is MiarkaGotowe) return;   // już opakowane
                var m = new MiarkaGotowe { d = (LoadingManager.SimulationDataReadyHandler)x, nazwa = (x.Target != null ? x.Target.GetType().FullName : x.Method.DeclaringType?.FullName) + "." + x.Method.Name };
                nowy += m.Wywolaj;
            }
            fGotowe.SetValue(__instance, nowy);
        }
        static void Znacznik(string co) { lock (menedzeryLog) menedzeryLog.Append((CzasProfilera() / 1000.0).ToString("0.0").PadLeft(7)).Append("    ---").Append(" znacznik: ").AppendLine(co); }
        static void KoniecPops(MethodBase __originalMethod, long __state)
        {
            long dt = Stopwatch.GetTimestamp() - __state;
            if (dt >= Stopwatch.Frequency / 20) Znacznik("PopsManager." + __originalMethod.Name + " " + (dt / (double)Stopwatch.Frequency).ToString("0.00") + " s");
        }
        static void PostepSym(float progress, out long __state) { __state = Stopwatch.GetTimestamp(); }
        static void PostepSymKoniec(float progress, long __state)
        {
            long dt = Stopwatch.GetTimestamp() - __state;
            if (progress >= 1f || dt >= Stopwatch.Frequency / 20) Znacznik("SetSimulationProgress(" + progress.ToString("0.00") + ") " + (dt / (double)Stopwatch.Frequency).ToString("0.00") + " s");
        }
        internal static string Latki(MethodBase m)
        {
            var pi = m == null ? null : Harmony.GetPatchInfo(m); if (pi == null) return "-";
            var sb = new System.Text.StringBuilder();
            foreach (var p in pi.Prefixes) sb.Append(" pre ").Append(p.owner).Append(":").Append(p.PatchMethod.DeclaringType?.Name).Append(".").Append(p.PatchMethod.Name);
            foreach (var p in pi.Postfixes) sb.Append(" post ").Append(p.owner).Append(":").Append(p.PatchMethod.DeclaringType?.Name).Append(".").Append(p.PatchMethod.Name);
            foreach (var p in pi.Transpilers) sb.Append(" trans ").Append(p.owner);
            return sb.ToString();
        }
        static void KoniecDlugie(MethodBase __originalMethod, long __state)
        {
            long dt = Stopwatch.GetTimestamp() - __state;
            if (dt >= Stopwatch.Frequency * 3 / 10)
                lock (menedzeryLog) menedzeryLog.Append(((CzasProfilera() - dt * 1000 / Stopwatch.Frequency) / 1000.0).ToString("0.0").PadLeft(7)).Append((dt / (double)Stopwatch.Frequency).ToString("0.00").PadLeft(7)).Append(" [wątek gł.] ").Append(__originalMethod.DeclaringType?.Name).Append(".").AppendLine(__originalMethod.Name);
        }
        static readonly System.Collections.Generic.HashSet<MethodBase> latkiPaneli = new System.Collections.Generic.HashSet<MethodBase>();
        static double sumaFiltrow; static int nFiltrow; static readonly System.Text.StringBuilder zrzutFiltrow = new System.Text.StringBuilder();
        static void SumaFiltrow(GeneratedScrollPanel __instance)
        {
            var p = __instance.GetComponent<ColossalFramework.UI.UIComponent>()?.Find<ColossalFramework.UI.UIPanel>("FilterPanel");
            if (p == null) return;
            var d = new System.Text.StringBuilder(); d.Append(__instance.GetType().Name).Append(" P ").Append(p.size).Append(p.relativePosition).Append(" vis ").Append(p.isVisible).AppendLine();
            for (int i = 0; i < p.components.Count; i++) { var c = p.components[i]; d.Append("  ").Append(i).Append(" ").Append(c.name).Append(" ").Append(c.relativePosition).Append(c.size).Append(c.isVisible).AppendLine(); }
            zrzutFiltrow.Append(d);
            nFiltrow++; sumaFiltrow += p.width * 7 + p.height * 13 + p.relativePosition.x * 3;
            for (int i = 0; i < p.components.Count; i++) { var c = p.components[i]; sumaFiltrow += (c.relativePosition.x * 1.7 + c.relativePosition.y * 2.3 + c.width + c.height * 0.5 + (c.isVisible ? 1 : 0)) * (1 + i % 7); }
        }
        static int nProbek, nProbek2;
        static readonly System.Collections.Generic.Dictionary<string, int> stosy = new System.Collections.Generic.Dictionary<string, int>();
        static void ProbkaStosu() { if (Thread.CurrentThread.ManagedThreadId == 1 && ++nProbek % 5000 == 0) Zlap("Fit"); }
        static void ProbkaStosu2() { if (Thread.CurrentThread.ManagedThreadId == 1 && ++nProbek2 % 5000 == 0) Zlap("Layout"); }
        static void Zlap(string co)
        {
            var st = new StackTrace(2, false); var sb = new System.Text.StringBuilder(co);
            for (int i = 0; i < st.FrameCount && i < 14; i++) { var m = st.GetFrame(i).GetMethod(); if (m != null) sb.Append(" < ").Append(m.DeclaringType?.Name).Append(".").Append(m.Name); }
            string k = sb.ToString(); stosy.TryGetValue(k, out int n); stosy[k] = n + 1;
        }
        static readonly System.Collections.Generic.Dictionary<string, long[]> sumyGrup = new System.Collections.Generic.Dictionary<string, long[]>();
        static void KoniecGrupy(MethodBase __originalMethod, long __state)
        {
            long dt = Stopwatch.GetTimestamp() - __state;
            if (ColossalFramework.Singleton<LoadingManager>.exists && !ColossalFramework.Singleton<LoadingManager>.instance.m_currentlyLoading) return;
            string k = __originalMethod.DeclaringType?.Name + "." + __originalMethod.Name;
            lock (sumyGrup) { if (!sumyGrup.TryGetValue(k, out var v)) sumyGrup[k] = v = new long[2]; v[0] += dt; v[1]++; }
        }
        static readonly System.Collections.Generic.Dictionary<string, long[]> sumyPaneli = new System.Collections.Generic.Dictionary<string, long[]>();
        static void KoniecPanelu(MethodBase __originalMethod, long __state)
        {
            long dt = Stopwatch.GetTimestamp() - __state;
            if (Thread.CurrentThread.ManagedThreadId != 1) return;
            string k = __originalMethod.DeclaringType?.Name + "." + __originalMethod.Name;
            lock (sumyPaneli) { if (!sumyPaneli.TryGetValue(k, out var v)) sumyPaneli[k] = v = new long[2]; v[0] += dt; v[1]++; }
        }        static readonly FieldInfo fMilestones = AccessTools.Field(typeof(UnlockManager), "m_milestonesUpdated");
        static void OpakujMilestones(UnlockManager __instance)
        {
            if (fMilestones == null) return;
            var d = fMilestones.GetValue(__instance) as Delegate;
            if (d == null) return;
            Delegate nowy = null;
            foreach (var x in d.GetInvocationList())
            {
                if (x.Target is MiarkaOgolna) return;
                var m = new MiarkaOgolna { d = x, nazwa = (x.Target != null ? x.Target.GetType().FullName : x.Method.DeclaringType?.FullName) + "." + x.Method.Name };
                nowy = Delegate.Combine(nowy, Delegate.CreateDelegate(d.GetType(), m, typeof(MiarkaOgolna).GetMethod(nameof(MiarkaOgolna.Wywolaj))));
            }
            fMilestones.SetValue(__instance, nowy);
        }
        sealed class MiarkaOgolna
        {
            internal Delegate d; internal string nazwa;
            public void Wywolaj()
            {
                long t0 = Stopwatch.GetTimestamp();
                d.DynamicInvoke();
                long dt = Stopwatch.GetTimestamp() - t0;
                if (dt >= Stopwatch.Frequency / 20)
                    lock (menedzeryLog) menedzeryLog.Append(((CzasProfilera() - dt * 1000 / Stopwatch.Frequency) / 1000.0).ToString("0.0").PadLeft(7)).Append((dt / (double)Stopwatch.Frequency).ToString("0.00").PadLeft(7)).Append(" [kamienie milowe] ").AppendLine(nazwa);
            }
        }
        static void KoniecZadania(object __instance, long __state)
        {
            long dt = Stopwatch.GetTimestamp() - __state;
            if (dt < Stopwatch.Frequency * 3 / 10 || Thread.CurrentThread.ManagedThreadId != 1) return;
            string co = "?";
            try
            {
                for (var t = __instance.GetType(); t != null && co == "?"; t = t.BaseType)
                    foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                    {
                        var v = f.GetValue(__instance);
                        if (v is Delegate dl && f.Name != "<taskEnded>k__BackingField")
                        {
                            // opakowanie z ColossalFramework (klasa domknięcia) → właściwa akcja w jego polach
                            for (int g = 0; g < 3 && dl.Target != null && dl.Target.GetType().Name.Contains("DisplayClass"); g++)
                            {
                                Delegate wew = null;
                                foreach (var ff in dl.Target.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) if (ff.GetValue(dl.Target) is Delegate d2) { wew = d2; break; }
                                if (wew == null) break; dl = wew;
                            }
                            co = dl.Method.DeclaringType?.FullName + "." + dl.Method.Name; break;
                        }
                        if (v is System.Collections.IEnumerator en) { co = en.GetType().FullName; break; }
                    }
            }
            catch { }
            lock (menedzeryLog) menedzeryLog.Append(((CzasProfilera() - dt * 1000 / Stopwatch.Frequency) / 1000.0).ToString("0.0").PadLeft(7)).Append((dt / (double)Stopwatch.Frequency).ToString("0.00").PadLeft(7))
                .Append(" [zadanie ").Append(Thread.CurrentThread.Name ?? Thread.CurrentThread.ManagedThreadId.ToString()).Append("] ").AppendLine(co);
        }
        static void ZnacznikA() => Znacznik("LateUpdateData start");
        static void ZnacznikB() => Znacznik("LateUpdateData koniec");
        sealed class MiarkaGotowe
        {
            internal LoadingManager.SimulationDataReadyHandler d; internal string nazwa;
            internal void Wywolaj()
            {
                Znacznik("dane gotowe: " + nazwa);
                long t0 = Stopwatch.GetTimestamp();
                d();
                long dt = Stopwatch.GetTimestamp() - t0;
                if (dt >= Stopwatch.Frequency / 20)
                    lock (menedzeryLog) menedzeryLog.Append(((CzasProfilera() - dt * 1000 / Stopwatch.Frequency) / 1000.0).ToString("0.0").PadLeft(7)).Append((dt / (double)Stopwatch.Frequency).ToString("0.00").PadLeft(7)).Append(" [dane gotowe] ").AppendLine(nazwa);
            }
        }
        static void Opakuj(ref System.Collections.IEnumerator action) { if (action != null && !(action is Miarka)) action = new Miarka(action); }
        sealed class Miarka : System.Collections.IEnumerator
        {
            readonly System.Collections.IEnumerator w; readonly string nazwa;
            public Miarka(System.Collections.IEnumerator w) { this.w = w; nazwa = w.GetType().FullName; }
            public object Current => w.Current;
            public void Reset() => w.Reset();
            public bool MoveNext()
            {
                long t0 = Stopwatch.GetTimestamp();
                bool r = w.MoveNext();
                long dt = Stopwatch.GetTimestamp() - t0;
                if (dt >= Stopwatch.Frequency / 5)
                    lock (menedzeryLog) menedzeryLog.Append(((CzasProfilera() - dt * 1000 / Stopwatch.Frequency) / 1000.0).ToString("0.0").PadLeft(7)).Append((dt / (double)Stopwatch.Frequency).ToString("0.0").PadLeft(7)).Append(" [kolejka] ").AppendLine(nazwa);
                return r;
            }
        }
        static long sniegPierwszy, sniegOstatni, sniegSuma, sniegCzeka; static int sniegIle;
        static void KoniecSniegu(long __state)
        {
            long t = Stopwatch.GetTimestamp();
            lock (menedzeryLog) { if (sniegPierwszy == 0) sniegPierwszy = __state; sniegOstatni = t; sniegSuma += t - __state; sniegIle++; }
        }
        static void SniegCzeka() { sniegCzeka = Stopwatch.GetTimestamp(); }
        static long scianaOd, startWlasny, startProf, rysStart, rysSuma, ostatniProf; static int rysKamer;
        static readonly System.Text.StringBuilder dlugieKlatki = new System.Text.StringBuilder();
        // Próbnik (diag): co 150 ms stos wątku głównego i wątku symulacji → co 2 s najczęstsze miejsca.
        static Thread watekGl; static volatile bool probnikDziala;
        static readonly SortedDictionary<int, Dictionary<string, int>> probki = new SortedDictionary<int, Dictionary<string, int>>();
        static void UruchomProbnik()
        {
            if (probnikDziala) return; probnikDziala = true;
            var t = new Thread(() =>
            {
                string blad = null;
                while (probnikDziala && LoadingManager.instance.m_currentlyLoading)
                {
                    Thread.Sleep(150);
                    int kosz = (int)((startProf + (Stopwatch.GetTimestamp() - startWlasny) * 1000 / Stopwatch.Frequency) / 2000);
                    foreach (var para in new[] { new object[] { "GŁ", watekGl }, new object[] { "SYM", SimulationManager.instance.m_simulationThread } })
                    {
                        var w = para[1] as Thread; if (w == null) continue;
                        string s;
                        try
                        {
#pragma warning disable 618
                            w.Suspend();
                            System.Diagnostics.StackTrace st;
                            try { st = new System.Diagnostics.StackTrace(w, false); } finally { w.Resume(); }
#pragma warning restore 618
                            var sb = new System.Text.StringBuilder((string)para[0]).Append(":");
                            int n = 0;
                            for (int i = 0; i < st.FrameCount && n < 4; i++)
                            {
                                var m = st.GetFrame(i).GetMethod(); if (m == null) continue;
                                string nz = m.DeclaringType?.Name + "." + m.Name;
                                if (nz.StartsWith("Monitor.") || nz.StartsWith("Thread.") || nz.StartsWith("WaitHandle.")) { sb.Append(" ").Append(m.Name); continue; }
                                sb.Append(" ").Append(nz); n++;
                            }
                            s = sb.ToString();
                        }
                        catch (Exception e) { if (blad == null) { blad = e.GetType().Name + ": " + e.Message; Log.Info("próbnik: " + blad); } probnikDziala = false; break; }
                        lock (probki)
                        {
                            if (!probki.TryGetValue(kosz, out var d)) probki[kosz] = d = new Dictionary<string, int>();
                            d.TryGetValue(s, out int c); d[s] = c + 1;
                        }
                    }
                }
                probnikDziala = false;
            }) { IsBackground = true, Name = "WczytywanieProbnik" };
            t.Start();
        }
        static readonly SortedDictionary<int, Dictionary<string, long[]>> kosze = new SortedDictionary<int, Dictionary<string, long[]>>();
        static readonly FieldInfo fStoper = AccessTools.Field(typeof(LoadingProfiler), "m_stopwatch");
        static long CzasProfilera() { try { return ((Stopwatch)fStoper.GetValue(LoadingManager.instance.m_loadingProfilerMain)).ElapsedMilliseconds; } catch { return -1; } }

        static void KoniecKlatki(long __state)
        {
            long dt = Stopwatch.GetTimestamp() - __state;
            if (LoadingManager.instance.m_currentlyLoading)
            {
                // co 2 s profilera: na które zadanie z czoła szedł czas ściany (od końca poprzedniej klatki)
                long teraz = Stopwatch.GetTimestamp();
                long sciana = scianaOd == 0 ? dt : teraz - scianaOd; scianaOd = teraz;
                long cp = CzasProfilera();
                if (cp < ostatniProf) { kosze.Clear(); startWlasny = 0; lock (menedzeryLog) dlugieKlatki.Length = 0; }   // profiler gry wyzerowany (nowe wczytywanie)
                ostatniProf = cp;
                if (sciana >= Stopwatch.Frequency / 2)
                    lock (menedzeryLog) dlugieKlatki.Append((cp / 1000.0 - sciana / (double)Stopwatch.Frequency).ToString("0.0").PadLeft(7)).Append((sciana / (double)Stopwatch.Frequency).ToString("0.00").PadLeft(7))
                        .Append(" klatka: LM.Update ").Append((dt / (double)Stopwatch.Frequency).ToString("0.00")).Append(" s, kamery ").Append((rysSuma / (double)Stopwatch.Frequency).ToString("0.00")).Append(" s, czoło ").AppendLine(ostatniaGlowa ?? "(pusto)");
                if (startWlasny == 0)
                {
                    startWlasny = teraz; startProf = CzasProfilera();
                    UnityEngine.Camera.onPreCull += c => { if (rysStart == 0) rysStart = Stopwatch.GetTimestamp(); };
                    UnityEngine.Camera.onPostRender += c => { if (rysStart != 0) { rysSuma += Stopwatch.GetTimestamp() - rysStart; rysStart = 0; rysKamer++; } };
                }
                int kosz = (int)((startProf + (teraz - startWlasny) * 1000 / Stopwatch.Frequency) / 2000);   // zegar własny, wyrównany do profilera
                string g = ostatniaGlowa ?? "(pusto)";
                if (!kosze.TryGetValue(kosz, out var d)) kosze[kosz] = d = new Dictionary<string, long[]>();
                if (!d.TryGetValue(g, out var wk)) d[g] = wk = new long[3];
                wk[0] += sciana; wk[1] += dt; wk[2]++;
                if (!d.TryGetValue("[rysowanie kamer]", out var wr)) d["[rysowanie kamer]"] = wr = new long[3];
                wr[0] += rysSuma; wr[1] += rysSuma; wr[2] += rysKamer; rysSuma = 0; rysKamer = 0;
            }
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

        // Oś czasu z profilerów gry (diag=1) → Wczytywanie_os.txt: etapy ≥ 0,2 s, początek i długość.
        internal static void OsCzasu()
        {
            var lm = LoadingManager.instance;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Oś czasu wczytywania " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " (początek s, długość s, nazwa)");
            var fe = typeof(LoadingProfiler).GetField("m_events", BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (var para in new[] { new object[] { "MAIN", lm.m_loadingProfilerMain }, new object[] { "SIMULATION", lm.m_loadingProfilerSimulation }, new object[] { "SCENES", lm.m_loadingProfilerScenes }, new object[] { "CUSTOM CONTENT", lm.m_loadingProfilerCustomContent } })
            {
                sb.AppendLine("== " + para[0]);
                var lista = fe.GetValue(para[1]) as FastList<LoadingProfiler.Event>;
                if (lista == null) continue;
                var stos = new System.Collections.Generic.List<KeyValuePair<string, long>>();
                for (int i = 0; i < lista.m_size; i++)
                {
                    var e = lista.m_buffer[i];
                    switch (e.m_type)
                    {
                        case LoadingProfiler.Type.BeginLoading: case LoadingProfiler.Type.BeginDeserialize: case LoadingProfiler.Type.BeginAfterDeserialize: case LoadingProfiler.Type.BeginSerialize:
                            stos.Add(new KeyValuePair<string, long>((e.m_type == LoadingProfiler.Type.BeginLoading ? "" : e.m_type.ToString().Substring(5) + " ") + e.m_name, e.m_time)); break;
                        case LoadingProfiler.Type.EndLoading: case LoadingProfiler.Type.EndDeserialize: case LoadingProfiler.Type.EndAfterDeserialize: case LoadingProfiler.Type.EndSerialize:
                            if (stos.Count == 0) break;
                            var b = stos[stos.Count - 1]; stos.RemoveAt(stos.Count - 1);
                            long d = e.m_time - b.Value;
                            if (d >= 200) sb.AppendLine((b.Value / 1000.0).ToString("0.0").PadLeft(7) + (d / 1000.0).ToString("0.0").PadLeft(7) + " " + new string(' ', stos.Count * 2) + b.Key);
                            break;
                    }
                }
            }
            sb.AppendLine("== KOLEJKA WĄTKU GŁÓWNEGO co 2 s (od s: zadanie ściana/praca s, klatki)");
            double F = Stopwatch.Frequency;
            foreach (var kv in kosze)
            {
                sb.Append(((kv.Key * 2)).ToString().PadLeft(4)).Append(":");
                var l = new List<KeyValuePair<string, long[]>>(kv.Value); l.Sort((a, b) => b.Value[0].CompareTo(a.Value[0]));
                for (int i = 0; i < l.Count && i < 3; i++)
                {
                    string n = l[i].Key; int p = n.IndexOf('+'); if (p > 0) n = n.Substring(0, p) + "." + n.Substring(p + 2, Math.Max(0, n.IndexOf('>') - p - 2));
                    sb.Append("  ").Append(n).Append(" ").Append((l[i].Value[0] / F).ToString("0.00")).Append("/").Append((l[i].Value[1] / F).ToString("0.00")).Append(" (").Append(l[i].Value[2]).Append(")");
                }
                sb.AppendLine();
            }
            kosze.Clear(); scianaOd = 0; startWlasny = 0; probnikDziala = false;
            lock (probki)
            {
                sb.AppendLine("== PRÓBKI STOSU co 2 s (liczba próbek: miejsce)");
                foreach (var kv in probki)
                {
                    var l = new List<KeyValuePair<string, int>>(kv.Value); l.Sort((a, b) => b.Value.CompareTo(a.Value));
                    foreach (var p in l.FindAll(x => x.Key.StartsWith("GŁ")).GetRange(0, Math.Min(2, l.FindAll(x => x.Key.StartsWith("GŁ")).Count))) sb.Append((kv.Key * 2).ToString().PadLeft(4)).Append(" ").Append(p.Value.ToString().PadLeft(3)).Append(" ").AppendLine(p.Key);
                    foreach (var p in l.FindAll(x => x.Key.StartsWith("SYM")).GetRange(0, Math.Min(2, l.FindAll(x => x.Key.StartsWith("SYM")).Count))) sb.Append((kv.Key * 2).ToString().PadLeft(4)).Append(" ").Append(p.Value.ToString().PadLeft(3)).Append(" ").AppendLine(p.Key);
                }
                probki.Clear();
            }
            sb.AppendLine("== ŁATKI: Managers_LateUpdateData:" + Latki(AccessTools.Method(typeof(SimulationManager), "Managers_LateUpdateData"))
                + " | SM.LateUpdateData:" + Latki(AccessTools.Method(typeof(SimulationManager), "LateUpdateData")) + " | SetSimulationProgress:" + Latki(AccessTools.Method(typeof(LoadingManager), "SetSimulationProgress"))
                + " | AsyncTask.Execute:" + Latki(AccessTools.Method(typeof(AsyncTask), "Execute")) + " | LoadSimulationData:" + Latki(AccessTools.Method(typeof(LoadingManager), "LoadSimulationData")));
            lock (menedzeryLog) { sb.AppendLine("== MENEDŻERY (początek, długość)").Append(menedzeryLog); menedzeryLog.Length = 0; sb.AppendLine("== DŁUGIE KLATKI (≥ 0,5 s)").Append(dlugieKlatki); dlugieKlatki.Length = 0; }
            long tk = Stopwatch.GetTimestamp();
            if (sniegIle > 0) sb.AppendLine("== ŚNIEG: zadań " + sniegIle + ", suma " + (sniegSuma / F).ToString("0.0") + " s, od pierwszego do ostatniego " + ((sniegOstatni - sniegPierwszy) / F).ToString("0.0")
                + " s; koniec śniegu " + ((tk - sniegOstatni) / F).ToString("0.0") + " s przed raportem; symulacja gotowa (czekanie na śnieg od) " + (sniegCzeka > 0 ? ((tk - sniegCzeka) / F).ToString("0.0") : "-") + " s przed raportem; pierwszy start " + ((tk - sniegPierwszy) / F).ToString("0.0") + " s przed raportem");
            sniegIle = 0; sniegSuma = sniegPierwszy = sniegOstatni = sniegCzeka = 0;
            System.IO.File.WriteAllText(System.IO.Path.Combine(ColossalFramework.IO.DataLocation.localApplicationData, "Wczytywanie_os.txt"), sb.ToString());
        }

        internal static void Raport()
        {
            if (!Ustawienia.Diag) return;
            try { OsCzasu(); } catch (Exception e) { Log.Info("oś czasu: " + e.Message); }
            Log.Info("profil grafiki: liczenie siatek " + S(tLicz) + " (" + nLicz + " grup, wątek wczytywania); RenderManager.UpdateData " + S(tRmUpdate)
                + "; przesyłanie Refresh " + S(tPrzes) + " (" + nPrzes + "); kolejka wątku głównego " + S(tKlatek) + " w " + nKlatek + " klatkach");
            var lista = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, long[]>>(naZadanie);
            lista.Sort((a, b) => b.Value[0].CompareTo(a.Value[0]));
            for (int i = 0; i < lista.Count && i < 10; i++)
                Log.Info("profil zadanie: " + S(lista[i].Value[0]) + " w " + lista[i].Value[1] + " klatkach – " + lista[i].Key);
            Log.Info("profil: panel polityk (LSMR CheckPolicies) " + S(tPolityk));
            var lp = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, long[]>>(sumyPaneli);
            lp.Sort((a, b) => b.Value[0].CompareTo(a.Value[0]));
            var lg = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, long[]>>(sumyGrup);
            lg.Sort((a, b) => b.Value[0].CompareTo(a.Value[0]));
            var sg = new System.Text.StringBuilder("profil siatek (suma/liczba):");
            for (int i = 0; i < lg.Count && i < 20; i++) sg.Append("\n   ").Append((lg[i].Value[0] / (double)Stopwatch.Frequency).ToString("0.00")).Append(" s ×").Append(lg[i].Value[1]).Append(" ").Append(lg[i].Key).Append(" |").Append(Latki(AccessTools.Method(typeof(RenderManager).Assembly.GetType(lg[i].Key.Split('.')[0]), lg[i].Key.Split('.')[1])));
            Log.Info(sg.ToString());
            var sb = new System.Text.StringBuilder("profil UI (wątek gł., suma/liczba):");
            for (int i = 0; i < lp.Count && i < 30; i++) sb.Append("\n   ").Append(S(lp[i].Value[0])).Append(" ×").Append(lp[i].Value[1]).Append(" ").Append(lp[i].Key);
            Log.Info(sb.ToString());
            var ls = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, int>>(stosy);
            ls.Sort((a, b) => b.Value.CompareTo(a.Value));
            var sb2 = new System.Text.StringBuilder("profil stosy UI:");
            for (int i = 0; i < ls.Count && i < 12; i++) sb2.Append("\n   ").Append(ls[i].Value).Append(" ").Append(ls[i].Key);
            Log.Info(sb2.ToString());
            Log.Info("profil: panele filtrów " + nFiltrow + ", suma kontrolna układu " + sumaFiltrow.ToString("0.000") + ", poprawka paska " + (Ustawienia.Pasek ? "wł." : "wył.") + ", ułożonych raz " + Pasek.Ulozonych);
            try
            {
                var k = new System.Text.StringBuilder();
                var lista2 = new System.Collections.Generic.List<GeneratedScrollPanel>(UnityEngine.Object.FindObjectsOfType<GeneratedScrollPanel>());
                lista2.Sort((a, b) => string.CompareOrdinal(a.GetType().Name + a.component.parent?.name + a.name, b.GetType().Name + b.component.parent?.name + b.name));
                foreach (var g in lista2)
                {
                    var p = g.component.Find<ColossalFramework.UI.UIPanel>("FilterPanel"); if (p == null) continue;
                    k.Append(g.GetType().Name).Append(" P ").Append(p.size).Append(p.relativePosition).Append(p.isVisible).AppendLine();
                    for (int i = 0; i < p.components.Count; i++) { var c = p.components[i]; k.Append("  ").Append(i).Append(" ").Append(c.name).Append(" ").Append(c.relativePosition).Append(c.size).Append(c.isVisible).AppendLine(); }
                }
                System.IO.File.WriteAllText(System.IO.Path.Combine(ColossalFramework.IO.DataLocation.localApplicationData, "filtryK_" + (Ustawienia.Pasek ? "1" : "0") + ".txt"), k.ToString());
            }
            catch (Exception e) { Log.Info("filtry koniec: " + e.Message); }
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(ColossalFramework.IO.DataLocation.localApplicationData, "filtry_" + (Ustawienia.Pasek ? "1" : "0") + ".txt"), zrzutFiltrow.ToString()); } catch { }
        }
    }
}
