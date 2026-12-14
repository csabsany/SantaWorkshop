using System.Text.RegularExpressions;
using SantaWorkshop.Shared;
using SantaWorkshop.Simulation;

namespace SantaWorkshop.Web.Components;

/// <summary>User-interface texts in Hungarian (default) and English.</summary>
public static partial class Ui
{
    public static string Lang { get; set; } = Texts.Hungarian;

    public static bool IsHungarian => Lang == Texts.Hungarian;

    private static readonly Dictionary<string, (string En, string Hu)> Strings = new()
    {
        ["title"] = ("Santa's Workshop", "Télapó műhelye"),
        ["pause"] = ("⏸ Pause", "⏸ Szünet"),
        ["pauseTitle"] = ("Pause time", "Idő megállítása"),
        ["speedTitle"] = ("{0} simulation tick(s) per second", "{0} szimulációs lépés másodpercenként"),
        ["clock"] = ("Day {0} · {1:00}:00", "{0}. nap · {1:00}:00"),
        ["save"] = ("💾 Save", "💾 Mentés"),
        ["saveTitle"] = ("Save to browser storage (also autosaves every 30 seconds)", "Mentés a böngészőbe (30 másodpercenként magától is ment)"),
        ["newWorld"] = ("🌍 New world", "🌍 Új világ"),
        ["newWorldTitle"] = ("Discard this world and start over", "A világ eldobása és újrakezdés"),
        ["confirm"] = ("⚠ Click again to confirm", "⚠ Kattints újra a megerősítéshez"),
        ["langTitle"] = ("Switch language", "Nyelv váltása"),
        ["tool.Inspect"] = ("Watch", "Figyelés"),
        ["tool.Cookies"] = ("Cookies", "Süti"),
        ["tool.Magic"] = ("Magic", "Varázslat"),
        ["tool.Gift"] = ("Gifts", "Ajándék"),
        ["tool.Tool"] = ("Tools", "Szerszám"),
        ["tool.Reindeer"] = ("Reindeer", "Rénszarvas"),
        ["tool.Wolf"] = ("Wolf", "Farkas"),
        ["tool.Lokatepe"] = ("Lokatepe", "Lokatepe"),
        ["tool.Vezero"] = ("Vezero", "Vezeró"),
        ["help.Lokatepe"] = ("Click the map to release lokatepes: small, quick forest creatures that are easy prey.",
            "Kattints a térképre, és lokatepéket engedsz szabadon: kicsi, fürge erdei lények, könnyű zsákmány."),
        ["help.Vezero"] = ("Click the map to release a vezero herd: big shaggy beasts that fight back and can only be hunted in groups.",
            "Kattints a térképre, és egy vezerócsordát engedsz szabadon: nagy, bozontos vadak, visszatámadnak, csak csapatban lehet elejteni őket."),
        ["sound"] = ("Voices", "Hangok"),
        ["settings.title"] = ("Settings", "Beállítások"),
        ["settings.close"] = ("Close", "Bezárás"),
        ["settings.intro"] = ("These are the rules of the world. Changes apply immediately and are saved with the world; the elves still decide everything themselves.",
            "Ezek a világ szabályai. A változtatások azonnal életbe lépnek, és a világgal együtt mentődnek. Döntéseiket továbbra is maguk az elfek hozzák."),
        ["settings.preset"] = ("Preset", "Előbeállítás"),
        ["settings.reproduction"] = ("Children", "Gyerekvállalás"),
        ["settings.cooldown"] = ("Pause between children:", "Szünet két gyerek között:"),
        ["settings.cooldown.help"] = ("How long a parent waits before having another child.", "Mennyit vár egy szülő a következő gyerekig."),
        ["settings.pairing"] = ("Required affection:", "Szükséges kedvelés:"),
        ["settings.pairing.help"] = ("How much two elves must like each other (0–100) to have children.", "Mennyire kell kedvelniük egymást (0–100), hogy gyereket vállaljanak."),
        ["settings.twins"] = ("Chance of twins:", "Ikrek esélye:"),
        ["settings.fertility"] = ("Fertility:", "Termékenység:"),
        ["settings.fertility.help"] = ("Multiplies the chance that a ready couple has a child.", "Megszorozza az esélyt, hogy egy kész pár gyereket vállal."),
        ["settings.food"] = ("Food", "Élelem"),
        ["settings.wildFood"] = ("Wild food:", "Vadon termő étel:"),
        ["settings.wildFood.help"] = ("How many berries, mushrooms and nuts grow in the forests.", "Mennyi bogyó, gomba és dió terem az erdőkben."),
        ["settings.farmYield"] = ("Harvest of planted fields:", "Az ültetett bokrok termése:"),
        ["settings.farmGrowth"] = ("Days for a planted bush to ripen:", "Ennyi nap alatt érik be egy ültetett bokor:"),
        ["settings.life"] = ("Life", "Élet"),
        ["settings.adult"] = ("Adulthood begins at:", "Felnőttkor kezdete:"),
        ["settings.lifespan"] = ("Lifespan:", "Élettartam:"),
        ["settings.lifespan.help"] = ("Shortest lifespan and the extra random range. Applies to elves born from now on.", "A legrövidebb élettartam és a véletlen ráadás. A mostantól születő elfekre vonatkozik."),
        ["settings.maxPopulation"] = ("Population limit:", "Létszámkorlát:"),
        ["settings.maxPopulation.help"] = ("Above this no more children are born. Higher numbers make the simulation slower.", "E fölött nem születik több gyerek. A magasabb érték lassítja a szimulációt."),
        ["settings.newWorld"] = ("New world", "Új világ"),
        ["settings.newWorld.help"] = ("These only take effect when a new world is started.", "Ezek csak új világ indításakor lépnek életbe."),
        ["settings.mapSize"] = ("Map size:", "Térképméret:"),
        ["settings.initialElves"] = ("Elves at the start:", "Kezdő elfek száma:"),
        ["settings.days"] = ("days", "nap"),
        ["settings.defaults"] = ("Defaults", "Alapértékek"),
        ["settings.startNewWorld"] = ("Start a new world with these", "Új világ ezekkel"),
        ["settings.done"] = ("Done", "Kész"),
        ["soundTitle"] = ("Hear the elves speak (the selected elf, or the elves on screen when zoomed in)",
            "Halld az elfek beszédét (a kiválasztott elfet, vagy nagyítva a képernyőn láthatókat)"),
        ["act.Hunt"] = ("Hunting", "Vadászik"),
        ["act.Mine"] = ("Breaking stone", "Követ fejt"),
        ["elf.hunter"] = ("🏹 knows hunting", "🏹 ért a vadászathoz"),
        ["help.Reindeer"] = ("Click the map to release three reindeer. Elves who keep feeding them may tame them.",
            "Kattints a térképre, és három rénszarvast engedsz szabadon. Ha egy elf sokszor megeteti, megszelídítheti."),
        ["help.Wolf"] = ("Click the map to release a wolf. It hunts reindeer and elves until it starves or is driven away.",
            "Kattints a térképre, és szabadon engedsz egy farkast. Rénszarvasra és elfekre vadászik, amíg éhen nem hal vagy el nem kergetik."),
        ["act.Farm"] = ("Farming", "Gazdálkodik"),
        ["act.TendAnimal"] = ("Feeding a reindeer", "Rénszarvast etet"),
        ["act.Flee"] = ("Running from a wolf", "Menekül egy farkas elől"),
        ["act.Defend"] = ("Standing up to a wolf", "Szembeszáll egy farkassal"),
        ["elf.farmer"] = ("🌱 knows farming", "🌱 ért a földműveléshez"),
        ["elf.reindeer"] = ("🦌 reindeer: {0}", "🦌 rénszarvasa: {0}"),
        ["help.Inspect"] = ("Click an elf to observe its mind. You cannot command them.", "Kattints egy elfre, hogy belelásd a fejébe. Irányítani nem tudod őket."),
        ["help.Cookies"] = ("Click the map to drop a batch of cookies.", "Kattints a térképre, és sütit szórsz oda."),
        ["help.Magic"] = ("Click the map to add Christmas magic (energy).", "Kattints a térképre, és karácsonyi varázslatot (energiát) adsz."),
        ["help.Gift"] = ("Click the map to spawn wrapped gifts.", "Kattints a térképre, és becsomagolt ajándékok jelennek meg."),
        ["help.Tool"] = ("Click the map to spawn tools.", "Kattints a térképre, és szerszámok jelennek meg."),
        ["zoomHint"] = ("Scroll to zoom, drag to move the map.", "Görgővel nagyíthatsz, húzással mozgathatod a térképet."),
        ["zoomIn"] = ("Zoom in", "Nagyítás"),
        ["zoomOut"] = ("Zoom out", "Kicsinyítés"),
        ["zoomReset"] = ("Show the whole world", "Az egész világ"),
        ["follow"] = ("🎯 Follow", "🎯 Követés"),
        ["followTitle"] = ("Keep the selected elf in the centre", "A kiválasztott elf mindig középen marad"),
        ["waking"] = ("Waking the elves…", "Az elfek ébredeznek…"),
        ["tab.chronicle"] = ("📜 Chronicle", "📜 Krónika"),
        ["tab.dialogues"] = ("💬 Dialogues", "💬 Párbeszédek"),
        ["tab.charts"] = ("📈 History", "📈 Előzmények"),
        ["tab.language"] = ("🗣 Language", "🗣 Nyelv"),
        ["tab.elves"] = ("🧝 Elves", "🧝 Elfek"),
        ["chart.population"] = ("Population history", "A népesség alakulása"),
        ["chart.words"] = ("Vocabulary growth", "A szókincs növekedése"),
        ["chart.mood"] = ("Mood", "Hangulat"),
        ["series.population"] = ("Population", "Népesség"),
        ["series.families"] = ("Families", "Családok"),
        ["series.buildings"] = ("Buildings", "Épületek"),
        ["series.words"] = ("Known words", "Ismert szavak"),
        ["series.happiness"] = ("Happiness", "Boldogság"),
        ["series.hunger"] = ("Hunger", "Éhség"),
        ["stat.population"] = ("Population", "Népesség"),
        ["stat.happiness"] = ("Avg. happiness", "Átl. boldogság"),
        ["stat.hunger"] = ("Avg. hunger", "Átl. éhség"),
        ["stat.words"] = ("Known words", "Ismert szavak"),
        ["stat.families"] = ("Families", "Családok"),
        ["stat.buildings"] = ("Buildings", "Épületek"),
        ["stat.day"] = ("Simulation day", "Szimulációs nap"),
        ["stat.generations"] = ("Generations", "Nemzedékek"),
        ["stat.bornDied"] = ("Born / died", "Született / meghalt"),
        ["admired"] = ("👑 Most admired:", "👑 Legcsodáltabb:"),
        ["tradition"] = ("🕯 Tradition: {0} (since day {1})", "🕯 Hagyomány: {0} ({1}. nap óta)"),
        ["filter.major"] = ("Only major history", "Csak a nagy pillanatok"),
        ["filter.normal"] = ("Notable events", "Figyelemre méltó események"),
        ["filter.all"] = ("Everything", "Minden"),
        ["filter.topics"] = ("All topics", "Minden téma"),
        ["dayHeader"] = ("Day {0}", "{0}. nap"),
        ["chronicle.empty"] = ("Nothing worth telling has happened yet. Be patient.", "Még nem történt semmi említésre méltó. Légy türelmes."),
        ["cat.World"] = ("World", "Világ"),
        ["cat.Language"] = ("Language", "Nyelv"),
        ["cat.Birth"] = ("Birth", "Születés"),
        ["cat.Death"] = ("Death", "Halál"),
        ["cat.Building"] = ("Building", "Építés"),
        ["cat.Society"] = ("Society", "Társadalom"),
        ["cat.Discovery"] = ("Discovery", "Felfedezés"),
        ["cat.Danger"] = ("Danger", "Veszély"),
        ["cat.Player"] = ("Player", "Játékos"),
        ["lang.common"] = ("Common words", "Közös szavak"),
        ["lang.meaning"] = ("Meaning", "Jelentés"),
        ["lang.word"] = ("Word", "Szó"),
        ["lang.speakers"] = ("Speakers", "Beszélők"),
        ["lang.since"] = ("Since", "Mióta"),
        ["lang.sinceDay"] = ("day {0}", "{0}. nap"),
        ["lang.noConsensus"] = ("no consensus", "nincs egyetértés"),
        ["lang.noWord"] = ("no word yet", "még nincs szó"),
        ["lang.living"] = ("Living vocabulary", "Élő szókincs"),
        ["lang.origin"] = ("Origin", "Eredet"),
        ["lang.drifted"] = ("drifted from “{0}”, ", "„{0}” változata, "),
        ["lang.ancient"] = ("ancient", "ősi"),
        ["lang.inventor"] = ("{0}, day {1}", "{0}, {1}. nap"),
        ["lang.past"] = ("Words of the past", "Letűnt szavak"),
        ["lang.era"] = ("“{0}” meant {1} from day {2} to day {3}", "„{0}” jelentése {1} volt ({2}–{3}. nap)"),
        ["sort.name"] = ("Sort by name", "Név szerint"),
        ["sort.age"] = ("Sort by age", "Kor szerint"),
        ["sort.family"] = ("Sort by family", "Család szerint"),
        ["sort.happiness"] = ("Sort by happiness", "Boldogság szerint"),
        ["sort.influence"] = ("Sort by admiration", "Csodálat szerint"),
        ["col.name"] = ("Name", "Név"),
        ["col.age"] = ("Age", "Kor"),
        ["col.family"] = ("Family", "Család"),
        ["col.role"] = ("Role", "Szerep"),
        ["col.doing"] = ("Doing", "Mit csinál"),
        ["col.mood"] = ("Mood", "Hangulat"),
        ["elf.generation"] = ("Generation {0}", "{0}. nemzedék"),
        ["elf.age"] = ("{0} days old", "{0} napos"),
        ["elf.child"] = (" (child)", " (gyerek)"),
        ["elf.family"] = ("{0} family", "{0} család"),
        ["elf.says"] = ("says “{0}”", "mondja: „{0}”"),
        ["elf.partner"] = ("Partner", "Párja"),
        ["elf.parent"] = ("Parent", "Szülő"),
        ["elf.children"] = ("Children:", "Gyerekei:"),
        ["elf.close"] = ("Stop watching", "Megfigyelés vége"),
        ["elf.dead"] = ("This elf is no longer alive.", "Ez az elf már nem él."),
        ["elf.needs"] = ("Needs", "Szükségletek"),
        ["elf.fullness"] = ("Fullness", "Jóllakottság"),
        ["elf.energy"] = ("Energy", "Energia"),
        ["elf.happiness"] = ("Happiness", "Boldogság"),
        ["elf.health"] = ("Health", "Egészség"),
        ["elf.personality"] = ("Personality", "Személyiség"),
        ["elf.curiosity"] = ("Curiosity", "Kíváncsiság"),
        ["elf.generosity"] = ("Generosity", "Nagylelkűség"),
        ["elf.courage"] = ("Courage", "Bátorság"),
        ["elf.sociability"] = ("Sociability", "Társasági kedv"),
        ["elf.intelligence"] = ("Intelligence", "Intelligencia"),
        ["elf.carrying"] = ("Carrying", "Nála van"),
        ["elf.bow"] = ("bow", "íj"),
        ["elf.vocabulary"] = ("Vocabulary ({0} fluent)", "Szókincs ({0} biztos szó)"),
        ["elf.noWords"] = ("No words yet.", "Még nincs szava."),
        ["elf.relationships"] = ("Relationships", "Kapcsolatok"),
        ["elf.memories"] = ("Memories", "Emlékek"),
        ["elf.places"] = ("Knows of", "Ismert helyek"),
        ["elf.conversations"] = ("Recent conversations", "Legutóbbi beszélgetések"),
        ["confidence"] = ("Confidence {0}", "Biztosság: {0}"),
        ["rel.beloved"] = ("beloved", "imádott"),
        ["rel.friend"] = ("friend", "barát"),
        ["rel.acquaintance"] = ("acquaintance", "ismerős"),
        ["rel.neutral"] = ("neutral", "semleges"),
        ["rel.dislikes"] = ("dislikes", "nem kedveli"),
        ["rel.enemy"] = ("enemy", "ellenség"),
        ["dialogue.onlySelected"] = ("Only the selected elf", "Csak a kiválasztott elf"),
        ["dialogue.understood"] = ("understood", "megértette"),
        ["dialogue.confused"] = ("did not understand", "nem értette"),
        ["dialogue.newWord"] = ("new word!", "új szó!"),
        ["dialogue.place"] = ("and learned where", "és megtudta, hol"),
        ["dialogue.empty"] = ("Nobody has spoken yet.", "Még senki nem szólalt meg."),
        ["dialogue.means"] = ("means", "jelentése"),
        ["dialogue.intro"] = ("What the elves say to each other. The meaning shown is what the speaker had in mind; the listener may understand something else.",
            "Amit az elfek egymásnak mondanak. A jelentés az, amire a beszélő gondolt; a hallgató érthet mást is."),
        ["toast.title"] = ("✨ Emerged on its own", "✨ Magától alakult ki"),
        ["toast.close"] = ("Dismiss", "Bezárás"),
        ["toasts"] = ("Pop-ups", "Felugró hírek"),
        ["toastsTitle"] = ("Show pop-ups when something emerges that was not programmed", "Felugró hír, ha olyasmi alakul ki, ami nem volt beprogramozva"),
        ["status.welcome"] = ("Welcome back. The elves lived on to day {0}.", "Üdv újra! Az elfek a(z) {0}. napig éltek tovább."),
        ["status.saved"] = ("Saved day {0} ({1} KB).", "Elmentve: {0}. nap ({1} KB)."),
        ["status.saveFailed"] = ("Saving failed: browser storage is full or unavailable.", "A mentés nem sikerült: a böngésző tárhelye megtelt vagy nem elérhető."),
        ["status.newWorld"] = ("A new group of elves awakens beneath an ancient Christmas tree.", "Egy új elfcsapat ébred egy ősi karácsonyfa alatt."),
        ["act.Explore"] = ("Exploring the snow", "Felfedezi a havas tájat"),
        ["act.SeekFood"] = ("Looking for food", "Ételt keres"),
        ["act.Sleeping"] = ("Sleeping", "Alszik"),
        ["act.Rest"] = ("Heading off to rest", "Pihenni indul"),
        ["act.SocializeAlone"] = ("Looking for company", "Társaságot keres"),
        ["act.Socialize"] = ("Chatting with {0}", "Beszélget vele: {0}"),
        ["act.Gathering"] = ("At the Christmas tree", "A karácsonyfánál van"),
        ["act.GatherWood"] = ("Chopping wood", "Fát vág"),
        ["act.Build"] = ("Building", "Épít"),
        ["act.Bake"] = ("Baking cookies", "Sütit süt"),
        ["act.Craft"] = ("Crafting tools", "Szerszámot készít"),
        ["act.Deposit"] = ("Storing supplies", "Elrakja a készleteket"),
        ["act.Collect"] = ("Picking something up", "Felvesz valamit"),
        ["act.GiveGiftAlone"] = ("Carrying a gift", "Ajándékot visz"),
        ["act.GiveGift"] = ("Bringing a gift to {0}", "Ajándékot visz neki: {0}"),
        ["act.FollowParentAlone"] = ("Toddling around", "Totyog"),
        ["act.FollowParent"] = ("Following {0}", "Követi: {0}"),
        ["act.Idle"] = ("Thinking", "Gondolkodik"),
        ["memory.time"] = ("Day {0}, {1:00}:00", "{0}. nap, {1:00}:00")
    };

