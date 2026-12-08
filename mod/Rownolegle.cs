using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using ColossalFramework;
using HarmonyLib;
using UnityEngine;

namespace Wczytywanie
{
    // TerrainManager.UpdateData liczony na wielu rdzeniach.
    // Gra liczy 81 kafli po kolei; każdy kafel = faza 1 (przygotowanie buforów + TerrainUpdated wszystkich obiektów,
    // tylko odczyt stanu miasta) i faza 2 (zapis wyników do terenu). Fazę 1 liczymy z wyprzedzeniem na wątkach
    // roboczych we własnych buforach, fazę 2 wykonuje wątek gry dokładnie w kolejności gry. Gdy cokolwiek
    // w fazie 1 próbuje zmienić stan miasta – ten kafel i wszystkie dalsze liczy już zwykły kod gry.
    internal static class Rownolegle
    {
        const int K = 120;
        static readonly object zamek = new object();
        static volatile bool aktywne, stop;
        static Thread watekGry;
        static int nastepny, zatwierdzone, pracujacych, rozmiarPuli;
        static Kontekst[] wyniki;
        static Stack<Kontekst> wolne;
        static TerrainManager tm;
        static ITerrainManager[] menedzery;
        static readonly object zamekRaw2 = new object();
        static int raw2Do;          // RawHeights2 gry zawiera już kopie i zapisy kafli < raw2Do
        static bool[] mialZapisy;   // zatwierdzony kafel zapisywał RawHeights2
        static Kontekst zatwierdzany; // bufory czytane przez fazę 2 (wątek gry)

        // Odpowiedniki fragmentów oryginalnego TerrainModify.UpdateAreaImplementation (Harmony reverse patch,
        // ten sam kod IL co w grze → te same obliczenia co do bitu).
        internal static void Faza1Oryg() { throw new NotImplementedException("reverse patch"); }
        internal static void Faza2Oryg() { throw new NotImplementedException("reverse patch"); }

        public static TerrainModify.HeightModification[] F2TempHeights(TerrainManager t) => zatwierdzany != null ? zatwierdzany.Wysokosci : t.m_tempHeights;
        public static TerrainManager.SurfaceCell[] F2TempSurface(TerrainManager t) => zatwierdzany != null ? zatwierdzany.Powierzchnia : t.m_tempSurface;
        public static TerrainModify.ZoneModification[] F2TempZones(TerrainManager t) => zatwierdzany != null ? zatwierdzany.Strefy : t.m_tempZones;

        // = TerrainManager.Managers_TerrainUpdated w fazie 1 (wątek roboczy).
        public static void MenedzerowieFaza1(TerrainArea a, TerrainArea b, TerrainArea c)
        {
            var k = Kontekst.Biezacy;
            foreach (var m in menedzery)
            {
                if (k != null && k.Niebezpieczne) return;
                long m0 = Stopwatch.GetTimestamp();
                m.TerrainUpdated(a, b, c);
                if (Ustawienia.Diag) { long dm = Stopwatch.GetTimestamp() - m0; string nz = m.GetType().Name; lock (czasMen) { czasMen.TryGetValue(nz, out long v); czasMen[nz] = v + dm; if (dm > Stopwatch.Frequency / 2) Log.Info("teren: faza 1 " + nz + " " + Ms(dm) + " (obszar " + a.m_minX + "," + a.m_minZ + "–" + a.m_maxX + "," + a.m_maxZ + ")"); } }
            }
        }
        internal static string Czas;          // czas terenu przy ostatnim wczytaniu (opcje)
        // Dla okienka postępu: 0 = jeszcze nie teren, 1 = liczy, 2 = gotowe, 3 = zwykły kod gry (Powod).
        internal static volatile int Stan;
        internal static volatile int Watkow;
        internal static string Powod;
        static long startTerenu;
        internal static int Zatwierdzone => zatwierdzone;
        internal static double Sekundy => (Stopwatch.GetTimestamp() - startTerenu) / (double)Stopwatch.Frequency;
        internal static string OstatniRaport = "";

        static readonly FieldInfo fMenedzery = AccessTools.Field(typeof(TerrainManager), "m_managers");
        static readonly FieldInfo fOstatniPatch = AccessTools.Field(typeof(TerrainManager), "m_lastUpdatedPatch");
        static readonly FieldInfo fDirt = AccessTools.Field(typeof(TerrainManager), "m_dirtBuffer");
        static readonly FieldInfo fBlock = AccessTools.Field(typeof(TerrainManager), "m_blockHeights");
        static readonly FieldInfo fBlock2 = AccessTools.Field(typeof(TerrainManager), "m_blockHeights2");
        static readonly MethodInfo mPatch = AccessTools.Method(typeof(TerrainManager), "UpdateTerrainPatch");

