using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using CitiesHarmony.API;
using ColossalFramework;
using HarmonyLib;

namespace Wczytywanie
{
    // Więcej czasu na klatkę dla pracy wczytywania na wątku głównym.
    //
    // Gra wykonuje kolejkę zadań wczytywania (m.in. UpdateRenderGroup – wysyłanie siatek 2025 grup miasta do karty
    // graficznej, ~17 s w dużym mieście) w LoadingManager.Update, ale tylko przez 10 ms na klatkę; resztę klatki
    // zajmuje rysowanie ekranu wczytywania. Te zadania muszą iść na wątku głównym (Unity), więc nie dzielimy ich na
    // rdzenie – dajemy im więcej czasu w każdej klatce. Kolejność i wynik zadań są te same; ekran wczytywania
    // odświeża się po prostu rzadziej. Tylko podczas wczytywania miasta.
    internal static class Klatka
    {
        internal const int BudzetMs = 100;
        private const string Id = "nerdtv.wczytywanie.klatka";
        private static readonly MethodInfo mBudzet = AccessTools.Method(typeof(Klatka), nameof(Budzet));
        private static readonly FieldInfo fOstatnia = AccessTools.Field(typeof(RenderManager), "m_lastUpdatedGroup");
        internal static bool Zalozone;

        // Wywoływane z kodu gry zamiast stałej 10.
        public static int Budzet() => Ustawienia.Klatka && Okienko.WczytujeMiasto ? BudzetMs : 10;

        internal static void Zastosuj()
        {
            try
            {
                var h = new Harmony(Id);
                // Dokładnie LoadingManager.Update() – sama nazwa jest niejednoznaczna (Update jest też w klasie bazowej).
                MethodInfo upd = null;
                var nazwy = new List<string>();
                foreach (var m in typeof(LoadingManager).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    if (m.Name.IndexOf("Update", StringComparison.Ordinal) >= 0) nazwy.Add(m.Name + "/" + m.GetParameters().Length);
                    // FPS Booster przemianowuje Update na FpsBoosterUpdate i woła ją sam – łatamy tę metodę, którą gra faktycznie ma.
                    if ((m.Name == "Update" || m.Name == "FpsBoosterUpdate") && m.GetParameters().Length == 0) upd = m;
                }
                if (upd == null) { Log.Info("klatka: brak LoadingManager.Update (widoczne: " + string.Join(", ", nazwy.ToArray()) + ")"); return; }
                h.Patch(upd, transpiler: new HarmonyMethod(typeof(Klatka), nameof(Przerob)));
                Log.Info("klatka: łatka " + (Zalozone ? "założona" : "NIE założona (inny mod zmienił LoadingManager.Update)"));
            }
            catch (Exception e) { Log.Info("klatka: " + e.Message); }
        }

        internal static void Cofnij()
        {
            try { new Harmony(Id).UnpatchAll(Id); } catch { }
            Zalozone = false;
        }

        private static IEnumerable<CodeInstruction> Przerob(IEnumerable<CodeInstruction> kod)
        {
            var lista = new List<CodeInstruction>(kod);
            var miejsca = new List<int>();
            for (int i = 1; i < lista.Count; i++)
            {
                // ... m_stopWatch.ElapsedMilliseconds < 10L  →  ... < (long)Klatka.Budzet()
                var poprz = lista[i - 1];
                if (poprz.opcode == OpCodes.Callvirt && poprz.operand is MethodInfo m && m.Name == "get_ElapsedMilliseconds"
                    && Stala(lista[i]) == 10)
                    miejsca.Add(i);
            }
            // Zakładamy tylko, gdy oba miejsca znalezione – inaczej kod gry zmienił ktoś inny i nic nie ruszamy.
            Zalozone = miejsca.Count == 2;
            if (Zalozone)
                foreach (int i in miejsca) { lista[i].opcode = OpCodes.Call; lista[i].operand = mBudzet; }
            return lista;
        }

        private static int Stala(CodeInstruction c)
        {
            if (c.opcode.Name == "ldc.i4.s" || c.opcode.Name == "ldc.i4") return Convert.ToInt32(c.operand);
            return -1;
        }

        // Postęp grafiki miasta dla okienka: ile z 2025 grup jest już na karcie graficznej.
        internal static int Grupy
        {
            get
            {
                try { return Singleton<RenderManager>.exists ? (int)fOstatnia.GetValue(Singleton<RenderManager>.instance) + 1 : 0; }
                catch { return 0; }
            }
        }
    }
}
