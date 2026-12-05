using System;
using System.Collections.Generic;
using ColossalFramework;

namespace Wczytywanie
{
    // Prywatne bufory jednego wątku roboczego. TerrainModify (ApplyQuad itd.) po przeróbce sięga po bufory
    // przez metody poniżej: na wątku roboczym dostaje własne, na każdym innym – oryginalne pola gry.
    internal sealed class Kontekst
    {
        [ThreadStatic] internal static Kontekst Biezacy;

        internal readonly TerrainModify.HeightModification[] Wysokosci;
        internal readonly TerrainManager.SurfaceCell[] Powierzchnia;
        internal readonly TerrainModify.ZoneModification[] Strefy;
        internal readonly TerrainArea ObszarW = new TerrainArea(0, 0, 1081);
        internal readonly TerrainArea ObszarP = new TerrainArea(0, 0, 1080);
        internal readonly TerrainArea ObszarS = new TerrainArea(0, 0, 1080);
        internal bool ModW, ModP, ModS;
        // RawHeights2 tak, jak gra widzi je przed fazą 1 danego kafla: kafle wcześniejsze (i bieżący) mają już
        // skopiowane RawHeights, dalsze – wartości z zapisu. Zapis do niego (ApplyQuad z RawHeight) = kafel po kolei.
        internal readonly ushort[] WidokRaw2;
        internal int ZnaneDo;                 // widok zawiera stan gry po zatwierdzeniu kafli < ZnaneDo
        internal readonly System.Collections.Generic.List<int> Log = new System.Collections.Generic.List<int>(); // zapisy RawHeights2: indeks, wartość
        internal readonly int[] Detal = new int[81];
        internal volatile bool Niebezpieczne;
        internal bool Ponownie;
        internal string Powod;
        internal Exception Blad;

        internal Kontekst(TerrainManager tm)
        {
            Wysokosci = new TerrainModify.HeightModification[tm.m_tempHeights.Length];
            Powierzchnia = new TerrainManager.SurfaceCell[tm.m_tempSurface.Length];
            Strefy = new TerrainModify.ZoneModification[tm.m_tempZones.Length];
            WidokRaw2 = new ushort[tm.RawHeights2.Length];
        }

        internal void Oznacz(string powod)
        {
            if (!Niebezpieczne) Powod = powod;
            Niebezpieczne = true;
        }

        // ---- metody wstawiane przez transpiler w miejsce ldfld / get_RawHeights2 ----
        public static TerrainModify.HeightModification[] TempHeights(TerrainManager tm) { var k = Biezacy; return k != null ? k.Wysokosci : tm.m_tempHeights; }
        public static TerrainManager.SurfaceCell[] TempSurface(TerrainManager tm) { var k = Biezacy; return k != null ? k.Powierzchnia : tm.m_tempSurface; }
        public static TerrainModify.ZoneModification[] TempZones(TerrainManager tm) { var k = Biezacy; return k != null ? k.Strefy : tm.m_tempZones; }
        public static TerrainArea HeightsModified(TerrainManager tm) { var k = Biezacy; return k != null ? k.ObszarW : tm.m_heightsModified; }
        public static TerrainArea SurfaceModified(TerrainManager tm) { var k = Biezacy; return k != null ? k.ObszarP : tm.m_surfaceModified; }
        public static TerrainArea ZonesModified(TerrainManager tm) { var k = Biezacy; return k != null ? k.ObszarS : tm.m_zonesModified; }
        public static bool ModifyingHeights(TerrainManager tm) { var k = Biezacy; return k != null ? k.ModW : tm.m_modifyingHeights; }
        public static bool ModifyingSurface(TerrainManager tm) { var k = Biezacy; return k != null ? k.ModP : tm.m_modifyingSurface; }
        public static bool ModifyingZones(TerrainManager tm) { var k = Biezacy; return k != null ? k.ModS : tm.m_modifyingZones; }
        // NetNode.UpdateJunctionTerrain używa statycznych buforów roboczych Vector3[8] – na wątku roboczym własne.
        internal readonly UnityEngine.Vector3[] BuforPoz = new UnityEngine.Vector3[8], BuforKier = new UnityEngine.Vector3[8];
        internal static UnityEngine.Vector3[] OryginalPoz, OryginalKier;
        public static UnityEngine.Vector3[] PozWezla() { var k = Biezacy; return k != null ? k.BuforPoz : OryginalPoz; }
        public static UnityEngine.Vector3[] KierWezla() { var k = Biezacy; return k != null ? k.BuforKier : OryginalKier; }
        // Building.TerrainUpdated: statyczna maska komórek TempMask (ushort[16]).
        internal static ushort[] OryginalMaska;
        private ushort[] maska;
        public static ushort[] MaskaBudynku() { var k = Biezacy; if (k == null) return OryginalMaska; return k.maska ?? (k.maska = new ushort[OryginalMaska.Length]); }

        // Zapisy flag (stfld) w kodzie fazy 1.
        public static void UstawModifyingHeights(TerrainManager tm, bool v) { var k = Biezacy; if (k != null) k.ModW = v; else tm.m_modifyingHeights = v; }
        public static void UstawModifyingSurface(TerrainManager tm, bool v) { var k = Biezacy; if (k != null) k.ModP = v; else tm.m_modifyingSurface = v; }
        public static void UstawModifyingZones(TerrainManager tm, bool v) { var k = Biezacy; if (k != null) k.ModS = v; else tm.m_modifyingZones = v; }
        public static ushort[] RawHeights2(TerrainManager tm)
        {
            var k = Biezacy;
            if (k == null) return tm.RawHeights2;
            return k.WidokRaw2;
        }
        // Zamiast stelem.i2 przy zapisie RawHeights2 w ApplyQuad: zapis + dziennik (na wątku roboczym).
        public static void ZapiszRaw2(ushort[] a, int i, int v)
        {
            a[i] = (ushort)v;
            var k = Biezacy;
            if (k != null) { k.Log.Add(i); k.Log.Add((ushort)v); }
        }
        // Komórki RawHeights2 przeczytane w fazie 1 (bit na komórkę) – czy zapisy wcześniejszych kafli mogły zmienić wynik.
        internal readonly ulong[] Odczyt = new ulong[(1081 * 1081 + 63) / 64];
        // Zamiast ldelem.u2 w metodach czytających RawHeights2: odczyt + znacznik (tylko dla widoku tego wątku).
        public static ushort CzytajU2(ushort[] a, int i)
        {
            var k = Biezacy;
            if (k != null && ReferenceEquals(a, k.WidokRaw2)) k.Odczyt[i >> 6] |= 1UL << (i & 63);
            return a[i];
        }
        internal bool Czytal(List<int> zapisy)
        {
            for (int n = 0; n < zapisy.Count; n++) { int i = zapisy[n]; if ((Odczyt[i >> 6] & (1UL << (i & 63))) != 0) return true; }
            return false;
        }

        // Odczyt pola m_rawHeights2 w metodach TerrainManager (SampleRawHeight(Smooth), GetSurfaceHeight, HasWater…).
        public static ushort[] Raw2Odczyt(TerrainManager tm)
        {
            var k = Biezacy;
            return k != null ? k.WidokRaw2 : tm.RawHeights2;
        }
    }
}