        // Epoka wyników: zmiana stanu miasta w trakcie zatwierdzania (MoveNode, zapisy RawHeights2) unieważnia
        // wszystkie wyniki liczone z wyprzedzeniem – wątki liczą je od nowa na aktualnym stanie.
        static int epoka, wFazie, pauz, uniewaznien, liczen, odrzuconych;
        static bool[] wTrakcie;          // kafel liczony teraz na którymś wątku
        static List<int>[] zapisyKafla;  // indeksy RawHeights2 zapisane przez zatwierdzony kafel
        static long tCzekaj, tFaza2, tPauza, tFaza1;
        static bool pauza, doUniewaznienia;

        // Wywoływane z MoveNode na wątku gry (prefiks – przed zmianą): wstrzymaj nowe liczenie i poczekaj, aż wątki
        // skończą bieżące kafle (czytają stan sprzed zmiany). Po zatwierdzeniu kafla wyniki dalszych kafli idą do kosza.
        internal static void Wstrzymaj(string powod, int wezel, Vector3 nowaPoz)
        {
            if (!aktywne || Thread.CurrentThread != watekGry || stop) return;
            lock (zamek)
            {
                if (!pauza) { pauza = true; pauz++; }
                long p0 = Stopwatch.GetTimestamp();
                while (wFazie > 0) Monitor.Wait(zamek);
                tPauza += Stopwatch.GetTimestamp() - p0;
            }
            doUniewaznienia = true;
            if (Ustawienia.Diag) { var st = wezel > 0 ? Singleton<NetManager>.instance.m_nodes.m_buffer[wezel].m_position : Vector3.zero; Log.Info("teren: MoveNode " + wezel + " " + st.x.ToString("R") + "," + st.y.ToString("R") + "," + st.z.ToString("R") + " → " + nowaPoz.x.ToString("R") + "," + nowaPoz.y.ToString("R") + "," + nowaPoz.z.ToString("R") + " (zatwierdzone " + zatwierdzone + ")"); }
            // Obszar zmiany: węzeł i jego odcinki przed przesunięciem (+ nowa pozycja); po przesunięciu – PoMoveNode.
            DodajWezel(wezel);
            DodajPunkt(nowaPoz);
        }

        internal static void PoMoveNode(int wezel)
        {
            if (!aktywne || Thread.CurrentThread != watekGry || stop) return;
            DodajWezel(wezel);
        }

        // Obszar (świat, metry) zmieniony przez MoveNode od ostatniego zatwierdzenia. Unieważniamy tylko kafle,
        // których obszar (z zapasem) go dotyka.
        const float Zapas = 256f; // margines obszaru wokół przesuniętego węzła (m)
        static float rMinX, rMinZ, rMaxX, rMaxZ;
        static bool regionCaly;

        static void DodajPunkt(Vector3 p)
        {
            rMinX = Mathf.Min(rMinX, p.x); rMaxX = Mathf.Max(rMaxX, p.x);
            rMinZ = Mathf.Min(rMinZ, p.z); rMaxZ = Mathf.Max(rMaxZ, p.z);
        }

        static void DodajWezel(int wezel)
        {
            try
            {
                if (wezel <= 0) { regionCaly = true; return; }
                var nm = Singleton<NetManager>.instance;
                var wezly = nm.m_nodes.m_buffer;
                var odcinki = nm.m_segments.m_buffer;
                DodajPunkt(wezly[wezel].m_position);
                for (int s = 0; s < 8; s++)
                {
                    int seg = wezly[wezel].GetSegment(s);
                    if (seg == 0) continue;
                    var b = odcinki[seg].m_bounds;
                    DodajPunkt(b.min); DodajPunkt(b.max);
                    int a = odcinki[seg].m_startNode, e = odcinki[seg].m_endNode;
                    DodajPunkt(wezly[a].m_position); DodajPunkt(wezly[e].m_position);
                }
            }
            catch { regionCaly = true; }
        }

        static void ResetRegionu() { rMinX = rMinZ = float.MaxValue; rMaxX = rMaxZ = float.MinValue; regionCaly = false; }

        static bool KafelWRegionie(int p)
        {
            if (regionCaly) return true;
            int i = p / 9, j = p % 9;
            float x0 = (j * K - 540) * 16f, x1 = ((j + 1) * K - 540) * 16f;
            float z0 = (i * K - 540) * 16f, z1 = ((i + 1) * K - 540) * 16f;
            return rMinX - Zapas <= x1 && rMaxX + Zapas >= x0 && rMinZ - Zapas <= z1 && rMaxZ + Zapas >= z0;
        }

