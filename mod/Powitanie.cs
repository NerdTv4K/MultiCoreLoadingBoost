using System.IO;
using ColossalFramework.IO;
using NerdTVWspolne;

namespace Wczytywanie
{
    // Okno powitalne: wpis tego moda we WSPÓLNYM oknie modów NerdTV (_ModWspolne\WspolnePowitanie.cs).
    // Plik Wczytywanie_powitanie.txt trzyma wersję zamkniętą „Nie pokazuj więcej”; nowa wersja = wpis wraca z listą zmian.
    // Język: tylko odczyt języka gry (PL albo EN) – gra nie jest przestawiana.
    internal static class Powitanie
    {
        private static string Plik => Path.Combine(DataLocation.localApplicationData, "Wczytywanie_powitanie.txt");
        private static string Zapisana { get { try { return File.Exists(Plik) ? File.ReadAllText(Plik).Trim() : null; } catch { return null; } } }

        // Lista zmian bieżącej wersji – podmieniać przy każdym wydaniu.
        private static string Zmiany => Mod.T(
            "• Po wczytaniu miasta niektórych dróg nie dało się zaznaczyć, a w ich miejscu widać było niebo (zgłoszenie z GitHuba). Przyczyna: przy przesuwaniu węzła drogi w trakcie wczytywania nasza łatka przez pomyłkę oddawała grze starą kopię danych węzła i węzeł wypadał ze spisu „co leży w którym miejscu mapy”. Poprawka: łatka tylko odczytuje numer węzła i pozycję, niczego nie oddaje. Działa też z pełnym trybem Limit Changera. Zapisy nie są uszkodzone – ten spis gra buduje od nowa przy każdym wczytaniu.",
            Zmiany1);

        // Klucz tłumaczeń (Tlumaczenia.cs) – ten sam tekst angielski.
        internal const string Zmiany1 = "• After loading a city some roads could not be selected and the sky showed where they should be (GitHub report). Cause: when a road node was moved during loading, our patch by mistake gave the game back an old copy of the node data, so the node dropped out of the game's list of what lies where on the map. Fix: the patch now only reads the node number and position and gives nothing back. Also works with Limit Changer's full mode. Saves are not damaged – the game rebuilds this list on every load.";

        internal static void PokazWMenu()
        {
            var zapisana = Zapisana;
            if (zapisana == Mod.Wersja) return;
            WspolnePowitanie.Zglos(Mod.Nazwa, Mod.Wersja, zapisana != null, () => Zmiany, () => new[]
            {
                Mod.T("Przy wczytywaniu miasta gra po kolei dopasowuje teren do budynków, dróg i stref w 81 kwadratach mapy – w dużym mieście to ok. 20–25 sekund. Ten mod liczy te kwadraty jednocześnie na kilku rdzeniach procesora. Wyniki są zatwierdzane w tej samej kolejności co w grze, więc miasto jest identyczne co do bitu – nic nie jest zapisywane w zapisie gry.",
                      "While loading a city, the game fits the terrain to buildings, roads and zones in the 81 map tiles one after another – about 20–25 seconds in a big city. This mod computes these tiles at the same time on several CPU cores. Results are committed in the same order as in the game, so the city is bit-for-bit identical – nothing is stored in your save."),
                Mod.T("• Wspomaga Loading Screen Mod Revisited – to nie zamiennik, używaj obu razem.\n• Nic nie trzeba ustawiać – działa samo przy każdym wczytaniu.\n• Na ekranie wczytywania panel moda pokazuje postęp (obok paneli Loading Screen Mod).\n• Po wczytaniu okienko pokazuje najwolniej uruchamiane mody i powód, dla którego miasto chwilę stoi.\n• Opcje → " + Mod.Nazwa + " – przełączniki i czasy ostatniego wczytania.\n• Gdy inny mod zmienia ten sam kod gry, mod sam wraca do zwykłego liczenia.",
                      "• Supports Loading Screen Mod Revisited – not a replacement, use both together.\n• Nothing to set up – it works by itself on every load.\n• On the loading screen the mod's panel shows its progress (next to the Loading Screen Mod panels).\n• After loading, a window shows the slowest-starting mods and why the city stands still for a moment.\n• Options → " + Mod.Nazwa + " – toggles and times of the last load.\n• If another mod changes the same game code, the mod falls back to normal loading by itself."),
                Mod.T("Wersja TEST – zrób kopię zapisów. Problemy zgłaszaj na Discordzie (procesor, lista modów, output_log.txt).",
                      "TEST version – back up your saves. Report problems on Discord (CPU, mod list, output_log.txt)."),
            }, () => File.WriteAllText(Plik, Mod.Wersja), Teksty);
        }

        internal static void Usun() => WspolnePowitanie.Usun();

        internal static TekstyOkna Teksty() => new TekstyOkna
        {
            Witaj = Mod.T("Witaj w {0}!", "Welcome to {0}!"),
            Zaktualizowano = Mod.T("{0} – zaktualizowano do {1}", "{0} – updated to {1}"),
            WitajWiele = Mod.T("Witaj w modach NerdTV!", "Welcome to NerdTV mods!"),
            AktualizacjeWiele = Mod.T("Mody NerdTV – co nowego", "NerdTV mods – what's new"),
            CoNowego = Mod.T("Co nowego:", "What's new:"),
            Nowy = Mod.T("nowy", "New"),
            Pozniej = Mod.T("Przypomnij później", "Remind me later"),
            NiePokazuj = Mod.T("Nie pokazuj więcej", "Don't show again"),
        };    }
}