    public static string T(string key) =>
        Strings.TryGetValue(key, out var value) ? (IsHungarian ? value.Hu : value.En) : key;

    public static string T(string key, params object[] args) => string.Format(T(key), args);

    public static string Concept(Concept concept) => Texts.Concept(Lang, concept);

    public static string Resource(ResourceType type) => Texts.Term(Lang, $"r.{type}");

    public static string Role(string? role) => role is null ? "–" : Texts.Role(Lang, role);

    public static string Event(WorldEvent entry) => Texts.Describe(Lang, entry);

    public static string Tradition(Tradition tradition) => Texts.Tradition(Lang, Texts.TimeOfDay(tradition.Hour));

    public static string Relationship(double value) => T($"rel.{RelationshipGraph.Describe(value)}");

    private static readonly (Regex Pattern, string Hu)[] MemoryPatterns =
    [
        (MemoryRegex("^Found a forest$"), "Erdőt talált"),
        (MemoryRegex("^Found and opened a gift$"), "Talált és kibontott egy ajándékot"),
        (MemoryRegex("^Found a gift to share$"), "Talált egy ajándékot, amit továbbadhat"),
        (MemoryRegex("^Found (?<r>.+)$"), "Talált valamit: {r}"),
        (MemoryRegex("^Met (?<n>.+)$"), "Megismerkedett vele: {n}"),
        (MemoryRegex("^Was starving$"), "Éhezett"),
        (MemoryRegex("^Fell through thin ice$"), "Beszakadt alatta a jég"),
        (MemoryRegex("^Mourned (?<n>.+)$"), "Gyászolta: {n}"),
        (MemoryRegex("^Helped build (?<n>.+)$"), "Segített felépíteni: {n}"),
        (MemoryRegex("^Gathered at (?<n>.+) with (?<c>\\d+) others$"), "Összegyűlt a fánál ({n}) {c} társával"),
        (MemoryRegex("^(?<n>.+) was born$"), "Megszületett a gyermeke: {n}"),
        (MemoryRegex("^(?<n>.+) shared food with me$"), "{n} megosztotta vele az ételét"),
        (MemoryRegex("^Shared food with (?<n>.+)$"), "Megosztotta az ételét vele: {n}"),
        (MemoryRegex("^Saw (?<r>.+) fall from the sky$"), "Látta, ahogy az égből hullik: {r}"),
        (MemoryRegex("^Became friends with (?<n>.+)$"), "Barátok lettek: {n}"),
        (MemoryRegex("^Received a gift from (?<n>.+)$"), "Ajándékot kapott tőle: {n}"),
        (MemoryRegex("^Gave a gift to (?<n>.+)$"), "Ajándékot adott neki: {n}"),
        (MemoryRegex("^(?<n>.+) stole my food$"), "{n} ellopta az ételét"),
        (MemoryRegex("^Took food from (?<n>.+)$"), "Ételt vett el tőle: {n}"),
        (MemoryRegex("^Realised that berries grow into bushes$"), "Rájött, hogy a bogyóból bokor nő"),
        (MemoryRegex("^Fed a reindeer$"), "Megetetett egy rénszarvast"),
        (MemoryRegex("^Tamed a reindeer named (?<n>.+)$"), "Megszelídített egy rénszarvast: {n}"),
        (MemoryRegex("^Lost reindeer (?<n>.*)$"), "Elvesztette a rénszarvasát: {n}"),
        (MemoryRegex("^Attacked by a wolf$"), "Megtámadta egy farkas"),
        (MemoryRegex("^Saw a wolf$"), "Farkast látott"),
        (MemoryRegex("^Drove away a wolf together$"), "Együtt elkergettek egy farkast"),
        (MemoryRegex("^Caught an animal and ate its meat$"), "Elkapott egy állatot, és megette a húsát"),
        (MemoryRegex("^Brought down a vezero together$"), "Együtt elejtettek egy vezerót"),
        (MemoryRegex("^Was gored by a vezero$"), "Megsebezte egy vezeró"),
        (MemoryRegex("^The sky answered at the shrine$"), "Az ég válaszolt a szentélynél")
    ];