        static void Uniewaznij(int od)
        {
            lock (zamek)
            {
                epoka++; uniewaznien++;
                var sb = new System.Text.StringBuilder("teren: unieważnienie od " + od + " region x " + rMinX + ".." + rMaxX + " z " + rMinZ + ".." + rMaxZ + (regionCaly ? " CAŁY" : "") + " → odrzucone:");
                for (int p = od; p < 81; p++)
                    if (wyniki[p] != null && KafelWRegionie(p)) { wolne.Push(wyniki[p]); wyniki[p] = null; odrzuconych++; sb.Append(' ').Append(p); }
                sb.Append("; zostają:");
                for (int p = od; p < 81; p++) if (wyniki[p] != null) sb.Append(' ').Append(p);
                sb.Append("; w trakcie:");
                for (int p = od; p < 81; p++) if (wTrakcie[p]) sb.Append(' ').Append(p);
                if (Ustawienia.Diag) Log.Info(sb.ToString());
                Monitor.PulseAll(zamek);
            }
        }

        static void Zatrzymaj()
        {
            lock (zamek)
            {
                stop = true;
                Monitor.PulseAll(zamek);
                while (pracujacych > 0) Monitor.Wait(zamek);
            }
        }

        static string Sprawdz(TerrainManager t)
        {
            // m_modifyingLevel > 0 jest w porządku: obszar kafla (121×121 > 10000) i tak liczy się od razu, jak w grze.
            // Oczekujące zmiany (flagi) zmieniłyby pierwszy kafel – wtedy zwykły kod gry.
            if (t.m_modifyingHeights || t.m_modifyingSurface || t.m_modifyingZones)
                return "oczekujące zmiany terenu (poziom " + t.m_modifyingLevel + ", W=" + t.m_modifyingHeights + " P=" + t.m_modifyingSurface + " S=" + t.m_modifyingZones + ")";
            foreach (var a in new[] { t.m_heightsModified, t.m_surfaceModified, t.m_zonesModified })
                if (a.m_minX <= a.m_maxX || a.m_minZ <= a.m_maxZ) return "obszar zmian nie jest pusty";
            if (t.m_heightsModified.m_resolution != 1081 || t.m_surfaceModified.m_resolution != 1080 || t.m_zonesModified.m_resolution != 1080) return "nietypowy obszar";
            if (t.m_heightsModified.m_x != 0 || t.m_heightsModified.m_z != 0) return "nietypowy obszar";
            var raw = t.RawHeights; var raw2 = t.RawHeights2;
            if (raw.Length != 1081 * 1081 || raw2.Length != raw.Length) return "nietypowy rozmiar terenu";
            if (t.m_patches == null || t.m_patches.Length != 81) return "nietypowa liczba kafli";

            var lista = (FastList<ITerrainManager>)fMenedzery.GetValue(null);
            menedzery = new ITerrainManager[lista.m_size];
            Array.Copy(lista.m_buffer, menedzery, lista.m_size);
            foreach (var m in menedzery)
            {
                var mi = m.GetType().GetMethod("TerrainUpdated", new[] { typeof(TerrainArea), typeof(TerrainArea), typeof(TerrainArea) });
                var d = mi == null ? null : mi.DeclaringType;
                if (d == typeof(NetManager) || d == typeof(BuildingManager) || d == typeof(TreeManager) || d == typeof(PropManager) || d == typeof(ZoneManager)) continue;
                // ToolManager w grze nic nie robi (m_editPrefabInfo jest tylko w edytorze zasobów).
                if (d == typeof(ToolManager))
                {
                    var tp = ((ToolManager)m).m_properties;
                    if (tp == null || tp.m_editPrefabInfo == null) continue;
                }
                if (d != null && d.IsGenericType && d.GetGenericTypeDefinition() == typeof(SimulationManagerBase<,>)) continue;
                return "nieznany menedżer terenu: " + m.GetType().FullName + " (" + d + ")";
            }
            return ObcyPatch();
        }

