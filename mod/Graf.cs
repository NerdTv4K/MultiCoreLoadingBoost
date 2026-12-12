using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace Wczytywanie
{
    // Graf wywołań fazy 1 terenu: wszystkie metody gry (Assembly-CSharp, ColossalManaged), które mogą wykonać się
    // na naszych wątkach roboczych – od TerrainUpdated menedżerów w głąb (wywołania call/callvirt/newobj z IL),
    // razem z nadpisaniami metod wirtualnych (np. NetAI → RoadAI). Cudza łatka Harmony na którejkolwiek z nich
    // → teren liczy zwykły kod gry (Rownolegle.ObcyPatch).
    internal static class Graf
    {
        static readonly Dictionary<short, OpCode> kody = new Dictionary<short, OpCode>();
        static Dictionary<MethodInfo, List<MethodInfo>> nadpisania;

        static Graf()
        {
            foreach (var f in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
                if (f.GetValue(null) is OpCode o) kody[o.Value] = o;
        }

        static bool NaszaGra(Assembly a)
        {
            string n = a.GetName().Name;
            return n == "Assembly-CSharp" || n == "ColossalManaged";
        }

        internal static HashSet<MethodBase> Osiagalne(ITerrainManager[] menedzery)
        {
            var wynik = new HashSet<MethodBase>();
            var kolejka = new Queue<MethodBase>();
            // Metody, których ciało na wątku roboczym pomija prefiks Straz (cudze prefiksy/postfiksy i tak się wykonają,
            // więc metoda jest w zbiorze, ale w głąb nie schodzimy).
            var bezCiala = new HashSet<MethodBase>();
            foreach (var m in typeof(TerrainModify).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (Teren.Pomijane.Contains(m.Name)) bezCiala.Add(m);
            foreach (var m in typeof(NetNode).GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (m.Name == "CheckHeightOffset") bezCiala.Add(m);
            foreach (var m in typeof(NetManager).GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (m.Name == "MoveNode") bezCiala.Add(m);

            foreach (var men in menedzery)
            {
                var mi = men.GetType().GetMethod("TerrainUpdated", new[] { typeof(TerrainArea), typeof(TerrainArea), typeof(TerrainArea) });
                if (mi != null && wynik.Add(mi)) kolejka.Enqueue(mi);
            }
            while (kolejka.Count > 0)
            {
                var m = kolejka.Dequeue();
                if (bezCiala.Contains(m)) continue;
                foreach (var c in Wywolania(m))
                {
                    if (c.DeclaringType == null || !NaszaGra(c.DeclaringType.Assembly)) continue;
                    if (wynik.Add(c)) kolejka.Enqueue(c);
                    if (c is MethodInfo ci && ci.IsVirtual)
                        foreach (var o in Nadpisania(ci))
                            if (wynik.Add(o)) kolejka.Enqueue(o);
                }
            }
            Log.Info("teren: graf fazy 1 – " + wynik.Count + " metod gry");
            return wynik;
        }

        static List<MethodInfo> Nadpisania(MethodInfo m)
        {
            if (nadpisania == null)
            {
                nadpisania = new Dictionary<MethodInfo, List<MethodInfo>>();
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (!NaszaGra(a)) continue;
                    Type[] typy;
                    try { typy = a.GetTypes(); } catch (ReflectionTypeLoadException e) { typy = e.Types; }
                    foreach (var t in typy)
                    {
                        if (t == null) continue;
                        foreach (var x in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        {
                            if (!x.IsVirtual) continue;
                            var b = x.GetBaseDefinition();
                            if (b == x) continue;
                            if (!nadpisania.TryGetValue(b, out var l)) nadpisania[b] = l = new List<MethodInfo>();
                            l.Add(x);
                        }
                    }
                }
            }
            return nadpisania.TryGetValue(m.GetBaseDefinition(), out var w) ? w : new List<MethodInfo>();
        }

        // Metody wywoływane w IL (call, callvirt, newobj).
        static IEnumerable<MethodBase> Wywolania(MethodBase m)
        {
            byte[] il;
            try { var b = m.GetMethodBody(); il = b?.GetILAsByteArray(); } catch { il = null; }
            if (il == null) yield break;
            Type[] tArg = null, mArg = null;
            try { tArg = m.DeclaringType != null && m.DeclaringType.IsGenericType ? m.DeclaringType.GetGenericArguments() : null; } catch { }
            try { mArg = m.IsGenericMethod ? m.GetGenericArguments() : null; } catch { }
            int i = 0;
            while (i < il.Length)
            {
                short v = il[i++];
                if (v == 0xFE && i < il.Length) v = (short)(0xFE00 | il[i++]);
                if (!kody.TryGetValue(v, out var op)) yield break; // nieznany kod – przerywamy tę metodę
                int rozmiar;
                switch (op.OperandType)
                {
                    case OperandType.InlineNone: rozmiar = 0; break;
                    case OperandType.ShortInlineBrTarget: case OperandType.ShortInlineI: case OperandType.ShortInlineVar: rozmiar = 1; break;
                    case OperandType.InlineVar: rozmiar = 2; break;
                    case OperandType.InlineI8: case OperandType.InlineR: rozmiar = 8; break;
                    case OperandType.InlineSwitch:
                        if (i + 4 > il.Length) yield break;
                        rozmiar = 4 + 4 * BitConverter.ToInt32(il, i); break;
                    default: rozmiar = 4; break;
                }
                if (i + rozmiar > il.Length) yield break;
                if (op.OperandType == OperandType.InlineMethod)
                {
                    MethodBase c = null;
                    try { c = m.Module.ResolveMethod(BitConverter.ToInt32(il, i), tArg, mArg); } catch { }
                    if (c != null) yield return c;
                }
                i += rozmiar;
            }
        }
    }
}
