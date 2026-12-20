using D4Assist.Navigation;

namespace D4Assist.Strings;

/// <summary>What the map menu on Shift+F1 speaks (WaypointListBridge, user request 2026-11-06), per language.</summary>
/// <param name="MenuOpened">Said before the first entry when the menu opens.</param>
/// <param name="Waypoints">The activated waypoints' list.</param>
/// <param name="Dungeons">The dungeon entrances' list.</param>
/// <param name="Cellars">The cellar entrances' list.</param>
/// <param name="Strongholds">The strongholds' list.</param>
/// <param name="Lairs">The boss lairs' list.</param>
/// <param name="Quests">The list of the places the map marks for the quests in progress, one per quest.</param>
/// <param name="NotActivated">The list of the waypoints not activated yet.</param>
/// <param name="ListOpenedFormat">{0}: a list's name, {1}: how many entries it holds.</param>
/// <param name="EmptyFormat">{0}: a list's name; said when this world holds none.</param>
/// <param name="ChosenGuideFormat">D-pad left toward the place last chosen in a list: {0} its name, {1} the meters to it.</param>
/// <param name="ChosenReached">Said on reaching the chosen place.</param>
/// <param name="ChosenTooFarFormat">D-pad left while the chosen place lies beyond the guide's reach: {0} its name, {1} the meters to it,
/// {2} its direction.</param>
/// <param name="ReadingFormat">{0}: a list's name; said while a slow list (the quests) is read, which takes seconds.</param>
public sealed record MapMenuStrings(
    string MenuOpened, string Waypoints, string Dungeons, string Cellars, string Strongholds, string Lairs, string Quests, string NotActivated,
    string ListOpenedFormat, string EmptyFormat,
    string ChosenGuideFormat, string ChosenReached, string ChosenTooFarFormat, string ReadingFormat)
{
    public static readonly MapMenuStrings Spanish = new("Menú del mapa.", "Puntos de ruta", "Mazmorras", "Sótanos", "Fortalezas", "Guaridas de jefes", "Misiones", "Puntos de ruta sin activar",
        "{0} por distancia: {1}.", "{0}: ninguno en este mundo.",
        "Destino elegido: {0}, {1} metros.", "Destino alcanzado.",
        "{0}: {1} metros, {2}. Demasiado lejos para la guía: viaja más cerca y pulsa otra vez.", "{0}: leyendo, unos segundos.");

    public static readonly MapMenuStrings English = new("Map menu.", "Waypoints", "Dungeons", "Cellars", "Strongholds", "Boss lairs", "Quests", "Waypoints not activated",
        "{0} by distance: {1}.", "{0}: none in this world.",
        "Chosen place: {0}, {1} meters.", "Place reached.",
        "{0}: {1} meters, {2}. Too far for the guide: travel nearer and press again.", "{0}: reading, a few seconds.");

    public static readonly MapMenuStrings German = new("Kartenmenü.", "Wegpunkte", "Dungeons", "Keller", "Stützpunkte", "Boss-Unterschlüpfe", "Quests", "Nicht aktivierte Wegpunkte",
        "{0} nach Entfernung: {1}.", "{0}: keine in dieser Welt.",
        "Gewähltes Ziel: {0}, {1} Meter.", "Ziel erreicht.",
        "{0}: {1} Meter, {2}. Zu weit für die Führung: reise näher heran und drücke erneut.", "{0}: wird gelesen, einige Sekunden.");

    public static readonly MapMenuStrings French = new("Menu de la carte.", "Points de passage", "Donjons", "Caves", "Bastions", "Repaires de boss", "Quêtes", "Points de passage non activés",
        "{0} par distance : {1}.", "{0} : aucun dans ce monde.",
        "Lieu choisi : {0}, {1} mètres.", "Lieu atteint.",
        "{0} : {1} mètres, {2}. Trop loin pour le guide : rapprochez-vous et appuyez à nouveau.", "{0} : lecture, quelques secondes.");

    public static readonly MapMenuStrings Italian = new("Menu della mappa.", "Punti di teletrasporto", "Spedizioni", "Cantine", "Roccaforti", "Tane dei boss", "Missioni", "Punti di teletrasporto non attivati",
        "{0} per distanza: {1}.", "{0}: nessuno in questo mondo.",
        "Luogo scelto: {0}, {1} metri.", "Luogo raggiunto.",
        "{0}: {1} metri, {2}. Troppo lontano per la guida: avvicinati e premi di nuovo.", "{0}: lettura, alcuni secondi.");

    public static readonly MapMenuStrings Polish = new("Menu mapy.", "Punkty podróży", "Lochy", "Piwnice", "Twierdze", "Leża bossów", "Zadania", "Nieaktywowane punkty podróży",
        "{0} według odległości: {1}.", "{0}: brak w tym świecie.",
        "Wybrany cel: {0}, {1} metrów.", "Cel osiągnięty.",
        "{0}: {1} metrów, {2}. Za daleko dla przewodnika: podróżuj bliżej i naciśnij ponownie.", "{0}: odczytywanie, kilka sekund.");

    public static readonly MapMenuStrings Portuguese = new("Menu do mapa.", "Pontos de teleporte", "Masmorras", "Porões", "Fortalezas", "Covis de chefes", "Missões", "Pontos de teleporte não ativados",
        "{0} por distância: {1}.", "{0}: nenhum neste mundo.",
        "Destino escolhido: {0}, {1} metros.", "Destino alcançado.",
        "{0}: {1} metros, {2}. Longe demais para o guia: viaje para mais perto e pressione de novo.", "{0}: lendo, alguns segundos.");

    public static readonly MapMenuStrings Russian = new("Меню карты.", "Порталы", "Подземелья", "Погреба", "Твердыни", "Логова боссов", "Задания", "Неактивированные порталы",
        "{0} по расстоянию: {1}.", "{0}: нет в этом мире.",
        "Выбранная цель: {0}, {1} м.", "Цель достигнута.",
        "{0}: {1} м, {2}. Слишком далеко для проводника: переместитесь ближе и нажмите снова.", "{0}: чтение, несколько секунд.");

    public static readonly MapMenuStrings Turkish = new("Harita menüsü.", "Işınlanma noktaları", "Zindanlar", "Mahzenler", "Kaleler", "Boss inleri", "Görevler", "Etkinleştirilmemiş ışınlanma noktaları",
        "{0}, uzaklığa göre: {1}.", "{0}: bu dünyada yok.",
        "Seçilen hedef: {0}, {1} metre.", "Hedefe ulaşıldı.",
        "{0}: {1} metre, {2}. Rehber için çok uzak: daha yakına gidip tekrar basın.", "{0}: okunuyor, birkaç saniye.");

    public static readonly MapMenuStrings Japanese = new("マップメニュー。", "ウェイポイント", "ダンジョン", "地下室", "拠点", "ボスの巣", "クエスト", "未解放のウェイポイント",
        "{0}（距離順）：{1}。", "{0}：この世界にはありません。",
        "選択した場所：{0}、{1}メートル。", "到着しました。",
        "{0}：{1}メートル、{2}。ガイドには遠すぎます。近くへ移動してもう一度押してください。", "{0}：読み込み中、数秒かかります。");

    public static readonly MapMenuStrings Korean = new("지도 메뉴.", "순간이동 지점", "던전", "지하실", "요새", "우두머리 소굴", "퀘스트", "비활성 순간이동 지점",
        "{0}, 거리순: {1}.", "{0}: 이 세계에 없습니다.",
        "선택한 장소: {0}, {1}미터.", "도착했습니다.",
        "{0}: {1}미터, {2}. 안내하기에 너무 멉니다. 더 가까이 이동한 뒤 다시 누르세요.", "{0}: 읽는 중, 몇 초 걸립니다.");

    public static readonly MapMenuStrings ChineseSimplified = new("地图菜单。", "传送点", "地下城", "地窖", "据点", "首领巢穴", "任务", "未激活的传送点",
        "{0}（按距离）：{1}。", "{0}：此世界中没有。",
        "所选地点：{0}，{1}米。", "已到达。",
        "{0}：{1}米，{2}。距离太远，无法引导：请先靠近再按一次。", "{0}：正在读取，需要几秒。");

    public static readonly MapMenuStrings ChineseTraditional = new("地圖選單。", "傳送點", "地城", "地窖", "據點", "首領巢穴", "任務", "未啟用的傳送點",
        "{0}（依距離）：{1}。", "{0}：此世界中沒有。",
        "所選地點：{0}，{1}公尺。", "已到達。",
        "{0}：{1}公尺，{2}。距離太遠，無法引導：請先靠近再按一次。", "{0}：正在讀取，需要幾秒。");

    /// <summary>The spoken name of a list of the menu.</summary>
    public string Name(D4Assist.Game.MapListKind kind) => kind switch
    {
        D4Assist.Game.MapListKind.Waypoints => Waypoints,
        D4Assist.Game.MapListKind.Dungeons => Dungeons,
        D4Assist.Game.MapListKind.Cellars => Cellars,
        D4Assist.Game.MapListKind.Strongholds => Strongholds,
        D4Assist.Game.MapListKind.Lairs => Lairs,
        D4Assist.Game.MapListKind.Quests => Quests,
        D4Assist.Game.MapListKind.NotActivated => NotActivated,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static MapMenuStrings For(SpeechLanguage language) => language switch
    {
        SpeechLanguage.English => English,
        SpeechLanguage.French => French,
        SpeechLanguage.German => German,
        SpeechLanguage.Italian => Italian,
        SpeechLanguage.Polish => Polish,
        SpeechLanguage.Portuguese => Portuguese,
        SpeechLanguage.Russian => Russian,
        SpeechLanguage.Turkish => Turkish,
        SpeechLanguage.Japanese => Japanese,
        SpeechLanguage.Korean => Korean,
        SpeechLanguage.ChineseSimplified => ChineseSimplified,
        SpeechLanguage.ChineseTraditional => ChineseTraditional,
        _ => Spanish,
    };
}