        // Cudze łatki na kodzie, który liczymy na wątkach roboczych → zwykła ścieżka gry.
        static string ObcyPatch()
        {
            var typy = new HashSet<Type> { typeof(TerrainModify), typeof(NetNode), typeof(NetSegment), typeof(Building), typeof(TreeInstance), typeof(PropInstance), typeof(NetManager), typeof(BuildingManager), typeof(TreeManager), typeof(PropManager), typeof(TerrainManager), typeof(ZoneManager), typeof(ZoneBlock) };
            var konflikty = new List<string>();
            foreach (var m in Harmony.GetAllPatchedMethods())
            {
                if (m.DeclaringType == null || !typy.Contains(m.DeclaringType)) continue;
                // Tylko metody wykonywane w fazie 1 (TerrainUpdated i to, co wywołują).
                bool istotna = m.DeclaringType == typeof(TerrainModify) || m.Name == "TerrainUpdated" || (m.Name.StartsWith("Update") && m.Name.EndsWith("Terrain"))
                    || m.Name.StartsWith("Sample") || m.Name == "HasDetailMapping" || m.Name == "CheckHeightOffset"
                    || m.Name == "GetSurfaceHeight" || m.Name == "HasWater" || m.Name == "WaterLevel" || m.Name == "GetShorePos" || m.Name == "ZonesUpdated";
                if (!istotna || m.Name == "AfterTerrainUpdate" || m.Name == "AfterTerrainUpdated" || m.Name == "Managers_AfterTerrainUpdate") continue;
                var info = Harmony.GetPatchInfo(m);
                if (info == null) continue;
                // Transpilery Limit Changera tylko podmieniają stałe (rozmiary pętli) – bez stanu, bezpieczne na wątkach.
                foreach (var lista in new[] { info.Prefixes, info.Postfixes, info.Transpilers, info.Finalizers })
                    foreach (var p in lista)
                    {
                        var w = p.owner;
                        if (w == Teren.Id || w == "nerdtv.pomiar.wczytywania" || (w != null && w.StartsWith("nerdtv.wczytywanie"))) continue;
                        // Tak samo 81 Tiles (powiększa siatki/rozmiary w pętlach).
                        if ((w == "pl.citygiant.limitybezgranic" || w == "com.github.algernon-A.csl.eightyone2") && lista == info.Transpilers) continue;
                        // Nasz mod Wątki: blokady działają tylko na jego własnych wątkach roboczych ([ThreadStatic] NaRobotniku)
                        // w trakcie jego fazy – na naszych wątkach (wczytywanie) nic nie robią.
                        string nazwa = p.PatchMethod.Name;
                        if (w == "pl.watki.symulacja" && (nazwa.StartsWith("Blokada") || nazwa.StartsWith("Siatka"))) continue;
                        // Adaptive Roads (QuayRoads): transpiler zamienia Vector3.Lerp na LerpUnclamped – czysta matematyka, bez stanu.
                        if (w == "CS.Kian.AdaptiveRoads.Manual" && lista == info.Transpilers && p.PatchMethod.DeclaringType?.FullName == "AdaptiveRoads.Patches.QuayRoads.TerrainUpdatedPatch") continue;
                        // Transpiler na metodzie, którą na naszych wątkach w całości pomija prefiks Straz (CheckHeightOffset, Pomijane):
                        // przerobione ciało wykonuje się tylko na wątku gry (po kolei) – np. Intersection Marking Tool
                        // dopisuje do CheckHeightOffset odświeżenie oznakowania (08.12: przez to teren szedł zwykłą ścieżką, ~10 s dłużej).
                        if (lista == info.Transpilers && (m.Name == "CheckHeightOffset" || (m.DeclaringType == typeof(TerrainModify) && Teren.Pomijane.Contains(m.Name)))) continue;
                        string rodzaj = lista == info.Prefixes ? "prefix" : lista == info.Postfixes ? "postfix" : lista == info.Transpilers ? "transpiler" : "finalizer";
                        string opis = w + " (" + rodzaj + " " + p.PatchMethod.DeclaringType?.FullName + "." + p.PatchMethod.Name + ") na " + m.DeclaringType.Name + "." + m.Name;
                        if (!konflikty.Contains(opis)) konflikty.Add(opis);
                    }
            }
            if (konflikty.Count == 0) return null;
            foreach (var k in konflikty) Log.Info("teren: konflikt – " + k);
            return konflikty.Count + " cudzych łatek, m.in. " + konflikty[0];
        }

