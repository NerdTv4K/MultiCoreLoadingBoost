using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace Wczytywanie
{
    // Łatki Harmony dla równoległego terenu.
    internal static class Teren
    {
        internal const string Id = "nerdtv.wczytywanie";
        internal static bool Gotowe;           // łatki założone bez błędu
        internal static string BladPrzerobki;  // transpiler znalazł coś, czego nie umie bezpiecznie przerobić

        static readonly Dictionary<FieldInfo, MethodInfo> Zamiany = new Dictionary<FieldInfo, MethodInfo>();
        static readonly Dictionary<FieldInfo, MethodInfo> ZamianyZapis = new Dictionary<FieldInfo, MethodInfo>();

        // Porównanie kodów IL po wartości (operator == na OpCode w Mono gry bywa zawodny).
        static bool Jest(OpCode a, OpCode b) => a.Value == b.Value;
        // Limit Changer (tryb pełny) przepisuje DLL innych modów: OpCodes.Stelem_I2 → Stelem_I4, Ldelem_U2 → Ldelem_U4.
        // Dla tych dwóch kodów porównujemy więc nazwę zapisaną tekstem.
        static bool Jest(OpCode a, string nazwa) => a.Name == nazwa;

        // ldfld pola TerrainManager → odczyt przez Kontekst; stfld flagi m_modifying* → zapis przez Kontekst.
        // Zwraca opis błędu albo null.
        static string PrzerobPole(CodeInstruction ins)
        {
            if (!(ins.operand is FieldInfo f) || !Zamiany.TryGetValue(f, out var m)) return null;
            if (Jest(ins.opcode, OpCodes.Ldfld)) { ins.opcode = OpCodes.Call; ins.operand = m; return null; }
            if (Jest(ins.opcode, OpCodes.Stfld) && ZamianyZapis.TryGetValue(f, out var s)) { ins.opcode = OpCodes.Call; ins.operand = s; return null; }
            return ins.opcode + " " + f.Name;
        }
        static MethodInfo getRaw2, zamRaw2, zamRaw2Odczyt, zapiszRaw2, mgrTerrainUpdated;
        static readonly MethodInfo czytajU2 = AccessTools.Method(typeof(Kontekst), nameof(Kontekst.CzytajU2));
        static FieldInfo polRaw2;
        static readonly HashSet<string> CzytajaRaw2 = new HashSet<string> { "SampleRawHeight", "SampleRawHeightSmooth", "GetSurfaceHeight", "HasWater", "WaterLevel", "GetShorePos" };

        static IEnumerable<CodeInstruction> PrzerobOdczytRaw2(IEnumerable<CodeInstruction> kod, MethodBase original)
        {
            foreach (var ins in kod)
            {
                if (ins.operand is FieldInfo f && f == polRaw2)
                {
                    if (Jest(ins.opcode, OpCodes.Ldfld)) { ins.opcode = OpCodes.Call; ins.operand = zamRaw2Odczyt; }
                    else BladPrzerobki = original.Name + ": " + ins.opcode + " m_rawHeights2";
                }
                // Każdy odczyt ushort[] przez CzytajU2 – znacznik czytanych komórek widoku RawHeights2.
                else if (Jest(ins.opcode, "ldelem.u2")) { ins.opcode = OpCodes.Call; ins.operand = czytajU2; }
                yield return ins;
            }
        }

        internal static readonly HashSet<string> Pomijane = new HashSet<string> { "UpdateArea", "UpdateAreaImplementation", "BeginUpdateArea", "EndUpdateArea", "RefreshAllModifications" };

        // 12.12 (1.0.3): łatki terenu są potrzebne tylko przy wczytywaniu (TerrainManager.UpdateData). Wcześniej zostawały
        // na całą grę – Move It przy przesuwaniu węzła szedł przez nasze przeróbki TerrainModify/NetNode/MoveNode razem
        // z łatkami 81 Tiles 2 i gra zwalniała do zera (zgłoszenie DrBeast: bez naszego moda Move It działa).
        // Teraz: przygotowanie raz (OnEnabled), łatki zakładane przed LoadLevel i zdejmowane zaraz po wczytaniu.
        static bool przygotowane;
        static string bladPrzygotowania;
        internal static bool Zalozone;

        internal static void Zastosuj()
        {
            try { Przygotuj(); }
            catch (Exception e) { przygotowane = false; Gotowe = false; Log.Info("teren wyłączony (błąd przygotowania): " + e); }
        }

        static void Przygotuj()
        {
            if (przygotowane) return;
            var tm = typeof(TerrainManager);
            Zamiany.Clear(); ZamianyZapis.Clear(); BladPrzerobki = null;
                foreach (var n in new[] { "m_tempHeights", "m_tempSurface", "m_tempZones", "m_heightsModified", "m_surfaceModified", "m_zonesModified", "m_modifyingHeights", "m_modifyingSurface", "m_modifyingZones" })
                {
                    var f = AccessTools.Field(tm, n);
                    var m = AccessTools.Method(typeof(Kontekst), n.Substring(2, 1).ToUpper() + n.Substring(3));
                    if (f == null || m == null) throw new Exception("brak " + n);
                    Zamiany[f] = m;
                    if (n.StartsWith("m_modifying"))
                    {
                        var s = AccessTools.Method(typeof(Kontekst), "Ustaw" + n.Substring(2, 1).ToUpper() + n.Substring(3));
                        if (s == null) throw new Exception("brak Ustaw " + n);
                        ZamianyZapis[f] = s;
                    }
                }
                getRaw2 = AccessTools.PropertyGetter(tm, "RawHeights2");
                zamRaw2 = AccessTools.Method(typeof(Kontekst), nameof(Kontekst.Raw2Odczyt));
                zapiszRaw2 = AccessTools.Method(typeof(Kontekst), nameof(Kontekst.ZapiszRaw2));
                mgrTerrainUpdated = AccessTools.Method(tm, "Managers_TerrainUpdated");

                // Dwie kopie oryginalnego UpdateAreaImplementation (bez cudzych łatek), pocięte na fazy.
                var uai = AccessTools.Method(typeof(TerrainModify), "UpdateAreaImplementation");
                Harmony.ReversePatch(uai, new HarmonyMethod(AccessTools.Method(typeof(Rownolegle), nameof(Rownolegle.Faza1Oryg))), AccessTools.Method(typeof(Teren), nameof(TransFaza1)));
                Harmony.ReversePatch(uai, new HarmonyMethod(AccessTools.Method(typeof(Rownolegle), nameof(Rownolegle.Faza2Oryg))), AccessTools.Method(typeof(Teren), nameof(TransFaza2)));
                polRaw2 = AccessTools.Field(tm, "m_rawHeights2");
                zamRaw2Odczyt = AccessTools.Method(typeof(Kontekst), nameof(Kontekst.Raw2Odczyt));
                polePoz = AccessTools.Field(typeof(NetNode), "m_posBufferSimulation");
                poleKier = AccessTools.Field(typeof(NetNode), "m_deltaDirBufferSimulation");
                poleMaski = AccessTools.Field(typeof(Building), "TempMask");
                if (polePoz == null || poleKier == null) throw new Exception("brak buforów NetNode");
                if (poleMaski == null) throw new Exception("brak Building.TempMask");
                bladPrzygotowania = BladPrzerobki;
                przygotowane = true;
                Log.Info(bladPrzygotowania == null ? "teren: przygotowany (łatki zakładane tylko na czas wczytywania)" : "teren wyłączony: " + bladPrzygotowania);
        }

        // Przed wczytaniem miasta (LoadingManager.LoadLevel).
        internal static void Zaloz()
        {
            // Never stack hooks on top of an interrupted cleanup.
            if (Zalozone && !Gotowe) Cofnij();
            if (Zalozone) return;
            if (!przygotowane || bladPrzygotowania != null || !Ustawienia.Teren) { Gotowe = false; return; }
            try
            {
                var h = new Harmony(Id);
                var tm = typeof(TerrainManager);
                BladPrzerobki = null;
                Zalozone = true;
                var trans = new HarmonyMethod(typeof(Teren), nameof(Przerob));
                var straz = new HarmonyMethod(typeof(Teren), nameof(Straz));
                foreach (var m in typeof(TerrainModify).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (m.IsGenericMethodDefinition || m.GetMethodBody() == null) continue;
                    if (Pomijane.Contains(m.Name)) h.Patch(m, prefix: straz);
                    else h.Patch(m, transpiler: trans);
                }
                // Metody czytające pole m_rawHeights2 (lista z przeglądu IL gry).
                var trans2 = new HarmonyMethod(typeof(Teren), nameof(PrzerobOdczytRaw2));
                foreach (var m in AccessTools.GetDeclaredMethods(tm))
                    if (CzytajaRaw2.Contains(m.Name)) h.Patch(m, transpiler: trans2);
                // Wszystkie przeciążenia (Limit Changer w trybie pełnym może dodać wersje z uint).
                foreach (var m in AccessTools.GetDeclaredMethods(typeof(NetNode)))
                    if (m.Name == "CheckHeightOffset") h.Patch(m, prefix: straz);
                // Statyczne bufory robocze skrzyżowań → osobne na wątek.
                Kontekst.OryginalPoz = (UnityEngine.Vector3[])polePoz.GetValue(null);
                Kontekst.OryginalKier = (UnityEngine.Vector3[])poleKier.GetValue(null);
                int skrz = 0;
                foreach (var m in AccessTools.GetDeclaredMethods(typeof(NetNode)))
                    if (m.Name == "UpdateJunctionTerrain") { h.Patch(m, transpiler: new HarmonyMethod(typeof(Teren), nameof(PrzerobBuforyWezla))); skrz++; }
                if (skrz == 0) BladPrzerobki = "brak NetNode.UpdateJunctionTerrain";
                // Building.TerrainUpdated (statyczna) – wspólna maska komórek TempMask → osobna na wątek.
                Kontekst.OryginalMaska = (ushort[])poleMaski.GetValue(null);
                int bud = 0;
                foreach (var m in AccessTools.GetDeclaredMethods(typeof(Building)))
                    if (m.Name == "TerrainUpdated" && m.IsStatic) { h.Patch(m, transpiler: new HarmonyMethod(typeof(Teren), nameof(PrzerobBuforyWezla))); bud++; }
                if (bud == 0) BladPrzerobki = "brak statycznego Building.TerrainUpdated";
                foreach (var m in AccessTools.GetDeclaredMethods(typeof(NetManager)))
                    if (m.Name == "MoveNode")
                    {
                        // 1.0.4 (GitHub #2): typowane łatki zamiast object[] __args. Harmony przy __args po łatce
                        // zapisuje kopię argumentów z powrotem do parametrów ref – w prywatnym MoveNode(node, ref NetNode, pos)
                        // przywracało to stary m_nextGridNode i węzły wypadały z m_nodeGrid (niebo zamiast drogi).
                        var p = m.GetParameters();
                        string sufiks = p.Length > 0 && p[0].ParameterType == typeof(ushort) ? "16" : p.Length > 0 && p[0].ParameterType == typeof(uint) ? "32" : null;
                        int iPoz = Array.FindIndex(p, x => x.ParameterType == typeof(UnityEngine.Vector3) && x.Name == "position");
                        if (sufiks == null || iPoz < 0) { BladPrzerobki = "nietypowe NetManager.MoveNode(" + string.Join(", ", Array.ConvertAll(p, x => x.ParameterType.Name + " " + x.Name)) + ")"; continue; }
                        h.Patch(m, prefix: new HarmonyMethod(typeof(Teren), "PrzedMoveNode" + sufiks), postfix: new HarmonyMethod(typeof(Teren), "PoMoveNode" + sufiks));
                    }
                h.Patch(AccessTools.Method(tm, "UpdateData"), prefix: new HarmonyMethod(typeof(Teren), nameof(PrzedUpdateData)) { priority = Priority.Low });
                h.Patch(AccessTools.Method(tm, "UpdateData"), postfix: new HarmonyMethod(typeof(Teren), nameof(PoUpdateData)));
                h.Patch(AccessTools.Method(typeof(TerrainModify), "UpdateArea", new[] { typeof(int), typeof(int), typeof(int), typeof(int), typeof(bool), typeof(bool), typeof(bool) }), postfix: new HarmonyMethod(typeof(Teren), nameof(PoUpdateArea)));
                Gotowe = BladPrzerobki == null;
                Log.Info(Gotowe ? "łatki terenu założone (na czas wczytywania)" : "teren wyłączony: " + BladPrzerobki);
                if (!Gotowe) Cofnij();   // nie zostawiamy częściowo przerobionego kodu gry
            }
            catch (Exception e)
            {
                Cofnij();
                Log.Info("teren wyłączony (błąd łatek): " + e);
            }
        }

        static FieldInfo polePoz, poleKier, poleMaski;
        // Statyczne bufory robocze gry (NetNode, Building) → metody Kontekst zwracające bufor wątku.
        static IEnumerable<CodeInstruction> PrzerobBuforyWezla(IEnumerable<CodeInstruction> kod, MethodBase original)
        {
            int n = 0;
            foreach (var ins in kod)
            {
                if (ins.operand is FieldInfo f && (f == polePoz || f == poleKier || f == poleMaski))
                {
                    string nazwa = f == polePoz ? nameof(Kontekst.PozWezla) : f == poleKier ? nameof(Kontekst.KierWezla) : nameof(Kontekst.MaskaBudynku);
                    if (Jest(ins.opcode, OpCodes.Ldsfld)) { ins.opcode = OpCodes.Call; ins.operand = AccessTools.Method(typeof(Kontekst), nazwa); n++; }
                    else BladPrzerobki = original.Name + ": " + ins.opcode + " " + f.Name;
                }
                yield return ins;
            }
            if (n == 0) BladPrzerobki = original.Name + ": nie znaleziono buforów";
        }

        // Po wczytaniu miasta (i przy wyłączeniu moda): kod gry bez naszych łatek terenu.
        internal static void Cofnij()
        {
            Gotowe = false;
            if (!Zalozone) return;
            try
            {
                new Harmony(Id).UnpatchAll(Id);
            }
            catch (Exception e)
            {
                // Keep the cleanup obligation for disable or the next load.
                Log.Info("Terrain hook removal failed, will retry: " + e);
                return;
            }
            Zalozone = false;
            Log.Info("teren: łatki zdjęte po wczytaniu");
        }

        static IEnumerable<CodeInstruction> Przerob(IEnumerable<CodeInstruction> kod, MethodBase original)
        {
            bool czekamNaZapis = false;
            foreach (var ins in kod)
            {
                string blad;
                if (ins.operand is FieldInfo && (blad = PrzerobPole(ins)) != null)
                    BladPrzerobki = original.Name + ": " + blad;
                else if (ins.operand is MethodInfo g && g == getRaw2 && (Jest(ins.opcode, OpCodes.Callvirt) || Jest(ins.opcode, OpCodes.Call)))
                {
                    // ApplyQuad: instance.RawHeights2[i] = v → widok wątku + dziennik zapisów.
                    ins.opcode = OpCodes.Call; ins.operand = zamRaw2;
                    czekamNaZapis = true;
                }
                else if (czekamNaZapis && Jest(ins.opcode, "stelem.i2"))
                {
                    ins.opcode = OpCodes.Call; ins.operand = zapiszRaw2;
                    czekamNaZapis = false;
                }
                else if (czekamNaZapis && (Jest(ins.opcode, "ldelem.u2") || Jest(ins.opcode, OpCodes.Stloc) || Jest(ins.opcode, OpCodes.Stloc_S) || ins.opcode.FlowControl == FlowControl.Branch || ins.opcode.FlowControl == FlowControl.Cond_Branch))
                {
                    BladPrzerobki = original.Name + ": nietypowe użycie RawHeights2 (" + ins.opcode + ")";
                    czekamNaZapis = false;
                }
                yield return ins;
            }
            if (czekamNaZapis) BladPrzerobki = original.Name + ": brak zapisu po RawHeights2";
        }

        // Faza 1: oryginał do wywołania Managers_TerrainUpdated (zamienionego na naszą pętlę), potem return.
        static IEnumerable<CodeInstruction> TransFaza1(IEnumerable<CodeInstruction> kod)
        {
            int menedzerow = 0;
            foreach (var ins in kod)
            {
                string blad;
                if (ins.operand is FieldInfo && (blad = PrzerobPole(ins)) != null)
                    BladPrzerobki = "UpdateAreaImplementation/1: " + blad;
                else if (ins.operand is MethodInfo g && g == getRaw2)
                {
                    ins.opcode = OpCodes.Call; ins.operand = zamRaw2;
                }
                else if (Jest(ins.opcode, "ldelem.u2")) { ins.opcode = OpCodes.Call; ins.operand = czytajU2; }
                else if (ins.operand is MethodInfo h && h == mgrTerrainUpdated)
                {
                    ins.operand = AccessTools.Method(typeof(Rownolegle), nameof(Rownolegle.MenedzerowieFaza1));
                    menedzerow++;
                    yield return ins;
                    yield return new CodeInstruction(OpCodes.Ret);
                    continue;
                }
                yield return ins;
            }
            if (menedzerow != 1) BladPrzerobki = "UpdateAreaImplementation/1: wywołań Managers_TerrainUpdated = " + menedzerow;
        }

        // Faza 2: pierwszy skok (do pętli fazy 1) przekierowany za wywołanie Managers_TerrainUpdated;
        // bufory tymczasowe z zatwierdzanego kontekstu.
        static IEnumerable<CodeInstruction> TransFaza2(IEnumerable<CodeInstruction> kod, ILGenerator gen)
        {
            var lista = new List<CodeInstruction>(kod);
            int iM = lista.FindIndex(x => x.operand is MethodInfo h && h == mgrTerrainUpdated);
            int iBr = lista.FindIndex(x => Jest(x.opcode, OpCodes.Br) || Jest(x.opcode, OpCodes.Br_S));
            if (iM < 0 || iBr < 0 || iBr > iM || lista.FindLastIndex(x => x.operand is MethodInfo h && h == mgrTerrainUpdated) != iM)
            {
                BladPrzerobki = "UpdateAreaImplementation/2: nie znaleziono granicy faz";
                return lista;
            }
            // Cel pierwszego skoku = warunek pętli tuż przed UpdateBounds/Managers (sprawdzenie struktury).
            var cel = (Label)lista[iBr].operand;
            int iCel = lista.FindIndex(x => x.labels.Contains(cel));
            if (iCel < 0 || iM - iCel > 16 || iCel > iM)
            {
                BladPrzerobki = "UpdateAreaImplementation/2: nietypowa pętla (" + iCel + "/" + iM + ")";
                return lista;
            }
            var poMenedzerach = gen.DefineLabel();
            lista[iM + 1].labels.Add(poMenedzerach);
            lista[iBr].operand = poMenedzerach;
            int temp = 0;
            foreach (var ins in lista)
            {
                if (Jest(ins.opcode, OpCodes.Ldfld) && ins.operand is FieldInfo f && f.DeclaringType == typeof(TerrainManager) && f.Name.StartsWith("m_temp"))
                {
                    temp++;
                    if (f.Name == "m_tempHeights" && f.DeclaringType == typeof(TerrainManager)) { ins.opcode = OpCodes.Call; ins.operand = AccessTools.Method(typeof(Rownolegle), nameof(Rownolegle.F2TempHeights)); }
                    else if (f.Name == "m_tempSurface" && f.DeclaringType == typeof(TerrainManager)) { ins.opcode = OpCodes.Call; ins.operand = AccessTools.Method(typeof(Rownolegle), nameof(Rownolegle.F2TempSurface)); }
                    else if (f.Name == "m_tempZones" && f.DeclaringType == typeof(TerrainManager)) { ins.opcode = OpCodes.Call; ins.operand = AccessTools.Method(typeof(Rownolegle), nameof(Rownolegle.F2TempZones)); }
                }
            }
            Log.Info("faza 2: przekierowano odczytów buforów tymczasowych: " + temp);
            if (temp == 0) BladPrzerobki = "UpdateAreaImplementation/2: brak odczytów m_temp*";
            return lista;
        }

        // Na wątku roboczym: operacja, której nie wolno wykonać równolegle → pomiń i oznacz kafel do policzenia po kolei.
        static bool Straz(MethodBase __originalMethod)
        {
            var k = Kontekst.Biezacy;
            if (k == null) return true;
            k.Oznacz(__originalMethod.DeclaringType.Name + "." + __originalMethod.Name);
            return false;
        }

        // Typowane łatki MoveNode – parametry przez wartość, nic nie wraca do parametrów ref gry (GitHub #2).
        // Numer węzła: ushort (gra) albo uint (pełny tryb Limit Changera); pozycja po nazwie „position”.
        static bool PrzedMoveNode16(ushort __0, UnityEngine.Vector3 position) => PrzedMoveNode((int)__0, position);
        static bool PrzedMoveNode32(uint __0, UnityEngine.Vector3 position) => PrzedMoveNode((int)__0, position);
        static void PoMoveNode16(ushort __0) => PoMoveNode((int)__0);
        static void PoMoveNode32(uint __0) => PoMoveNode((int)__0);

        static bool PrzedMoveNode(int wezel, UnityEngine.Vector3 poz)
        {
            var k = Kontekst.Biezacy;
            if (k != null) { k.Oznacz("MoveNode"); return false; }
            Rownolegle.Wstrzymaj("MoveNode", wezel, poz);
            return true;
        }

        static void PoMoveNode(int wezel)
        {
            if (Kontekst.Biezacy != null) return;
            Rownolegle.PoMoveNode(wezel);
        }

        static bool PrzedUpdateData(TerrainManager __instance, SimulationManager.UpdateMode mode)
        {
            Diag.Start();
            if (!Gotowe || !Ustawienia.Teren) { Diag.Waniliowe = true; return true; }
            bool nasze = Rownolegle.Uruchom(__instance, mode);
            if (nasze) Diag.Zapisz("mod"); else Diag.Waniliowe = true;
            return !nasze;
        }

        static void PoUpdateData()
        {
            if (Diag.Waniliowe) { Diag.Zapisz("gra"); Diag.Waniliowe = false; }
        }

        static void PoUpdateArea(int minX, int minZ, int maxX, int maxZ)
        {
            if (!Diag.Waniliowe || Kontekst.Biezacy != null || maxX - minX != 120 || maxZ - minZ != 120 || minX % 120 != 0 || minZ % 120 != 0) return;
            Diag.Kafel(ColossalFramework.Singleton<TerrainManager>.instance, minZ / 120 * 9 + minX / 120);
        }
    }
}