    private static readonly Dictionary<string, string> ResourceWords = new()
    {
        ["cookies"] = "süti", ["berries"] = "bogyó", ["Christmas magic"] = "karácsonyi varázslat",
        ["wood"] = "fa", ["gifts"] = "ajándék", ["tools"] = "szerszám", ["mushrooms"] = "gomba",
        ["nuts"] = "dió", ["meat"] = "hús", ["stone"] = "kő"
    };

    private static Regex MemoryRegex(string pattern) => new(pattern, RegexOptions.CultureInvariant);

    public static string Memory(MemoryEntry entry)
    {
        if (!IsHungarian)
        {
            return entry.Description;
        }

        foreach (var (pattern, hu) in MemoryPatterns)
        {
            var match = pattern.Match(entry.Description);
            if (!match.Success)
            {
                continue;
            }

            var resource = match.Groups["r"].Value;
            return hu.Replace("{n}", match.Groups["n"].Value)
                .Replace("{c}", match.Groups["c"].Value)
                .Replace("{r}", ResourceWords.GetValueOrDefault(resource, resource));
        }

        return entry.Description;
    }

    public static string ConceptIcon(Concept concept) => concept switch
    {
        SantaWorkshop.Shared.Concept.Food => "🍪",
        SantaWorkshop.Shared.Concept.Danger => "⚠",
        SantaWorkshop.Shared.Concept.Friend => "💛",
        SantaWorkshop.Shared.Concept.Gift => "🎁",
        SantaWorkshop.Shared.Concept.Home => "🏠",
        SantaWorkshop.Shared.Concept.Forest => "🌲",
        SantaWorkshop.Shared.Concept.Energy => "✨",
        SantaWorkshop.Shared.Concept.Animal => "🐾",
        _ => "🔧"
    };
}