        // true = UpdateData wykonane tutaj; false = niech liczy gra.
        internal static bool Uruchom(TerrainManager t, SimulationManager.UpdateMode mode)
        {
            string powod;
            try { powod = Sprawdz(t); } catch (Exception e) { powod = "błąd sprawdzania: " + e.Message; }
            if (powod != null) { OstatniRaport = "zwykły kod gry: " + powod; Log.Info("teren: " + OstatniRaport); Powod = powod; Stan = 3; return false; }

            var zegar = Stopwatch.StartNew();
            var lm = Singleton<LoadingManager>.instance;
            lm.m_loadingProfilerSimulation.BeginLoading("TerrainManager.UpdateData");
            int pracownikow = Mathf.Clamp(Environment.ProcessorCount - 1, 1, 12);
            startTerenu = Stopwatch.GetTimestamp(); Watkow = pracownikow; zatwierdzone = 0; Stan = 1;
            tm = t;
            watekGry = Thread.CurrentThread;
            rozmiarPuli = pracownikow * 2;
            wyniki = new Kontekst[81];
            wolne = new Stack<Kontekst>();
            nastepny = 0; zatwierdzone = 0; pracujacych = 0; stop = false;
            epoka = 0; wFazie = 0; pauz = 0; uniewaznien = 0; liczen = 0; tCzekaj = tFaza2 = tPauza = tFaza1 = 0; pauza = false; doUniewaznienia = false;
            odrzuconych = 0; wTrakcie = new bool[81]; zapisyKafla = new List<int>[81]; ResetRegionu();
            int zatwierdzonych = 0, poKolei = 0, ponownie = 0, kafliZZapisami = 0;
            mialZapisy = new bool[81]; f1Kafla = new long[81]; n1Kafla = new int[81];
            raw2Do = 0;
            string pierwszyPowod = null;
            var watki = new List<Thread>();
            try
            {
                for (int i = 0; i < rozmiarPuli; i++) wolne.Push(new Kontekst(t));
                aktywne = true;
                for (int i = 0; i < pracownikow; i++)
                {
                    var w = new Thread(Pracuj) { IsBackground = true, Name = "Wczytywanie teren " + i };
                    lock (zamek) pracujacych++;
                    watki.Add(w);
                    w.Start();
                }

                fOstatniPatch.SetValue(t, -1);
                var blockHeights = (ushort[])fBlock.GetValue(t);
                var blockHeights2 = (ushort[])fBlock2.GetValue(t);
                for (int i = 0; i <= 9; i++)
                {
                    for (int j = 0; j <= 9; j++)
                    {
                        if (i < 9 && j < 9)
                        {
                            int kafel = i * 9 + j;
                            int x0 = j * K, z0 = i * K, x1 = (j + 1) * K, z1 = (i + 1) * K;
                            long c0 = Stopwatch.GetTimestamp();
                            Kontekst k = Czekaj(kafel);
                            tCzekaj += Stopwatch.GetTimestamp() - c0; long czekalem = Stopwatch.GetTimestamp() - c0;
                            string zle = null;
                            // Po zatrzymaniu wyniki liczone wcześniej mogą być nieaktualne – wszystko dalej po kolei.
                            if (stop) zle = "po kolei";
                            else if (k == null) zle = "wstrzymane";
                            else if (k.Blad != null) zle = "wyjątek: " + k.Blad.Message;
                            else if (k.Niebezpieczne) zle = k.Powod;
                            else for (int p = 0; p < 81; p++) if (k.Detal[p] != t.m_patches[p].m_simDetailIndex) { zle = "zmiana detalu"; break; }

                            // Kafel liczony na widoku RawHeights2 bez zapisów kafli, które dopiero potem zostały zatwierdzone
                            // z zapisami (ApplyQuad z RawHeight) → policz go jeszcze raz tutaj, na aktualnym stanie.
                            if (zle == null)
                            {
                                bool nieaktualny = false;
                                // Tylko gdy faza 1 tego kafla czytała komórkę, którą wcześniejszy kafel potem zapisał.
                                for (int q = k.ZnaneDo; q < kafel; q++)
                                    if (mialZapisy[q] && (zapisyKafla[q] == null || k.Czytal(zapisyKafla[q]))) { nieaktualny = true; break; }
                                if (Ustawienia.Diag)
                                {
                                    var sb = new System.Text.StringBuilder("teren: kafel " + kafel + " znane do " + k.ZnaneDo + ", sprawdzone zapisy:");
                                    for (int q = k.ZnaneDo; q < kafel; q++) if (mialZapisy[q]) sb.Append(' ').Append(q).Append(zapisyKafla[q] == null ? "?" : k.Czytal(zapisyKafla[q]) ? "!" : "-");
                                    Log.Info(sb.ToString());
                                }
                                if (nieaktualny)
                                {
                                    ponownie++; k.Ponownie = true;
                                    k.Niebezpieczne = false; k.Powod = null; k.Blad = null;
                                    Kontekst.Biezacy = k;
                                    try { Faza1(t, k, i, j); } catch (Exception e) { k.Blad = e; } finally { Kontekst.Biezacy = null; }
                                    if (k.Blad != null) zle = "wyjątek: " + k.Blad.Message;
                                    else if (k.Niebezpieczne) zle = k.Powod;
                                }
                            }

                            if (zle != null)
                            {
                                if (!stop) { Log.Info("teren: kafel " + kafel + " → po kolei (" + zle + ")"); Zatrzymaj(); }
                                if (pierwszyPowod == null) pierwszyPowod = zle + " @" + kafel;
                                TerrainModify.UpdateArea(x0, z0, x1, z1, true, true, true);
                                mialZapisy[kafel] = true;
                                poKolei++;
                            }
                            else
                            {
                                // RawHeights2 w grze: kopia z RawHeights na obszarze kafla, potem zapisy ApplyQuad w kolejności.
                                var realRaw2 = t.RawHeights2;
                                lock (zamekRaw2)
                                {
                                    KopiujRaw(t.RawHeights, realRaw2, kafel);
                                    var log = k.Log;
                                    for (int n = 0; n < log.Count; n += 2) realRaw2[log[n]] = (ushort)log[n + 1];
                                    raw2Do = kafel + 1;
                                }
                                mialZapisy[kafel] = k.Log.Count > 0;
                                if (k.Log.Count > 0)
                                {
                                    kafliZZapisami++;
                                    var lz = new List<int>(k.Log.Count / 2);
                                    for (int n = 0; n < k.Log.Count; n += 2) lz.Add(k.Log[n]);
                                    zapisyKafla[kafel] = lz;
                                }
                                long f0 = Stopwatch.GetTimestamp();
                                Faza2(t, k);
                                tFaza2 += Stopwatch.GetTimestamp() - f0;
                                if (Ustawienia.Diag) Log.Info("teren: czasy kafla " + kafel + ": czekanie " + Ms(czekalem) + ", faza 1 " + Ms(f1Kafla[kafel]) + " (liczeń " + n1Kafla[kafel] + "), faza 2 " + Ms(Stopwatch.GetTimestamp() - f0));
                                zatwierdzonych++;
                            }
                            lock (zamek)
                            {
                                if (k != null) { wyniki[kafel] = null; wolne.Push(k); }
                                zatwierdzone = kafel + 1; Monitor.PulseAll(zamek);
                            }
                            // MoveNode przy zatwierdzaniu → wyniki dalszych kafli w zmienionym obszarze do ponownego liczenia.
                            // (Zapisy RawHeights2 sprawdzamy dokładnie przy zatwierdzaniu każdego kafla – wyżej.)
                            if (!stop && doUniewaznienia) Uniewaznij(kafel + 1);
                            doUniewaznienia = false; ResetRegionu();
                            lock (zamek) { pauza = false; Monitor.PulseAll(zamek); }
                            Diag.Zrodlo = zle != null ? "K" : (k != null && k.Ponownie ? "P" : "W");
                            Diag.Kafel(t, kafel);

                            if (j > 0) x0++;
                            if (i > 0) z0++;
                            for (int z = z0; z <= z1; z++)
                            {
                                int w = z * 1081;
                                for (int x = x0; x <= x1; x++) { int n = w + x; blockHeights[n] += blockHeights2[n]; }
                            }
                        }
                        if (i > 0 && j > 0)
                        {
                            int index = (i - 1) * 9 + (j - 1);
                            lm.QueueLoadingAction((IEnumerator)mPatch.Invoke(t, new object[] { index }));
                        }
                    }
                }
            }
            finally
            {
                Zatrzymaj();
                aktywne = false;
                wyniki = null; wolne = null; tm = null; menedzery = null;
            }

            if (mode == SimulationManager.UpdateMode.NewGameFromMap || mode == SimulationManager.UpdateMode.NewGameFromScenario)
                fDirt.SetValue(t, 524288);
            if (mode == SimulationManager.UpdateMode.NewGameFromMap || mode == SimulationManager.UpdateMode.NewScenarioFromMap || mode == SimulationManager.UpdateMode.UpdateScenarioFromMap || t.m_terrainToolNotUsed == null)
                t.m_terrainToolNotUsed = new GenericGuide();
            if (mode == SimulationManager.UpdateMode.NewGameFromMap || mode == SimulationManager.UpdateMode.NewScenarioFromMap || mode == SimulationManager.UpdateMode.UpdateScenarioFromMap || t.m_notEnoughDirt == null)
                t.m_notEnoughDirt = new GenericGuide();
            if (mode == SimulationManager.UpdateMode.NewGameFromMap || mode == SimulationManager.UpdateMode.NewScenarioFromMap || mode == SimulationManager.UpdateMode.UpdateScenarioFromMap || t.m_tooMuchDirt == null)
                t.m_tooMuchDirt = new GenericGuide();
            lm.m_loadingProfilerSimulation.EndLoading();

            OstatniRaport = "równolegle: " + pracownikow + " wątków, kafli z wyprzedzeniem " + zatwierdzonych + " (w tym liczonych ponownie " + ponownie
                + ", z zapisami RawHeights2 " + kafliZZapisami + ", pauz MoveNode " + pauz + ", unieważnień " + uniewaznien + ", odrzuconych wyników " + odrzuconych + "), po kolei " + poKolei
                + (pierwszyPowod != null ? " (" + pierwszyPowod + ")" : "") + ", " + zegar.ElapsedMilliseconds + " ms"
                + "; wątek gry: czekanie " + Ms(tCzekaj) + ", faza 2 " + Ms(tFaza2) + ", pauzy " + Ms(tPauza) + "; faza 1 na wątkach: " + liczen + " liczeń, razem " + Ms(tFaza1) + " (średnio " + (liczen > 0 ? tFaza1 / liczen * 1000 / Stopwatch.Frequency : 0) + " ms)";
            Czas = (zegar.ElapsedMilliseconds / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s (" + pracownikow + (Mod.PL ? " wątków)" : " threads)");
            Log.Info("teren: " + OstatniRaport);
            if (Ustawienia.Diag) { var sbm = new System.Text.StringBuilder("teren: faza 1 wg menedżerów:"); lock (czasMen) foreach (var kv in czasMen) sbm.Append(" ").Append(kv.Key).Append(" ").Append(Ms(kv.Value)).Append(";"); Log.Info(sbm.ToString()); }
            Stan = 2;
            return true;
        }

