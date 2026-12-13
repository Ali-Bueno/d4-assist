using D4Assist.Navigation;

namespace D4Assist.Strings;

/// <summary>What Ctrl+Alt+Shift+W speaks, per language (WhereAnnouncer).</summary>
/// <param name="AreaFormat">{0}: the area's name with its territory and region.</param>
/// <param name="PartFormat">{0}: the part of the map the player stands in, a direction (NavigationPhrases) or <paramref name="Center"/>.</param>
/// <param name="Center">The middle of the map.</param>
/// <param name="NearestFormat">{0}: the nearest waypoint's name, {1}: the meters to it, {2}: its direction.</param>
/// <param name="NearestNotActivatedFormat">The same for a waypoint the player has not activated.</param>
/// <param name="Unreadable">The player's spot can't be read (no game, or no character in a world).</param>
public sealed record WhereStrings(
    string AreaFormat, string PartFormat, string Center, string NearestFormat, string NearestNotActivatedFormat, string Unreadable)
{
    public static readonly WhereStrings Spanish = new(
        "{0}.", "Zona del mapa: {0}.", "centro",
        "Punto de ruta más cercano: {0}, {1} metros, {2}.",
        "Punto de ruta más cercano: {0}, sin activar, {1} metros, {2}.",
        "No puedo leer dónde estás.");

    public static readonly WhereStrings English = new(
        "{0}.", "Part of the map: {0}.", "center",
        "Nearest waypoint: {0}, {1} meters, {2}.",
        "Nearest waypoint: {0}, not activated, {1} meters, {2}.",
        "Can't read where you are.");

    public static readonly WhereStrings German = new(
        "{0}.", "Kartenbereich: {0}.", "Mitte",
        "Nächster Wegpunkt: {0}, {1} Meter, {2}.",
        "Nächster Wegpunkt: {0}, nicht aktiviert, {1} Meter, {2}.",
        "Dein Standort kann nicht gelesen werden.");

    public static readonly WhereStrings French = new(
        "{0}.", "Partie de la carte : {0}.", "centre",
        "Point de passage le plus proche : {0}, {1} mètres, {2}.",
        "Point de passage le plus proche : {0}, non activé, {1} mètres, {2}.",
        "Impossible de lire votre position.");

    public static readonly WhereStrings Italian = new(
        "{0}.", "Parte della mappa: {0}.", "centro",
        "Punto di viaggio più vicino: {0}, {1} metri, {2}.",
        "Punto di viaggio più vicino: {0}, non attivato, {1} metri, {2}.",
        "Impossibile leggere la tua posizione.");

    public static readonly WhereStrings Polish = new(
        "{0}.", "Część mapy: {0}.", "środek",
        "Najbliższy punkt podróży: {0}, {1} metrów, {2}.",
        "Najbliższy punkt podróży: {0}, nieaktywowany, {1} metrów, {2}.",
        "Nie można odczytać twojego położenia.");

    public static readonly WhereStrings Portuguese = new(
        "{0}.", "Parte do mapa: {0}.", "centro",
        "Ponto de viagem mais próximo: {0}, {1} metros, {2}.",
        "Ponto de viagem mais próximo: {0}, não ativado, {1} metros, {2}.",
        "Não foi possível ler onde você está.");

    public static readonly WhereStrings Russian = new(
        "{0}.", "Часть карты: {0}.", "центр",
        "Ближайшая путевая точка: {0}, {1} метров, {2}.",
        "Ближайшая путевая точка: {0}, не активирована, {1} метров, {2}.",
        "Не удаётся прочитать ваше местоположение.");

    public static readonly WhereStrings Turkish = new(
        "{0}.", "Haritanın bölümü: {0}.", "orta",
        "En yakın geçiş noktası: {0}, {1} metre, {2}.",
        "En yakın geçiş noktası: {0}, etkin değil, {1} metre, {2}.",
        "Konumunuz okunamıyor.");

    public static readonly WhereStrings Japanese = new(
        "{0}。", "マップ上の位置：{0}。", "中央",
        "最寄りのウェイポイント：{0}、{1}メートル、{2}。",
        "最寄りのウェイポイント：{0}（未解放）、{1}メートル、{2}。",
        "現在地を読み取れません。");

    public static readonly WhereStrings Korean = new(
        "{0}.", "지도상 위치: {0}.", "중앙",
        "가장 가까운 웨이포인트: {0}, {1}미터, {2}.",
        "가장 가까운 웨이포인트: {0}, 비활성, {1}미터, {2}.",
        "현재 위치를 읽을 수 없습니다.");

    public static readonly WhereStrings ChineseSimplified = new(
        "{0}。", "地图方位：{0}。", "中部",
        "最近的传送点：{0}，{1}米，{2}。",
        "最近的传送点：{0}（未激活），{1}米，{2}。",
        "无法读取你的位置。");

    public static readonly WhereStrings ChineseTraditional = new(
        "{0}。", "地圖方位：{0}。", "中部",
        "最近的傳送點：{0}，{1}公尺，{2}。",
        "最近的傳送點：{0}（未啟用），{1}公尺，{2}。",
        "無法讀取你的位置。");

    public static WhereStrings For(SpeechLanguage language) => language switch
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
