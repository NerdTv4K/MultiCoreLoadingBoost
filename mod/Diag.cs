using System.Collections.Generic;
using System.IO;
using ColossalFramework.IO;

namespace Wczytywanie
{
    // TEST: suma danych terenu po każdym kaflu – porównanie czystej gry z naszym liczeniem.
    internal static class Diag
    {
        internal static bool Waniliowe;
        internal static string Zrodlo = "";
        static readonly List<string> linie = new List<string>();

        internal static void Start() { linie.Clear(); Waniliowe = false; }

        static ulong F(ulong h, int v) { h ^= (uint)v; return h * 1099511628211UL; }

        internal static void Kafel(TerrainManager t, int kafel)
        {
            if (!Ustawienia.Diag) return;
            int i = kafel / 9, j = kafel % 9;
            ulong hF = 14695981039346656037UL, hB = hF, hD = hF, hS = hF;
            var fin = t.FinalHeights; var bt = t.BlockHeightTargets;
            for (int z = i * 120; z <= (i + 1) * 120; z++)
                for (int x = j * 120; x <= (j + 1) * 120; x++) { int n = z * 1081 + x; hF = F(hF, fin[n]); hB = F(hB, bt[n]); }
            int d = t.m_patches[kafel].m_simDetailIndex;
            if (d != 0)
            {
                int o = (d - 1) * 481 * 481;
                for (int n = 0; n < 481 * 481; n++) hD = F(hD, t.m_detailHeights[o + n]);
                int o2 = (d - 1) * 480 * 480;
                for (int n = 0; n < 480 * 480; n++)
                {
                    var c = t.m_detailSurface[o2 + n];
                    hS = F(hS, c.m_clipped | c.m_ruined << 8 | c.m_gravel << 16 | c.m_field << 24);
                    hS = F(hS, c.m_pavementA | c.m_pavementB << 8);
                }
            }
            linie.Add(kafel + Zrodlo + " d" + d +" F=" + hF.ToString("X16") + " B=" + hB.ToString("X16") + " D=" + hD.ToString("X16") + " S=" + hS.ToString("X16"));
        }

        internal static void Zapisz(string nazwa)
        {
            if (!Ustawienia.Diag) return;
            try { File.WriteAllLines(Path.Combine(DataLocation.localApplicationData, "Wczytywanie_kafle_" + nazwa + ".txt"), linie.ToArray()); } catch { }
            linie.Clear();
        }
    }
}