        static readonly Dictionary<string, long> czasMen = new Dictionary<string, long>();
        static long[] f1Kafla = new long[81]; static int[] n1Kafla = new int[81];
        static string Ms(long ticki) => (ticki * 1000 / Stopwatch.Frequency) + " ms";

        static Kontekst Czekaj(int kafel)
        {
            lock (zamek)
            {
                while (true)
                {
                    var k = wyniki[kafel];
                    if (k != null) return k;
                    if (stop && pracujacych == 0) return null;
                    Monitor.Wait(zamek);
                }
            }
        }

        static void Pracuj()
        {
            try
            {
                while (true)
                {
                    int kafel, ep; Kontekst k;
                    lock (zamek)
                    {
                        // Bez wyjścia przy nastepny == 81: unieważnienie może cofnąć kolejkę. Koniec tylko przez stop.
                        // Najniższy kafel w oknie bez wyniku i nieliczony (po unieważnieniu luki wypełniają się od początku).
                        while (true)
                        {
                            kafel = -1;
                            if (stop) break;
                            if (!pauza && wolne.Count > 0)
                            {
                                int gora = Math.Min(81, zatwierdzone + rozmiarPuli);
                                for (int p = zatwierdzone; p < gora; p++) if (wyniki[p] == null && !wTrakcie[p]) { kafel = p; break; }
                                if (kafel >= 0) break;
                            }
                            Monitor.Wait(zamek);
                        }
                        if (stop) break;
                        wTrakcie[kafel] = true;
                        k = wolne.Pop();
                        ep = epoka; wFazie++;
                    }
                    k.Niebezpieczne = false; k.Powod = null; k.Blad = null; k.Ponownie = false;
                    long s0 = Stopwatch.GetTimestamp();
                    Kontekst.Biezacy = k;
                    try { Faza1(tm, k, kafel / 9, kafel % 9); }
                    catch (Exception e) { k.Blad = e; }
                    finally { Kontekst.Biezacy = null; }
                    lock (zamek)
                    {
                        wFazie--; liczen++; wTrakcie[kafel] = false; tFaza1 += Stopwatch.GetTimestamp() - s0; f1Kafla[kafel] = Stopwatch.GetTimestamp() - s0; n1Kafla[kafel]++;
                        if (ep != epoka) wolne.Push(k); else wyniki[kafel] = k; // wynik ze starej epoki → do kosza
                        Monitor.PulseAll(zamek);
                    }
                }
            }
            catch (Exception e) { Log.Info("teren: wątek roboczy: " + e); }
            finally
            {
                lock (zamek) { pracujacych--; Monitor.PulseAll(zamek); }
            }
        }

