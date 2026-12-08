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
            "• Szybszy pasek narzędzi (nowa opcja, domyślnie wł.): pod koniec wczytywania gra budowała pasek narzędzi ok. 17 s, bo po każdym dodanym przycisku filtra od nowa układała cały rząd. Teraz rząd jest układany raz – pasek wygląda identycznie. Nasze miasto testowe: 74 s → 57 s.\n• Teren liczy się na wielu rdzeniach także z Intersection Marking Tool (wcześniej IMT przełączał teren na zwykłą, wolniejszą ścieżkę gry – ok. 10 s dłużej).\n• Gdy na końcu ekran wczytywania stoi, okienko pisze „Wczytywanie modów” – gra się nie zawiesiła.\n• Mod we wszystkich 9 językach gry i nowa strona opcji.",
            Zmiany1);

        // Klucz tłumaczeń (Tlumaczenia.cs) – ten sam tekst angielski.
        internal const string Zmiany1 = "• Faster toolbar (new option, on by default): at the end of loading the game spent about 17 s building the toolbar, because after every added filter button it re-arranged the whole row again. Now the row is arranged once – the toolbar looks exactly the same. Our test city: 74 s → 57 s.\n• Terrain is computed on many cores also with Intersection Marking Tool (before, IMT switched the terrain to the game's normal, slower path – about 10 s longer).\n• When the loading screen stands still at the end, the panel says \"Loading mods\" – the game has not frozen.\n• The mod in all 9 game languages and a new options page.";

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
