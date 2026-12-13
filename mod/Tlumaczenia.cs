using System;
using System.Collections.Generic;

namespace Wczytywanie
{
    // Tłumaczenia na pozostałe języki gry (poza PL i EN, które są w kodzie przy Mod.T).
    // Klucz = tekst angielski z Mod.T; brak wpisu → zostaje angielski.
    // Kolejność: de, es, fr, ko, pt (brazylijski), ru, zh (uproszczony) – tak jak lista języków w grze.
    internal static class Tlumaczenia
    {
        private static readonly string[] Jezyki = { "de", "es", "fr", "ko", "pt", "ru", "zh" };
        private static volatile Dictionary<string, string[]> slownik;

        internal static string Daj(string en, string jezyk)
        {
            try
            {
                int i = Array.IndexOf(Jezyki, jezyk);
                if (i < 0) return en;
                var s = slownik;
                if (s == null) slownik = s = Zbuduj();
                return s.TryGetValue(en, out var t) && i < t.Length && !string.IsNullOrEmpty(t[i]) ? t[i] : en;
            }
            catch { return en; }
        }

        private static void D(Dictionary<string, string[]> d, string en, params string[] t) => d[en] = t;

        private static Dictionary<string, string[]> Zbuduj()
        {
            var d = new Dictionary<string, string[]>();
            const string N = Mod.Nazwa;

            D(d, "Supports Loading Screen Mod: faster city loading on many CPU cores – the city is identical to loading without the mod.",
                "Unterstützt Loading Screen Mod: schnelleres Laden der Stadt auf vielen CPU-Kernen – die Stadt ist identisch wie ohne Mod.",
                "Complementa Loading Screen Mod: carga de la ciudad más rápida en muchos núcleos de CPU – la ciudad es idéntica a la cargada sin el mod.",
                "Complète Loading Screen Mod : chargement de la ville plus rapide sur plusieurs cœurs CPU – la ville est identique à un chargement sans le mod.",
                "Loading Screen Mod 보조: 여러 CPU 코어로 도시를 더 빨리 불러옵니다 – 도시는 모드 없이 불러온 것과 똑같습니다.",
                "Complementa o Loading Screen Mod: carregamento da cidade mais rápido em vários núcleos de CPU – a cidade fica idêntica à carregada sem o mod.",
                "Помогает Loading Screen Mod: более быстрая загрузка города на многих ядрах процессора – город идентичен загруженному без мода.",
                "辅助 Loading Screen Mod：使用多个 CPU 核心更快地加载城市——城市与不用本模组加载时完全相同。");

            // --- Opcje ---
            D(d, "City loading", "Laden der Stadt", "Carga de la ciudad", "Chargement de la ville", "도시 불러오기", "Carregamento da cidade", "Загрузка города", "城市加载");
            D(d, "Faster toolbar build while loading", "Schnellerer Aufbau der Werkzeugleiste beim Laden", "Barra de herramientas más rápida al cargar", "Barre d'outils construite plus vite au chargement",
                "불러올 때 도구 모음 더 빠르게 만들기", "Barra de ferramentas mais rápida ao carregar", "Быстрая сборка панели инструментов при загрузке", "加载时更快构建工具栏");
            D(d, "Near the end of loading the game builds the toolbar (roads, zones, services…) – about 100 tabs, each with a row of filter buttons. After every added button the game re-arranges the whole row, which cascades into recalculating the layout of all other buttons: in a big city with many assets this takes about 15 s. The mod pauses arranging while the buttons are added and arranges the row once, with the game's own method – the toolbar looks and works the same (checked on all 105 panels). Applies on the next load.",
                "Gegen Ende des Ladens baut das Spiel die Werkzeugleiste (Straßen, Zonen, Dienste…) – etwa 100 Reiter, jeder mit einer Reihe von Filterknöpfen. Nach jedem hinzugefügten Knopf ordnet das Spiel die ganze Reihe neu an, was eine Lawine von Neuberechnungen aller anderen Knöpfe auslöst: in einer großen Stadt mit vielen Assets dauert das etwa 15 s. Der Mod pausiert das Anordnen, während die Knöpfe hinzugefügt werden, und ordnet die Reihe einmal mit der Methode des Spiels an – die Leiste sieht gleich aus und funktioniert gleich (geprüft an allen 105 Panels). Wirkt beim nächsten Laden.",
                "Al final de la carga el juego construye la barra de herramientas (carreteras, zonas, servicios…): unas 100 pestañas, cada una con una fila de botones de filtro. Tras cada botón añadido el juego reordena toda la fila, lo que desencadena el recálculo en cascada de todos los demás botones: en una ciudad grande con muchos assets tarda unos 15 s. El mod pausa la ordenación mientras se añaden los botones y ordena la fila una sola vez, con el propio método del juego: la barra se ve y funciona igual (comprobado en los 105 paneles). Se aplica en la siguiente carga.",
                "Vers la fin du chargement, le jeu construit la barre d'outils (routes, zones, services…) – environ 100 onglets, chacun avec une rangée de boutons de filtre. Après chaque bouton ajouté, le jeu réorganise toute la rangée, ce qui déclenche en cascade le recalcul de tous les autres boutons : dans une grande ville avec beaucoup d'assets, cela prend environ 15 s. Le mod suspend l'organisation pendant l'ajout des boutons et organise la rangée une seule fois, avec la méthode du jeu – la barre a le même aspect et fonctionne pareil (vérifié sur les 105 panneaux). S'applique au prochain chargement.",
                "불러오기가 끝날 무렵 게임은 도구 모음(도로, 구역, 서비스…)을 만듭니다 – 약 100개의 탭, 각각 필터 버튼 한 줄. 버튼을 하나 추가할 때마다 게임은 줄 전체를 다시 배치하고, 이것이 다른 모든 버튼의 배치를 연쇄적으로 다시 계산하게 합니다: 에셋이 많은 대도시에서 약 15초가 걸립니다. 이 모드는 버튼을 추가하는 동안 배치를 멈추고, 게임 자체의 방법으로 줄을 한 번만 배치합니다 – 도구 모음은 똑같이 보이고 똑같이 작동합니다(105개 패널 모두에서 확인). 다음 불러오기부터 적용됩니다.",
                "Perto do fim do carregamento o jogo constrói a barra de ferramentas (ruas, zonas, serviços…) – cerca de 100 abas, cada uma com uma fileira de botões de filtro. Após cada botão adicionado o jogo reorganiza a fileira inteira, o que provoca em cascata o recálculo de todos os outros botões: numa cidade grande com muitos assets isso leva cerca de 15 s. O mod pausa a organização enquanto os botões são adicionados e organiza a fileira uma só vez, com o próprio método do jogo – a barra fica e funciona igual (verificado nos 105 painéis). Vale no próximo carregamento.",
                "В конце загрузки игра строит панель инструментов (дороги, зоны, службы…) – около 100 вкладок, в каждой ряд кнопок-фильтров. После каждой добавленной кнопки игра заново раскладывает весь ряд, и это лавинообразно пересчитывает раскладку всех остальных кнопок: в большом городе с множеством ассетов это занимает около 15 с. Мод приостанавливает раскладку, пока добавляются кнопки, и раскладывает ряд один раз собственным методом игры – панель выглядит и работает так же (проверено на всех 105 панелях). Действует при следующей загрузке.",
                "加载快结束时，游戏会构建工具栏（道路、区域、服务……）——约 100 个标签页，每个都有一排筛选按钮。每添加一个按钮，游戏都会重新排列整排，这会连锁地重新计算所有其他按钮的布局：在资产很多的大城市里大约需要 15 秒。本模组在添加按钮期间暂停排列，然后用游戏自己的方法只排列一次——工具栏外观和功能完全相同（已在全部 105 个面板上检查）。下次加载时生效。");
            D(d, "Terrain computed on many cores", "Gelände auf vielen Kernen berechnen", "Terreno calculado en muchos núcleos", "Terrain calculé sur plusieurs cœurs",
                "여러 코어에서 지형 계산", "Terreno calculado em vários núcleos", "Рельеф считается на многих ядрах", "多核计算地形");
            D(d, "While loading, the game fits the terrain to buildings, roads and zones in the 81 map tiles one after another (about 20–25 s in a big city). The mod computes these tiles at the same time on several cores and commits the results in the same order as the game – the city is bit-for-bit identical. If something prevents parallel work (e.g. another mod changes this code), the mod falls back to the game's normal code by itself. Applies on the next load.",
                "Beim Laden passt das Spiel das Gelände nacheinander in den 81 Kartenkacheln an Gebäude, Straßen und Zonen an (in einer großen Stadt etwa 20–25 s). Der Mod berechnet diese Kacheln gleichzeitig auf mehreren Kernen und übernimmt die Ergebnisse in derselben Reihenfolge wie das Spiel – die Stadt ist bitgenau identisch. Wenn etwas paralleles Arbeiten verhindert (z. B. ein anderer Mod ändert diesen Code), kehrt der Mod selbst zum normalen Spielcode zurück. Wirkt beim nächsten Laden.",
                "Al cargar, el juego ajusta el terreno a edificios, carreteras y zonas en las 81 casillas del mapa una tras otra (unos 20–25 s en una ciudad grande). El mod calcula estas casillas a la vez en varios núcleos y confirma los resultados en el mismo orden que el juego: la ciudad es idéntica bit a bit. Si algo impide el trabajo en paralelo (p. ej. otro mod cambia este código), el mod vuelve solo al código normal del juego. Se aplica en la siguiente carga.",
                "Au chargement, le jeu ajuste le terrain aux bâtiments, routes et zones dans les 81 tuiles de la carte l'une après l'autre (environ 20–25 s dans une grande ville). Le mod calcule ces tuiles en même temps sur plusieurs cœurs et valide les résultats dans le même ordre que le jeu – la ville est identique au bit près. Si quelque chose empêche le travail en parallèle (ex. un autre mod modifie ce code), le mod revient seul au code normal du jeu. S'applique au prochain chargement.",
                "불러오는 동안 게임은 맵의 81개 타일에서 지형을 건물, 도로, 구역에 차례로 맞춥니다(대도시에서 약 20–25초). 이 모드는 이 타일들을 여러 코어에서 동시에 계산하고 결과를 게임과 같은 순서로 반영합니다 – 도시는 비트 단위까지 동일합니다. 병렬 작업이 불가능하면(예: 다른 모드가 이 코드를 변경) 모드가 스스로 게임의 일반 코드로 돌아갑니다. 다음 불러오기부터 적용됩니다.",
                "Ao carregar, o jogo ajusta o terreno aos edifícios, ruas e zonas nos 81 blocos do mapa um após o outro (cerca de 20–25 s numa cidade grande). O mod calcula esses blocos ao mesmo tempo em vários núcleos e aplica os resultados na mesma ordem do jogo – a cidade fica idêntica bit a bit. Se algo impedir o trabalho em paralelo (ex.: outro mod muda este código), o mod volta sozinho ao código normal do jogo. Vale no próximo carregamento.",
                "При загрузке игра по очереди подгоняет рельеф под здания, дороги и зоны в 81 клетке карты (в большом городе около 20–25 с). Мод считает эти клетки одновременно на нескольких ядрах и применяет результаты в том же порядке, что и игра, – город идентичен до бита. Если что-то мешает параллельной работе (например, другой мод меняет этот код), мод сам возвращается к обычному коду игры. Действует при следующей загрузке.",
                "加载时，游戏会依次在地图的 81 个地块中让地形适配建筑、道路和分区（大城市约 20–25 秒）。本模组在多个核心上同时计算这些地块，并按与游戏相同的顺序提交结果——城市逐位完全相同。如果有情况妨碍并行（例如其他模组修改了这段代码），模组会自动回到游戏的普通代码。下次加载时生效。");
            D(d, "Progress window while loading", "Fortschrittsfenster beim Laden", "Ventana de progreso durante la carga", "Fenêtre de progression pendant le chargement",
                "불러오는 동안 진행 창", "Janela de progresso durante o carregamento", "Окно прогресса при загрузке", "加载时显示进度窗口");
            D(d, "A small window in the top-right corner of the loading screen shows what the mod is doing (terrain tiles done, how many cores, how long it took). The Loading Screen Mod screen works next to it unchanged. Does not affect loading speed.",
                "Ein kleines Fenster oben rechts auf dem Ladebildschirm zeigt, was der Mod gerade tut (fertige Geländekacheln, wie viele Kerne, wie lange es dauerte). Der Bildschirm von Loading Screen Mod läuft unverändert daneben. Beeinflusst die Ladegeschwindigkeit nicht.",
                "Una pequeña ventana en la esquina superior derecha de la pantalla de carga muestra qué hace el mod (casillas de terreno listas, cuántos núcleos, cuánto tardó). La pantalla de Loading Screen Mod funciona al lado sin cambios. No afecta a la velocidad de carga.",
                "Une petite fenêtre en haut à droite de l'écran de chargement montre ce que fait le mod (tuiles de terrain terminées, nombre de cœurs, durée). L'écran de Loading Screen Mod fonctionne à côté sans changement. N'affecte pas la vitesse de chargement.",
                "불러오기 화면 오른쪽 위의 작은 창이 모드가 지금 하는 일을 보여 줍니다(완료된 지형 타일, 코어 수, 걸린 시간). Loading Screen Mod 화면은 옆에서 그대로 작동합니다. 불러오기 속도에는 영향이 없습니다.",
                "Uma pequena janela no canto superior direito da tela de carregamento mostra o que o mod está fazendo (blocos de terreno prontos, quantos núcleos, quanto tempo levou). A tela do Loading Screen Mod funciona ao lado sem mudanças. Não afeta a velocidade de carregamento.",
                "Небольшое окно в правом верхнем углу экрана загрузки показывает, что сейчас делает мод (сколько клеток рельефа готово, на скольких ядрах, сколько это заняло). Экран Loading Screen Mod работает рядом без изменений. Не влияет на скорость загрузки.",
                "加载画面右上角的小窗口显示模组正在做什么（已完成的地形地块、使用多少核心、耗时多久）。Loading Screen Mod 的画面在旁边照常工作。不影响加载速度。");
            D(d, "Show mods that slow down loading", "Mods anzeigen, die das Laden verlangsamen", "Mostrar mods que alargan la carga", "Afficher les mods qui ralentissent le chargement",
                "불러오기를 늦추는 모드 표시", "Mostrar mods que deixam o carregamento mais lento", "Показать моды, которые замедляют загрузку", "显示拖慢加载的模组");
            D(d, "At the very end of loading the game starts all mods one after another (the moment the loading screen stops for a few seconds). The mod measures how long each of them takes and shows the slowest – on the loading screen and here. If you don't need a slow mod, you can disable it in Content Manager. Measuring only – it doesn't change how any mod works.",
                "Ganz am Ende des Ladens startet das Spiel alle Mods nacheinander (der Moment, in dem der Ladebildschirm einige Sekunden steht). Der Mod misst, wie lange jeder braucht, und zeigt die langsamsten – auf dem Ladebildschirm und hier. Brauchst du einen langsamen Mod nicht, kannst du ihn im Content Manager deaktivieren. Nur Messung – ändert an keinem Mod etwas.",
                "Al final de la carga el juego inicia todos los mods uno tras otro (el momento en que la pantalla de carga se detiene unos segundos). El mod mide cuánto tarda cada uno y muestra los más lentos, en la pantalla de carga y aquí. Si no necesitas un mod lento, puedes desactivarlo en el Content Manager. Solo mide: no cambia cómo funciona ningún mod.",
                "Tout à la fin du chargement, le jeu démarre tous les mods l'un après l'autre (le moment où l'écran de chargement s'arrête quelques secondes). Le mod mesure la durée de chacun et affiche les plus lents – sur l'écran de chargement et ici. Si un mod lent ne vous sert pas, vous pouvez le désactiver dans le Content Manager. Mesure uniquement – ne change le fonctionnement d'aucun mod.",
                "불러오기의 맨 마지막에 게임은 모든 모드를 차례로 시작합니다(불러오기 화면이 몇 초 멈추는 순간). 이 모드는 각 모드에 걸리는 시간을 재고 가장 느린 모드를 불러오기 화면과 여기에 보여 줍니다. 필요 없는 느린 모드는 Content Manager에서 끌 수 있습니다. 측정만 하며 어떤 모드의 작동도 바꾸지 않습니다.",
                "Bem no fim do carregamento o jogo inicia todos os mods um após o outro (o momento em que a tela de carregamento para por alguns segundos). O mod mede quanto tempo cada um leva e mostra os mais lentos – na tela de carregamento e aqui. Se não precisa de um mod lento, pode desativá-lo no Content Manager. Só medição – não muda o funcionamento de nenhum mod.",
                "В самом конце загрузки игра по очереди запускает все моды (момент, когда экран загрузки на несколько секунд замирает). Мод измеряет, сколько времени занимает каждый, и показывает самые медленные – на экране загрузки и здесь. Ненужный медленный мод можно отключить в Content Manager. Только измерение – работу модов не меняет.",
                "在加载的最后，游戏会依次启动所有模组（也就是加载画面停住几秒的时候）。本模组测量每个模组耗时多久，并在加载画面和这里显示最慢的几个。不需要的慢模组可以在 Content Manager 中禁用。仅做测量——不改变任何模组的工作方式。");
            D(d, "Last load", "Letztes Laden", "Última carga", "Dernier chargement", "마지막 불러오기", "Último carregamento", "Последняя загрузка", "上次加载");
            D(d, "Last load: terrain ", "Letztes Laden: Gelände ", "Última carga: terreno ", "Dernier chargement : terrain ", "마지막 불러오기: 지형 ", "Último carregamento: terreno ", "Последняя загрузка: рельеф ", "上次加载：地形 ");
            D(d, "; whole load ", "; gesamtes Laden ", "; carga completa ", " ; chargement complet ", "; 전체 불러오기 ", "; carregamento total ", "; вся загрузка ", "；整个加载 ");
            D(d, "Slowest mods at the end of loading (total ", "Langsamste Mods am Ende des Ladens (gesamt ", "Mods más lentos al final de la carga (total ",
                "Mods les plus lents en fin de chargement (total ", "불러오기 끝에서 가장 느린 모드 (합계 ", "Mods mais lentos no fim do carregamento (total ",
                "Самые медленные моды в конце загрузки (всего ", "加载结束时最慢的模组（共 ");

            // --- Etapy gry (okienko) ---
            D(d, "Loading mods", "Mods werden geladen", "Cargando mods", "Chargement des mods", "모드 불러오는 중", "Carregando mods", "Загрузка модов", "正在加载模组");
            D(d, "The game is now starting all mods one by one. This may take a few seconds and the picture stands still meanwhile – the game has not frozen.",
                "Das Spiel startet jetzt alle Mods nacheinander. Das kann einige Sekunden dauern, das Bild steht in dieser Zeit still – das Spiel ist nicht eingefroren.",
                "El juego está iniciando todos los mods uno a uno. Puede tardar unos segundos y mientras tanto la imagen se queda quieta: el juego no se ha colgado.",
                "Le jeu démarre maintenant tous les mods un par un. Cela peut prendre quelques secondes et l'image reste figée pendant ce temps – le jeu n'est pas bloqué.",
                "게임이 지금 모든 모드를 하나씩 시작합니다. 몇 초 걸릴 수 있으며 그동안 화면이 멈춰 있습니다 – 게임이 멈춘 것이 아닙니다.",
                "O jogo está iniciando todos os mods um a um. Isso pode levar alguns segundos e a imagem fica parada enquanto isso – o jogo não travou.",
                "Игра сейчас по очереди запускает все моды. Это может занять несколько секунд, изображение в это время стоит – игра не зависла.",
                "游戏正在逐个启动所有模组。这可能需要几秒钟，期间画面会静止——游戏并没有卡死。");
            D(d, "Starting mods", "Mods werden gestartet", "Iniciando mods", "Démarrage des mods", "모드 시작 중", "Iniciando mods", "Запуск модов", "正在启动模组");
            D(d, "Preparing game objects: ", "Spielobjekte vorbereiten: ", "Preparando objetos del juego: ", "Préparation des objets du jeu : ", "게임 개체 준비: ", "Preparando objetos do jogo: ", "Подготовка объектов игры: ", "准备游戏对象：");
            D(d, "Building graphics", "Gebäudegrafik", "Gráficos de edificios", "Graphismes des bâtiments", "건물 그래픽", "Gráficos dos edifícios", "Графика зданий", "建筑图形");
            D(d, "Terrain graphics", "Geländegrafik", "Gráficos del terreno", "Graphismes du terrain", "지형 그래픽", "Gráficos do terreno", "Графика рельефа", "地形图形");
            D(d, "City graphics", "Stadtgrafik", "Gráficos de la ciudad", "Graphismes de la ville", "도시 그래픽", "Gráficos da cidade", "Графика города", "城市图形");
            D(d, "Workshop assets (Loading Screen Mod)", "Workshop-Assets (Loading Screen Mod)", "Recursos del Workshop (Loading Screen Mod)", "Assets du Workshop (Loading Screen Mod)",
                "창작마당 에셋 (Loading Screen Mod)", "Assets do Workshop (Loading Screen Mod)", "Ассеты из Мастерской (Loading Screen Mod)", "创意工坊资源（Loading Screen Mod）");
            D(d, "Loading Screen Mod: cleanup", "Loading Screen Mod: Aufräumen", "Loading Screen Mod: limpieza", "Loading Screen Mod : nettoyage",
                "Loading Screen Mod: 정리", "Loading Screen Mod: limpeza", "Loading Screen Mod: уборка", "Loading Screen Mod：清理");
            D(d, "buildings", "Gebäude", "edificios", "bâtiments", "건물", "edifícios", "здания", "建筑");
            D(d, "citizens", "Bürger", "ciudadanos", "habitants", "시민", "cidadãos", "жители", "市民");
            D(d, "props", "Requisiten", "accesorios", "accessoires", "소품", "props", "реквизит", "道具");
            D(d, "roads and networks", "Straßen und Netze", "carreteras y redes", "routes et réseaux", "도로와 네트워크", "ruas e redes", "дороги и сети", "道路和网络");
            D(d, "events", "Ereignisse", "eventos", "événements", "이벤트", "eventos", "события", "事件");
            D(d, "trees", "Bäume", "árboles", "arbres", "나무", "árvores", "деревья", "树木");
            D(d, "vehicles", "Fahrzeuge", "vehículos", "véhicules", "차량", "veículos", "транспорт", "车辆");
            D(d, "transport", "Verkehrsmittel", "transporte", "transports", "교통", "transporte", "транспорт", "交通");
            D(d, "no mod slows down the end of loading", "kein Mod verlangsamt das Ende des Ladens", "ningún mod alarga el final de la carga",
                "aucun mod ne ralentit la fin du chargement", "불러오기 끝을 늦추는 모드가 없습니다", "nenhum mod deixa o fim do carregamento mais lento",
                "ни один мод не замедляет конец загрузки", "没有模组拖慢加载结尾");

            // --- Okienko ---
            D(d, "loading screen", "Ladebildschirm", "pantalla de carga", "écran de chargement", "불러오기 화면", "tela de carregamento", "экран загрузки", "加载画面");
            D(d, "Loading ", "Laden ", "Carga ", "Chargement ", "불러오기 ", "Carregamento ", "Загрузка ", "加载 ");
            D(d, " · terrain ", " · Gelände ", " · terreno ", " · terrain ", " · 지형 ", " · terreno ", " · рельеф ", " · 地形 ");
            D(d, "After loading the city was paused for 00.0 s:", "Nach dem Laden stand die Stadt 00.0 s still:", "Tras la carga la ciudad estuvo parada 00.0 s:",
                "Après le chargement, la ville est restée figée 00.0 s :", "불러온 뒤 도시가 00.0초 동안 멈췄습니다:", "Após carregar, a cidade ficou parada 00.0 s:",
                "После загрузки город стоял 00.0 с:", "加载后城市停顿了 00.0 秒：");
            D(d, "city graphics (game) – 0.0 s", "Stadtgrafik (Spiel) – 0.0 s", "gráficos de la ciudad (juego) – 0.0 s", "graphismes de la ville (jeu) – 0.0 s",
                "도시 그래픽 (게임) – 0.0초", "gráficos da cidade (jogo) – 0.0 s", "графика города (игра) – 0.0 с", "城市图形（游戏）– 0.0 秒");
            D(d, "\n\nSimulation starts in a moment – the game is finishing preparing the city…", "\n\nDie Simulation startet gleich – das Spiel bereitet die Stadt fertig vor…",
                "\n\nLa simulación empieza enseguida: el juego termina de preparar la ciudad…", "\n\nLa simulation démarre dans un instant – le jeu termine la préparation de la ville…",
                "\n\n곧 시뮬레이션이 시작됩니다 – 게임이 도시 준비를 마무리하는 중…", "\n\nA simulação começa em instantes – o jogo está terminando de preparar a cidade…",
                "\n\nСимуляция сейчас начнётся – игра заканчивает подготовку города…", "\n\n模拟即将开始——游戏正在完成城市准备…");
            D(d, "\n\nAfter loading the city was paused for ", "\n\nNach dem Laden stand die Stadt still: ", "\n\nTras la carga la ciudad estuvo parada ",
                "\n\nAprès le chargement, la ville est restée figée ", "\n\n불러온 뒤 도시가 멈춘 시간: ", "\n\nApós carregar, a cidade ficou parada ",
                "\n\nПосле загрузки город стоял ", "\n\n加载后城市停顿了 ");
            D(d, "city graphics (game) – ", "Stadtgrafik (Spiel) – ", "gráficos de la ciudad (juego) – ", "graphismes de la ville (jeu) – ",
                "도시 그래픽 (게임) – ", "gráficos da cidade (jogo) – ", "графика города (игра) – ", "城市图形（游戏）– ");
            D(d, " ({0} tasks queued for start)", " ({0} Aufgaben für den Start eingereiht)", " ({0} tareas en cola para el inicio)", " ({0} tâches mises en file pour le démarrage)",
                " (시작용으로 대기 중인 작업 {0}개)", " ({0} tarefas na fila para o início)", " ({0} задач отложено на старт)", "（{0} 个任务排队等待开始）");
            D(d, "Slowest-starting mods:", "Am langsamsten startende Mods:", "Mods que más tardan en iniciarse:", "Mods les plus lents à démarrer :",
                "가장 느리게 시작되는 모드:", "Mods que mais demoram para iniciar:", "Медленнее всего запускаются моды:", "启动最慢的模组：");
            D(d, "Slowest-starting mods", "Am langsamsten startende Mods", "Mods que más tardan en iniciarse", "Mods les plus lents à démarrer",
                "가장 느리게 시작되는 모드", "Mods que mais demoram para iniciar", "Медленнее всего запускаемые моды", "启动最慢的模组");
            D(d, "Terrain on many cores", "Gelände auf vielen Kernen", "Terreno en muchos núcleos", "Terrain sur plusieurs cœurs", "여러 코어로 지형 계산",
                "Terreno em vários núcleos", "Рельеф на многих ядрах", "多核地形");
            D(d, "turned off in the mod options", "in den Mod-Optionen ausgeschaltet", "desactivado en las opciones del mod", "désactivé dans les options du mod",
                "모드 옵션에서 꺼짐", "desligado nas opções do mod", "выключено в настройках мода", "已在模组选项中关闭");
            D(d, "Terrain", "Gelände", "Terreno", "Terrain", "지형", "Terreno", "Рельеф", "地形");
            D(d, " threads)", " Threads)", " hilos)", " threads)", "개 스레드)", " threads)", " потоков)", " 线程）");
            D(d, "tiles", "Kacheln", "casillas", "tuiles", "타일", "blocos", "клеток", "地块");
            D(d, "Terrain done", "Gelände fertig", "Terreno listo", "Terrain terminé", "지형 완료", "Terreno pronto", "Рельеф готов", "地形完成");
            D(d, "Terrain: game's normal code", "Gelände: normaler Spielcode", "Terreno: código normal del juego", "Terrain : code normal du jeu",
                "지형: 게임의 일반 코드", "Terreno: código normal do jogo", "Рельеф: обычный код игры", "地形：游戏普通代码");
            D(d, "waiting for its step…", "wartet auf seinen Schritt…", "esperando su paso…", "attend son étape…", "차례를 기다리는 중…",
                "aguardando sua etapa…", "ждёт своего этапа…", "等待轮到它…");
            D(d, "Mods started", "Mods gestartet", "Mods iniciados", "Mods démarrés", "모드 시작됨", "Mods iniciados", "Моды запущены", "模组已启动");
            D(d, "finishing loading…", "Laden wird abgeschlossen…", "terminando la carga…", "fin du chargement…", "불러오기 마무리 중…",
                "terminando o carregamento…", "завершение загрузки…", "正在完成加载…");
            D(d, "about ", "etwa ", "unos ", "environ ", "약 ", "cerca de ", "около ", "约 ");
            D(d, "a few seconds", "einige Sekunden", "unos segundos", "quelques secondes", "몇 초", "alguns segundos", "несколько секунд", "几秒钟");
            D(d, "The game is now starting all mods one by one – the screen will freeze for ", "Das Spiel startet jetzt alle Mods nacheinander – der Bildschirm steht für ",
                "El juego está iniciando todos los mods uno a uno: la pantalla se congelará ", "Le jeu démarre maintenant tous les mods un par un – l'écran va se figer pendant ",
                "게임이 지금 모든 모드를 하나씩 시작합니다 – 화면이 멈추는 시간: ", "O jogo está iniciando todos os mods um a um – a tela vai congelar por ",
                "Игра сейчас по очереди запускает все моды – экран замрёт на ", "游戏正在依次启动所有模组——画面将停住 ");
            D(d, ". This is normal, loading continues.", " still. Das ist normal, das Laden läuft weiter.", ". Es normal, la carga continúa.",
                ". C'est normal, le chargement continue.", ". 정상이며 불러오기는 계속됩니다.", ". É normal, o carregamento continua.",
                ". Это нормально, загрузка продолжается.", "。这是正常的，加载仍在继续。");
            D(d, "Game is now", "Spiel gerade", "El juego ahora", "Le jeu en ce moment", "게임 진행 중", "O jogo agora", "Игра сейчас", "游戏当前");
            D(d, "loading the save…", "lädt den Spielstand…", "cargando la partida…", "chargement de la sauvegarde…", "저장 파일 불러오는 중…",
                "carregando o save…", "загрузка сохранения…", "正在读取存档…");
            D(d, "measuring turned off in the mod options", "Messung in den Mod-Optionen ausgeschaltet", "medición desactivada en las opciones del mod",
                "mesure désactivée dans les options du mod", "모드 옵션에서 측정 꺼짐", "medição desligada nas opções do mod",
                "измерение выключено в настройках мода", "已在模组选项中关闭测量");
            D(d, "At the end of loading the game starts all mods (the screen stops for a moment). I will measure which take longest – the result shows here and in the mod options.",
                "Am Ende des Ladens startet das Spiel alle Mods (der Bildschirm steht kurz). Ich messe, welche am längsten brauchen – das Ergebnis erscheint hier und in den Mod-Optionen.",
                "Al final de la carga el juego inicia todos los mods (la pantalla se detiene un momento). Mediré cuáles tardan más; el resultado aparece aquí y en las opciones del mod.",
                "À la fin du chargement, le jeu démarre tous les mods (l'écran s'arrête un instant). Je mesurerai lesquels prennent le plus de temps – le résultat s'affiche ici et dans les options du mod.",
                "불러오기 끝에 게임이 모든 모드를 시작합니다(화면이 잠시 멈춤). 어떤 모드가 가장 오래 걸리는지 측정하며 결과는 여기와 모드 옵션에 표시됩니다.",
                "No fim do carregamento o jogo inicia todos os mods (a tela para por um momento). Vou medir quais demoram mais – o resultado aparece aqui e nas opções do mod.",
                "В конце загрузки игра запускает все моды (экран ненадолго замирает). Я измерю, какие из них дольше всех – результат появится здесь и в настройках мода.",
                "加载结束时游戏会启动所有模组（画面会停一下）。我会测量哪些最耗时——结果显示在这里和模组选项中。");
            D(d, "total ", "gesamt ", "total ", "total ", "합계 ", "total ", "всего ", "共 ");
            D(d, "last load ", "letztes Laden ", "última carga ", "dernier chargement ", "마지막 불러오기 ", "último carregamento ", "при последней загрузке ", "上次加载 ");
            D(d, "This is how much they add to loading. You can disable unused ones.", "So viel verlängern sie das Laden. Ungenutzte kannst du deaktivieren.",
                "Esto es lo que alargan la carga. Puedes desactivar los que no uses.", "Voilà ce qu'ils ajoutent au chargement. Vous pouvez désactiver ceux qui ne servent pas.",
                "이만큼 불러오기를 늘립니다. 쓰지 않는 모드는 끌 수 있습니다.", "É isso que eles acrescentam ao carregamento. Você pode desativar os que não usa.",
                "Настолько они удлиняют загрузку. Неиспользуемые можно отключить.", "它们让加载延长了这么多。不用的可以禁用。");

            // --- Okno powitalne ---
            D(d, "• First version.", "• Erste Version.", "• Primera versión.", "• Première version.", "• 첫 버전.", "• Primeira versão.", "• Первая версия.", "• 首个版本。");
            D(d, Powitanie.Zmiany1,
                "• Nach dem Laden einer Stadt ließen sich manche Straßen nicht auswählen, und an ihrer Stelle war der Himmel zu sehen (Meldung auf GitHub). Ursache: wenn beim Laden ein Straßenknoten verschoben wurde, gab unser Patch dem Spiel versehentlich eine alte Kopie der Knotendaten zurück, und der Knoten fiel aus der Liste des Spiels, was wo auf der Karte liegt. Lösung: der Patch liest jetzt nur Knotennummer und Position und gibt nichts zurück. Funktioniert auch mit dem vollen Modus von Limit Changer. Spielstände sind nicht beschädigt – das Spiel baut diese Liste bei jedem Laden neu auf.",
                "• Tras cargar una ciudad, algunas carreteras no se podían seleccionar y en su lugar se veía el cielo (informe en GitHub). Causa: cuando durante la carga se movía un nodo de carretera, nuestro parche devolvía por error al juego una copia antigua de los datos del nodo, y el nodo desaparecía de la lista del juego de qué hay en cada lugar del mapa. Solución: el parche ahora solo lee el número y la posición del nodo y no devuelve nada. Funciona también con el modo completo de Limit Changer. Las partidas no están dañadas: el juego reconstruye esta lista en cada carga.",
                "• Après le chargement d'une ville, certaines routes ne pouvaient pas être sélectionnées et le ciel apparaissait à leur place (signalement sur GitHub). Cause : quand un nœud de route était déplacé pendant le chargement, notre patch rendait par erreur au jeu une ancienne copie des données du nœud, et le nœud disparaissait de la liste du jeu indiquant ce qui se trouve où sur la carte. Correction : le patch se contente maintenant de lire le numéro et la position du nœud et ne rend rien. Fonctionne aussi avec le mode complet de Limit Changer. Les sauvegardes ne sont pas abîmées – le jeu reconstruit cette liste à chaque chargement.",
                "• 도시를 불러온 뒤 일부 도로를 선택할 수 없고 그 자리에 하늘이 보이던 문제(GitHub 신고). 원인: 불러오는 동안 도로 노드가 옮겨질 때 저희 패치가 실수로 노드 데이터의 옛 사본을 게임에 돌려주어, 노드가 '지도 어디에 무엇이 있는지' 목록에서 빠졌습니다. 수정: 이제 패치는 노드 번호와 위치만 읽고 아무것도 돌려주지 않습니다. Limit Changer 전체 모드에서도 작동합니다. 세이브는 손상되지 않습니다 – 게임이 불러올 때마다 이 목록을 새로 만듭니다.",
                "• Depois de carregar uma cidade, algumas ruas não podiam ser selecionadas e no lugar delas aparecia o céu (relato no GitHub). Causa: quando um nó de rua era movido durante o carregamento, nosso patch devolvia por engano ao jogo uma cópia antiga dos dados do nó, e o nó saía da lista do jogo do que fica em cada lugar do mapa. Correção: o patch agora só lê o número e a posição do nó e não devolve nada. Funciona também com o modo completo do Limit Changer. Os saves não são danificados – o jogo refaz essa lista a cada carregamento.",
                "• После загрузки города некоторые дороги нельзя было выделить, а на их месте было видно небо (сообщение на GitHub). Причина: когда во время загрузки узел дороги сдвигался, наш патч по ошибке возвращал игре старую копию данных узла, и узел выпадал из списка игры «что где лежит на карте». Исправление: теперь патч только читает номер и положение узла и ничего не возвращает. Работает и с полным режимом Limit Changer. Сохранения не повреждены – игра строит этот список заново при каждой загрузке.",
                "• 加载城市后，部分道路无法选中，原处显示为天空（GitHub 反馈）。原因：加载过程中移动道路节点时，我们的补丁误将节点数据的旧副本交还给游戏，导致节点从游戏的“地图上什么东西在哪里”列表中丢失。修复：补丁现在只读取节点编号和位置，不再交还任何数据。同样兼容 Limit Changer 完整模式。存档没有损坏——游戏每次加载都会重建这份列表。");
            D(d, "While loading a city, the game fits the terrain to buildings, roads and zones in the 81 map tiles one after another – about 20–25 seconds in a big city. This mod computes these tiles at the same time on several CPU cores. Results are committed in the same order as in the game, so the city is bit-for-bit identical – nothing is stored in your save.",
                "Beim Laden einer Stadt passt das Spiel das Gelände nacheinander in den 81 Kartenkacheln an Gebäude, Straßen und Zonen an – in einer großen Stadt etwa 20–25 Sekunden. Dieser Mod berechnet diese Kacheln gleichzeitig auf mehreren CPU-Kernen. Die Ergebnisse werden in derselben Reihenfolge wie im Spiel übernommen, daher ist die Stadt bitgenau identisch – nichts wird im Spielstand gespeichert.",
                "Al cargar una ciudad, el juego ajusta el terreno a edificios, carreteras y zonas en las 81 casillas del mapa una tras otra: unos 20–25 segundos en una ciudad grande. Este mod calcula esas casillas a la vez en varios núcleos de CPU. Los resultados se confirman en el mismo orden que en el juego, así que la ciudad es idéntica bit a bit; nada se guarda en tu partida.",
                "Au chargement d'une ville, le jeu ajuste le terrain aux bâtiments, routes et zones dans les 81 tuiles de la carte l'une après l'autre – environ 20–25 secondes dans une grande ville. Ce mod calcule ces tuiles en même temps sur plusieurs cœurs CPU. Les résultats sont validés dans le même ordre que dans le jeu, la ville est donc identique au bit près – rien n'est stocké dans votre sauvegarde.",
                "도시를 불러올 때 게임은 맵의 81개 타일에서 지형을 건물, 도로, 구역에 차례로 맞춥니다 – 대도시에서 약 20–25초. 이 모드는 이 타일들을 여러 CPU 코어에서 동시에 계산합니다. 결과는 게임과 같은 순서로 반영되므로 도시는 비트 단위까지 동일합니다 – 저장 파일에는 아무것도 기록하지 않습니다.",
                "Ao carregar uma cidade, o jogo ajusta o terreno aos edifícios, ruas e zonas nos 81 blocos do mapa um após o outro – cerca de 20–25 segundos numa cidade grande. Este mod calcula esses blocos ao mesmo tempo em vários núcleos de CPU. Os resultados são aplicados na mesma ordem do jogo, então a cidade fica idêntica bit a bit – nada é gravado no seu save.",
                "При загрузке города игра по очереди подгоняет рельеф под здания, дороги и зоны в 81 клетке карты – в большом городе около 20–25 секунд. Этот мод считает эти клетки одновременно на нескольких ядрах процессора. Результаты применяются в том же порядке, что и в игре, поэтому город идентичен до бита – в сохранение ничего не записывается.",
                "加载城市时，游戏会依次在地图的 81 个地块中让地形适配建筑、道路和分区——大城市约 20–25 秒。本模组在多个 CPU 核心上同时计算这些地块。结果按与游戏相同的顺序提交，因此城市逐位完全相同——不向存档写入任何内容。");
            D(d, "• Supports Loading Screen Mod Revisited – not a replacement, use both together.\n• Nothing to set up – it works by itself on every load.\n• On the loading screen the mod's panel shows its progress (next to the Loading Screen Mod panels).\n• After loading, a window shows the slowest-starting mods and why the city stands still for a moment.\n• Options → " + N + " – toggles and times of the last load.\n• If another mod changes the same game code, the mod falls back to normal loading by itself.",
                "• Unterstützt Loading Screen Mod Revisited – kein Ersatz, nutze beide zusammen.\n• Nichts einzustellen – funktioniert bei jedem Laden von selbst.\n• Auf dem Ladebildschirm zeigt das Panel des Mods seinen Fortschritt (neben den Panels von Loading Screen Mod).\n• Nach dem Laden zeigt ein Fenster die am langsamsten startenden Mods und warum die Stadt kurz stillsteht.\n• Optionen → " + N + " – Schalter und Zeiten des letzten Ladens.\n• Ändert ein anderer Mod denselben Spielcode, kehrt der Mod selbst zum normalen Laden zurück.",
                "• Complementa Loading Screen Mod Revisited: no lo sustituye, usa ambos juntos.\n• No hay nada que configurar: funciona solo en cada carga.\n• En la pantalla de carga el panel del mod muestra su progreso (junto a los paneles de Loading Screen Mod).\n• Tras la carga, una ventana muestra los mods que más tardan en iniciarse y por qué la ciudad se detiene un momento.\n• Opciones → " + N + ": interruptores y tiempos de la última carga.\n• Si otro mod cambia el mismo código del juego, el mod vuelve solo a la carga normal.",
                "• Complète Loading Screen Mod Revisited – ce n'est pas un remplaçant, utilisez les deux ensemble.\n• Rien à régler – fonctionne tout seul à chaque chargement.\n• Sur l'écran de chargement, le panneau du mod montre sa progression (à côté des panneaux de Loading Screen Mod).\n• Après le chargement, une fenêtre montre les mods les plus lents à démarrer et pourquoi la ville reste figée un instant.\n• Options → " + N + " – interrupteurs et durées du dernier chargement.\n• Si un autre mod modifie le même code du jeu, le mod revient seul au chargement normal.",
                "• Loading Screen Mod Revisited를 보조합니다 – 대체품이 아니니 둘 다 함께 사용하세요.\n• 설정할 것이 없습니다 – 불러올 때마다 알아서 작동합니다.\n• 불러오기 화면에서 모드 패널이 진행 상황을 보여 줍니다(Loading Screen Mod 패널 옆).\n• 불러온 뒤 창에 가장 느리게 시작되는 모드와 도시가 잠시 멈추는 이유가 표시됩니다.\n• 옵션 → " + N + " – 스위치와 마지막 불러오기 시간.\n• 다른 모드가 같은 게임 코드를 바꾸면 모드가 스스로 일반 불러오기로 돌아갑니다.",
                "• Complementa o Loading Screen Mod Revisited – não é substituto, use os dois juntos.\n• Nada para configurar – funciona sozinho em cada carregamento.\n• Na tela de carregamento o painel do mod mostra o progresso (ao lado dos painéis do Loading Screen Mod).\n• Após carregar, uma janela mostra os mods que mais demoram para iniciar e por que a cidade fica parada por um momento.\n• Opções → " + N + " – chaves e tempos do último carregamento.\n• Se outro mod muda o mesmo código do jogo, o mod volta sozinho ao carregamento normal.",
                "• Помогает Loading Screen Mod Revisited – это не замена, используйте оба вместе.\n• Ничего не нужно настраивать – работает само при каждой загрузке.\n• На экране загрузки панель мода показывает прогресс (рядом с панелями Loading Screen Mod).\n• После загрузки окно показывает медленнее всего запускаемые моды и причину, по которой город ненадолго стоит.\n• Настройки → " + N + " – переключатели и время последней загрузки.\n• Если другой мод меняет тот же код игры, мод сам возвращается к обычной загрузке.",
                "• 辅助 Loading Screen Mod Revisited——不是替代品，请两者一起使用。\n• 无需设置——每次加载时自动工作。\n• 在加载画面上，模组面板显示进度（位于 Loading Screen Mod 面板旁）。\n• 加载后，窗口显示启动最慢的模组以及城市短暂停住的原因。\n• 选项 → " + N + "——开关和上次加载的耗时。\n• 如果其他模组修改了同一段游戏代码，本模组会自动回到普通加载。");
            D(d, "TEST version – back up your saves. Report problems on Discord (CPU, mod list, output_log.txt).",
                "TEST-Version – sichere deine Spielstände. Probleme bitte auf Discord melden (CPU, Modliste, output_log.txt).",
                "Versión de PRUEBA: haz copia de tus partidas. Informa de problemas en Discord (CPU, lista de mods, output_log.txt).",
                "Version TEST – sauvegardez vos parties. Signalez les problèmes sur Discord (CPU, liste des mods, output_log.txt).",
                "TEST 버전 – 저장 파일을 백업하세요. 문제는 Discord에 알려 주세요 (CPU, 모드 목록, output_log.txt).",
                "Versão de TESTE – faça backup dos seus saves. Relate problemas no Discord (CPU, lista de mods, output_log.txt).",
                "ТЕСТОВАЯ версия – сделайте копию сохранений. О проблемах пишите в Discord (процессор, список модов, output_log.txt).",
                "测试版——请备份存档。问题请在 Discord 反馈（CPU、模组列表、output_log.txt）。");

            // Szybsze wychodzenie z gry.
            D(d, "Faster game exit", "Schnelleres Beenden des Spiels", "Salida más rápida del juego", "Fermeture plus rapide du jeu", "더 빠른 게임 종료", "Saída mais rápida do jogo", "Быстрый выход из игры", "更快退出游戏");
            D(d, "On exit the game spends a long time cleaning up memory. The mod waits until the game unloads the city and disables the mods, saves the settings and ends the game at once – the system cleans up the rest. Not used while a city is being saved. Applies immediately.",
                "Beim Beenden räumt das Spiel lange den Speicher auf. Der Mod wartet, bis das Spiel die Stadt entladen und die Mods deaktiviert hat, speichert die Einstellungen und beendet das Spiel sofort – den Rest räumt das System auf. Nicht aktiv, während eine Stadt gespeichert wird. Wirkt sofort.",
                "Al salir, el juego tarda mucho en limpiar la memoria. El mod espera a que el juego descargue la ciudad y desactive los mods, guarda los ajustes y cierra el juego al instante; el sistema limpia el resto. No se usa mientras se guarda una ciudad. Se aplica de inmediato.",
                "À la fermeture, le jeu met longtemps à nettoyer la mémoire. Le mod attend que le jeu décharge la ville et désactive les mods, enregistre les réglages et ferme aussitôt le jeu – le système nettoie le reste. Inactif pendant la sauvegarde d'une ville. Effet immédiat.",
                "게임 종료 시 메모리 정리에 시간이 오래 걸립니다. 모드는 게임이 도시를 내리고 모드를 끌 때까지 기다린 뒤 설정을 저장하고 게임을 바로 종료합니다. 나머지는 시스템이 정리합니다. 도시를 저장하는 동안에는 작동하지 않습니다. 즉시 적용됩니다.",
                "Ao sair, o jogo demora para limpar a memória. O mod espera o jogo descarregar a cidade e desativar os mods, salva as configurações e encerra o jogo na hora – o sistema limpa o resto. Não é usado enquanto uma cidade está sendo salva. Aplica-se imediatamente.",
                "При выходе игра долго очищает память. Мод ждёт, пока игра выгрузит город и отключит моды, сохраняет настройки и сразу завершает игру – остальное очищает система. Не действует во время сохранения города. Применяется сразу.",
                "退出时游戏会花很长时间清理内存。本模组会等游戏卸载城市并停用模组，保存设置后立即结束游戏，其余由系统清理。保存城市时不会启用。立即生效。");

            // Wspólne okno powitalne (TekstyOkna).
            D(d, "Welcome to {0}!", "Willkommen bei {0}!", "¡Bienvenido a {0}!", "Bienvenue dans {0} !", "{0}에 오신 것을 환영합니다!", "Bem-vindo ao {0}!", "Добро пожаловать в {0}!", "欢迎使用 {0}！");
            D(d, "{0} – updated to {1}", "{0} – aktualisiert auf {1}", "{0}: actualizado a {1}", "{0} – mis à jour en {1}", "{0} – {1}(으)로 업데이트됨", "{0} – atualizado para {1}", "{0} – обновлено до {1}", "{0} 已更新到 {1}");
            D(d, "Welcome to NerdTV mods!", "Willkommen bei den NerdTV-Mods!", "¡Bienvenido a los mods de NerdTV!", "Bienvenue dans les mods NerdTV !", "NerdTV 모드에 오신 것을 환영합니다!", "Bem-vindo aos mods da NerdTV!", "Добро пожаловать в моды NerdTV!", "欢迎使用 NerdTV 模组！");
            D(d, "NerdTV mods – what's new", "NerdTV-Mods – was ist neu", "Mods de NerdTV: novedades", "Mods NerdTV – nouveautés", "NerdTV 모드 – 새로운 점", "Mods da NerdTV – novidades", "Моды NerdTV – что нового", "NerdTV 模组——更新内容");
            D(d, "What's new:", "Neu:", "Novedades:", "Nouveautés :", "새로운 점:", "Novidades:", "Что нового:", "更新内容：");
            D(d, "New", "Neu", "Nuevo", "Nouveau", "신규", "Novo", "Новый", "新");
            D(d, "Remind me later", "Später erinnern", "Recordármelo más tarde", "Me le rappeler plus tard", "나중에 알림", "Lembrar depois", "Напомнить позже", "稍后提醒");
            D(d, "Don't show again", "Nicht mehr anzeigen", "No volver a mostrar", "Ne plus afficher", "다시 보지 않기", "Não mostrar novamente", "Больше не показывать", "不再显示");
            return d;
        }
    }
}