        // ===== Faza 1: TerrainModify.UpdateArea(int…) + oryginalna 1. część UpdateAreaImplementation, we własnych buforach =====
        static void Faza1(TerrainManager instance, Kontekst kx, int ti, int tj)
        {
            int minX = tj * K, minZ = ti * K, maxX = (tj + 1) * K, maxZ = (ti + 1) * K;
            TerrainArea heightsModified = kx.ObszarW, surfaceModified = kx.ObszarP, zonesModified = kx.ObszarS;
            heightsModified.Reset(); surfaceModified.Reset(); zonesModified.Reset();
            kx.ModW = kx.ModP = kx.ModS = true;
            kx.Log.Clear();
            Array.Clear(kx.Odczyt, 0, kx.Odczyt.Length);
            for (int p = 0; p < 81; p++) kx.Detal[p] = instance.m_patches[p].m_simDetailIndex;

            // Widok RawHeights2: stan gry po zatwierdzonych kaflach + kopie RawHeights dla kafli aż do tego.
            int kafel = ti * 9 + tj;
            var real = instance.RawHeights2;
            lock (zamekRaw2)
            {
                Array.Copy(real, kx.WidokRaw2, real.Length);
                kx.ZnaneDo = raw2Do;
            }
            for (int q = kx.ZnaneDo; q < kafel; q++) KopiujRaw(instance.RawHeights, kx.WidokRaw2, q);

            heightsModified.AddArea(minX, minZ, maxX, maxZ);
            if (((heightsModified.m_maxX - heightsModified.m_minX << 2) + 1) * ((heightsModified.m_maxZ - heightsModified.m_minZ << 2) + 1) > kx.Wysokosci.Length)
            { heightsModified.m_maxX = Mathf.Min(heightsModified.m_maxX, heightsModified.m_minX + 120 + 8); heightsModified.m_maxZ = Mathf.Min(heightsModified.m_maxZ, heightsModified.m_minZ + 120 + 8); }
            surfaceModified.AddArea(minX, minZ, maxX, maxZ);
            if (((surfaceModified.m_maxX - surfaceModified.m_minX << 2) + 1) * ((surfaceModified.m_maxZ - surfaceModified.m_minZ << 2) + 1) > kx.Powierzchnia.Length)
            { surfaceModified.m_maxX = Mathf.Min(surfaceModified.m_maxX, surfaceModified.m_minX + 120 + 8); surfaceModified.m_maxZ = Mathf.Min(surfaceModified.m_maxZ, surfaceModified.m_minZ + 120 + 8); }
            zonesModified.AddArea(minX, minZ, maxX, maxZ);
            if (((zonesModified.m_maxX - zonesModified.m_minX << 2) + 1) * ((zonesModified.m_maxZ - zonesModified.m_minZ << 2) + 1) > kx.Strefy.Length)
            { zonesModified.m_maxX = Mathf.Min(zonesModified.m_maxX, zonesModified.m_minX + 120 + 8); zonesModified.m_maxZ = Mathf.Min(zonesModified.m_maxZ, zonesModified.m_minZ + 120 + 8); }

            // Oryginalny kod gry (kopiuje RawHeights→widok, wypełnia bufory, UpdateBounds, TerrainUpdated menedżerów).
            Faza1Oryg();
        }

