using System.Collections.Generic;
using MegaCrit.Sts2.Core.Localization;

namespace QuickReseed;

/// <summary>
/// The mod's own UI text, keyed by the game's three-letter language codes (see LocManager._supportedLanguages).
/// The word for "seed" in each language matches the game's own CUSTOM_RUN_SCREEN.SEED_LABEL translation so the
/// terminology is consistent with the rest of the UI.
///
/// Kept out of the game's LocTables on purpose: LocManager rebuilds every table from disk on each language
/// change, which would drop injected keys. Lookups happen at display time, so switching language mid-run works.
/// </summary>
internal static class Strings
{
    public const string ButtonKey = "button";
    public const string HeaderKey = "header";
    public const string BodyKey = "body";

    private const string Fallback = "eng";

    // {0} = localized character name, {1} = localized game-mode label (may contain BBCode colour tags).
    private static readonly Dictionary<string, Dictionary<string, string>> Table = new()
    {
        ["eng"] = new()
        {
            [ButtonKey] = "Reseed",
            [HeaderKey] = "Reseed this run?",
            [BodyKey] = "Start a new run as {0} in {1} mode on a new random seed.\nYour current run will be lost.",
        },
        ["zhs"] = new()
        {
            [ButtonKey] = "换种子重开",
            [HeaderKey] = "要换种子重开吗？",
            [BodyKey] = "将以{0}在{1}模式下使用新的随机种子开始新游戏。\n当前游戏进度将会丢失。",
        },
        ["zht"] = new()
        {
            [ButtonKey] = "換種子重開",
            [HeaderKey] = "要換種子重開嗎？",
            [BodyKey] = "將以{0}在{1}模式下使用新的隨機種子開始新遊戲。\n目前的遊戲進度將會遺失。",
        },
        ["jpn"] = new()
        {
            [ButtonKey] = "シード変更",
            [HeaderKey] = "シード値を変えてやり直しますか？",
            [BodyKey] = "{0}で{1}モードのまま、新しいランダムなシード値で最初からやり直します。\n現在のプレイは失われます。",
        },
        ["kor"] = new()
        {
            [ButtonKey] = "시드 변경",
            [HeaderKey] = "새 시드로 다시 시작할까요?",
            [BodyKey] = "{0}(으)로 {1} 모드에서 새로운 무작위 시드로 다시 시작합니다.\n현재 진행 상황은 사라집니다.",
        },
        ["deu"] = new()
        {
            [ButtonKey] = "Neuer Seed",
            [HeaderKey] = "Mit neuem Seed neu starten?",
            [BodyKey] = "Starte einen neuen Run als {0} im Modus {1} mit einem neuen zufälligen Seed.\nDein aktueller Run geht verloren.",
        },
        ["fra"] = new()
        {
            [ButtonKey] = "Nouvel identifiant",
            [HeaderKey] = "Recommencer avec un nouvel identifiant ?",
            [BodyKey] = "Commencer une nouvelle partie avec {0} en mode {1} avec un nouvel identifiant aléatoire.\nVotre partie actuelle sera perdue.",
        },
        ["esp"] = new()
        {
            [ButtonKey] = "Nueva semilla",
            [HeaderKey] = "¿Reiniciar con una nueva semilla?",
            [BodyKey] = "Comienza una nueva partida como {0} en modo {1} con una semilla aleatoria nueva.\nPerderás tu partida actual.",
        },
        ["spa"] = new()
        {
            [ButtonKey] = "Nuevo código",
            [HeaderKey] = "¿Reiniciar con un nuevo código de partida?",
            [BodyKey] = "Empieza una nueva partida como {0} en modo {1} con un código de partida aleatorio nuevo.\nPerderás tu partida actual.",
        },
        ["ptb"] = new()
        {
            [ButtonKey] = "Novo código",
            [HeaderKey] = "Reiniciar com um novo código de partida?",
            [BodyKey] = "Começar uma nova partida como {0} no modo {1} com um código de partida aleatório novo.\nSua partida atual será perdida.",
        },
        ["ita"] = new()
        {
            [ButtonKey] = "Nuovo seed",
            [HeaderKey] = "Ricominciare con un nuovo seed?",
            [BodyKey] = "Inizia una nuova partita come {0} in modalità {1} con un nuovo seed casuale.\nLa partita attuale andrà persa.",
        },
        ["pol"] = new()
        {
            [ButtonKey] = "Nowe ziarno",
            [HeaderKey] = "Zacząć od nowa z nowym ziarnem?",
            [BodyKey] = "Rozpocznij nową wyprawę jako {0} w trybie {1} z nowym losowym ziarnem.\nObecna wyprawa zostanie utracona.",
        },
        ["rus"] = new()
        {
            [ButtonKey] = "Новый сид",
            [HeaderKey] = "Начать заново с новым сидом?",
            [BodyKey] = "Начать новую игру за {0} в режиме «{1}» с новым случайным сидом.\nТекущая игра будет потеряна.",
        },
        ["tur"] = new()
        {
            [ButtonKey] = "Yeni seed",
            [HeaderKey] = "Yeni bir seed ile yeniden başlatılsın mı?",
            [BodyKey] = "{0} ile {1} modunda yeni rastgele bir seed ile yeni bir oyun başlat.\nMevcut oyunun kaybolacak.",
        },
        ["ind"] = new()
        {
            [ButtonKey] = "Benih baru",
            [HeaderKey] = "Mulai ulang dengan benih baru?",
            [BodyKey] = "Mulai permainan baru sebagai {0} dalam mode {1} dengan benih acak yang baru.\nPermainanmu saat ini akan hilang.",
        },
        ["tha"] = new()
        {
            [ButtonKey] = "เปลี่ยนรหัสแผนที่",
            [HeaderKey] = "เริ่มใหม่ด้วยรหัสแผนที่ใหม่หรือไม่?",
            [BodyKey] = "เริ่มการเดินทางใหม่ด้วย {0} ในโหมด {1} โดยใช้รหัสแผนที่สุ่มใหม่\nการเดินทางปัจจุบันจะหายไป",
        },
        ["ara"] = new()
        {
            [ButtonKey] = "بذرة جديدة",
            [HeaderKey] = "إعادة البدء ببذرة جديدة؟",
            [BodyKey] = "ابدأ لعبة جديدة بشخصية {0} في وضع {1} ببذرة عشوائية جديدة.\nستفقد لعبتك الحالية.",
        },
    };

    public static IEnumerable<string> Languages => Table.Keys;

    public static IEnumerable<string> KeysFor(string language) => Table[language].Keys;

    public static string Get(string key)
    {
        var language = LocManager.Instance?.Language ?? Fallback;
        return Get(language, key);
    }

    public static string Get(string language, string key)
    {
        if (Table.TryGetValue(language, out var entries) && entries.TryGetValue(key, out var text))
        {
            return text;
        }
        return Table[Fallback][key];
    }
}