        // Faza 1 gry kopiuje RawHeights → RawHeights2 na całym obszarze kafla (granice włącznie).
        static void KopiujRaw(ushort[] raw, ushort[] raw2, int kafel)
        {
            int i = kafel / 9, j = kafel % 9;
            for (int z = i * K; z <= (i + 1) * K; z++)
            {
                int w = z * 1081;
                Array.Copy(raw, w + j * K, raw2, w + j * K, K + 1);
            }
        }

        static void KopiujObszar(TerrainArea z, TerrainArea d)
        {
            d.m_minX = z.m_minX; d.m_maxX = z.m_maxX; d.m_minZ = z.m_minZ; d.m_maxZ = z.m_maxZ;
            d.m_min = z.m_min; d.m_max = z.m_max;
            int r = z.m_resolution;
            for (int x = z.m_minX; x <= z.m_maxX; x++) { d.m_limits[x - z.m_x] = z.m_limits[x - z.m_x]; d.m_limits[x + r - z.m_x] = z.m_limits[x + r - z.m_x]; }
            for (int q = z.m_minZ; q <= z.m_maxZ; q++) { d.m_limits[q + r * 2 - z.m_z] = z.m_limits[q + r * 2 - z.m_z]; d.m_limits[q + r * 3 - z.m_z] = z.m_limits[q + r * 3 - z.m_z]; }
        }

        // ===== Faza 2: oryginalna 2. część UpdateAreaImplementation, na wątku gry, w kolejności gry =====
        static void Faza2(TerrainManager instance, Kontekst kx)
        {
            KopiujObszar(kx.ObszarW, instance.m_heightsModified);
            KopiujObszar(kx.ObszarP, instance.m_surfaceModified);
            KopiujObszar(kx.ObszarS, instance.m_zonesModified);
            instance.m_modifyingHeights = true;
            instance.m_modifyingSurface = true;
            instance.m_modifyingZones = true;
            zatwierdzany = kx;
            try { Faza2Oryg(); }
            finally { zatwierdzany = null; }
        }
    }
}
