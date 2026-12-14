namespace SantaWorkshop.Simulation;

/// <summary>
/// Localized texts for chronicle events and simulation terms. Arguments starting with "§" are term
/// tokens (for example "§c.Food" or "§b.Storage") that are translated as well.
/// </summary>
public static class Texts
{
    public const string English = "en";
    public const string Hungarian = "hu";

    private static readonly Dictionary<string, (string En, string Hu)> Events = new()
    {
        ["ice.first"] = ("{0} fell through thin ice and barely escaped. The elves learned that ice can be dangerous.",
            "{0} beszakadt a vékony jégen, és épphogy kimászott. Az elfek megtanulták, hogy a jég veszélyes lehet."),
        ["ice"] = ("{0} fell through thin ice.", "{0} beszakadt a vékony jégen."),
        ["discover.first"] = ("{0} discovered {1} for the very first time.", "{0} elsőként fedezte fel: {1}."),
        ["discover"] = ("{0} discovered {1}.", "{0} felfedezte: {1}."),
        ["bake.first"] = ("{0} baked the first cookies in {1}.", "{0} megsütötte az első sütiket itt: „{1}”."),
        ["tool.first"] = ("{0} crafted the first tool by hand.", "{0} kézzel elkészítette az első szerszámot."),
        ["bow.first"] = ("{0} strung a springy branch and made the first bow. Hunters can now shoot from afar!",
            "{0} húrt feszített egy ruganyos ágra, és elkészítette az első íjat. A vadászok mostantól messziről is lőhetnek!"),
        ["bow.crafted"] = ("{0} crafted a bow.", "{0} íjat készített."),
        ["store.first"] = ("{0} stored food in {1} for others to eat.", "{0} ételt tett el itt: „{1}”, hogy mások is ehessenek."),
        ["gift.first"] = ("{0} gave the very first gift, to {1}.", "{0} adta a legelső ajándékot. A megajándékozott: {1}."),
        ["gift"] = ("{0} gave a gift to {1}.", "{0} ajándékot adott neki: {1}."),
        ["share.first"] = ("{0} shared food with a hungry {1}: the first act of charity.",
            "{0} megosztotta az ételét az éhes {1} nevű társával. Ez volt az első jótett."),
        ["share"] = ("{0} shared food with {1}.", "{0} megosztotta az ételét {1} nevű társával."),
        ["theft.first"] = ("{0} stole food from {1}. It is the first crime the elves have known.",
            "{0} ételt lopott {1} nevű társától. Ez volt az elfek első bűntette."),
        ["theft"] = ("{0} stole food from {1}.", "{0} ételt lopott {1} nevű társától."),
        ["knowledge.first"] = ("{0} told {1} where to find food with the word \"{2}\". Words now carry knowledge.",
            "{0} a „{2}” szóval elárulta {1} nevű társának, hol talál ételt. A szavak mostantól tudást hordoznak."),
        ["word.first"] = ("{0} spoke the very first word: \"{1}\" (meaning {2}).", "{0} kimondta a legelső szót: „{1}” (jelentése: {2})."),
        ["word.invented"] = ("{0} invented the word \"{1}\" ({2}).", "{0} kitalálta a „{1}” szót ({2})."),
        ["word.drift"] = ("{0} began pronouncing \"{1}\" as \"{2}\" ({3}).", "{0} a „{1}” szót már „{2}” alakban ejti ({3})."),
        ["player.cookies"] = ("A shower of cookies fell from the sky ({0}, {1}).", "Sütizápor hullott az égből ({0}, {1})."),
        ["player.magic"] = ("Christmas magic sparkled into the snow ({0}, {1}).", "Karácsonyi varázslat szikrázott a hóban ({0}, {1})."),
        ["player.gift"] = ("Wrapped gifts appeared out of nowhere ({0}, {1}).", "Becsomagolt ajándékok jelentek meg a semmiből ({0}, {1})."),
        ["player.tool"] = ("Shiny tools appeared in the snow ({0}, {1}).", "Fényes szerszámok jelentek meg a hóban ({0}, {1})."),
        ["build.start"] = ("{0} began building a new {1} and called it \"{2}\".", "{0} új {1} építésébe kezdett, és elnevezte: „{2}”."),
        ["build.first"] = ("The first {0} was completed: \"{1}\", built by {2} elves.", "Elkészült az első {0}: „{1}”. {2} elf építette."),
        ["build.done"] = ("The {0} \"{1}\" was completed.", "Elkészült egy újabb {0}: „{1}”."),
        ["birth.first"] = ("The first baby elf was born: {0}, child of {1} and {2}.", "Megszületett az első elfbaba: {0}, {1} és {2} gyermeke."),
        ["birth.firstFamily"] = ("The first baby elf was born: {0} of the {1} family, child of {2} and {3}.",
            "Megszületett az első elfbaba: {0} ({1} család), {2} és {3} gyermeke."),
        ["birth.generation"] = ("{0} was born, the first elf of generation {1}.", "Megszületett {0}, az első elf a(z) {1}. nemzedékből."),
        ["birth"] = ("{0} was born to {1} and {2}.", "Megszületett {0}, {1} és {2} gyermeke."),
        ["birth.family"] = ("{0} of the {1} family was born to {2} and {3}.", "Megszületett {0} ({1} család), {2} és {3} gyermeke."),
        ["death.first"] = ("{0} died of {1} at the age of {2} days. It is the first death the elves have witnessed.",
            "{0} meghalt ({1}), {2} napos korában. Ez volt az első halál, amit az elfek átéltek."),
        ["death"] = ("{0} died of {1} at the age of {2} days.", "{0} meghalt ({1}), {2} napos korában."),
        ["extinct"] = ("The last elf has died. The workshop falls silent.", "Meghalt az utolsó elf. A műhely elcsendesedik."),
        ["gathering.first"] = ("{0} elves gathered around {1} together for the first time.", "{0} elf először gyűlt össze közösen ennél a fánál: „{1}”."),
        ["grownup"] = ("{0} has grown up.", "{0} felnőtt."),
        ["adopted"] = ("{0} elves adopted the word \"{1}\" ({2}), first spoken by {3}.", "Már {0} elf használja a „{1}” szót ({2}). Először {3} mondta ki."),
        ["lexicon.replaced"] = ("\"{0}\" replaced \"{1}\" as the common word for {2}.", "Mostantól „{0}” a közös szó erre: {2} (a régi „{1}” helyett)."),
        ["lexicon.new"] = ("\"{0}\" became the common word for {1}, used by {2} elves.", "„{0}” lett a közös szó erre: {1}. {2} elf használja."),
        ["family.gone"] = ("The last of the {0} family is gone.", "Kihalt egy család: {0}."),
        ["family.formed"] = ("A family of {0} elves formed: the {1} family.", "Kialakult egy {0} fős család: {1}."),
        ["family.grown"] = ("The {0} family has grown to {1} elves.", "{0} család már {1} tagot számlál."),
        ["leader.first"] = ("The elves have begun to look up to {0}. A leader has emerged.", "Az elfek felnéznek valakire: {0}. Megjelent az első vezető."),
        ["leader"] = ("{0} is now the most admired elf in the village.", "{0} lett a falu legcsodáltabb elfje."),
        ["role.first"] = ("{0} became the village's first {1}.", "{0} a falu első szakembere lett: {1}."),
        ["role"] = ("{0} became a {1}.", "{0} új szerepet talált: {1}."),
        ["tradition.gone"] = ("The tradition of the {0} has been forgotten.", "Feledésbe merült egy hagyomány: {0}."),
        ["tradition.first"] = ("A tradition emerged: every day the elves now meet for the {0}.",
            "Hagyomány született: az elfek mostantól minden nap összegyűlnek ({0})."),
        ["tradition"] = ("A new tradition emerged: the {0}.", "Új hagyomány született: {0}."),
        ["population"] = ("The population reached {0} elves.", "A népesség elérte a {0} főt."),
        ["century"] = ("Day {0}: {1} elves live in the workshop, speaking {2} words.", "{0}. nap: {1} elf él a műhelyben, és {2} szót beszélnek."),
        ["farm.discovered"] = ("{0} realised that berries left on the ground grow into new bushes. Farming was invented!",
            "{0} rájött, hogy a földön hagyott bogyókból új bokor nő. Feltalálták a földművelést!"),
        ["farm.rediscovered"] = ("{0} also worked out that berries grow into bushes.", "{0} is rájött magától, hogy a bogyóból bokor nő."),
        ["farm.learned"] = ("{0} learned farming by watching {1}.", "{0} ellesett a földművelést tőle: {1}."),
        ["farm.inherited"] = ("{0} learned farming from the family.", "{0} a családjától tanulta meg a földművelést."),
        ["farm.spread"] = ("{0} elves now know how to farm.", "Már {0} elf ért a földműveléshez."),
        ["farm.firstHarvest"] = ("{0} harvested the first field planted on purpose.", "{0} learatta az első szándékosan ültetett bokrot."),
        ["player.reindeer"] = ("A small herd of reindeer wandered in ({0}, {1}).", "Néhány rénszarvas tévedt a vidékre ({0}, {1})."),
        ["player.wolf"] = ("A wolf appeared ({0}, {1}).", "Egy farkas bukkant fel ({0}, {1})."),
        ["tame.first"] = ("{0} tamed a reindeer by feeding it again and again, and named it \"{1}\".",
            "{0} megszelídített egy rénszarvast, mert újra és újra megetette. A neve: „{1}”."),
        ["tame"] = ("{0} tamed a reindeer: \"{1}\".", "{0} megszelídített egy rénszarvast: „{1}”."),
        ["wolf.attack"] = ("A wolf attacked {0}.", "Egy farkas megtámadta: {0}."),
        ["wolf.kill"] = ("A wolf brought down a reindeer.", "Egy farkas elejtett egy rénszarvast."),
        ["wolf.repelled.first"] = ("{0} elves stood together and drove a wolf away.", "{0} elf összefogott, és együtt elkergettek egy farkast."),
        ["wolf.repelled"] = ("{0} elves drove a wolf away.", "{0} elf elkergetett egy farkast."),
        ["wolf.starved"] = ("A wolf starved in the snow.", "Egy farkas éhen halt a hóban."),
        ["player.settings"] = ("The rules of the world changed ({0}).", "Megváltoztak a világ szabályai ({0})."),
        ["birth.twins"] = ("Twins were born: {0} and {1}, children of {2} and {3}.", "Ikrek születtek: {0} és {1}, {2} és {3} gyermekei."),
        ["reindeer.born"] = ("A reindeer calf was born.", "Rénszarvasborjú született."),
        ["migration"] = ("A group of {0} wandered into the land.", "Egy csapat {0} érkezett a vidékre."),
        ["player.lokatepe"] = ("Lokatepes appeared ({0}, {1}).", "Lokatepék bukkantak fel ({0}, {1})."),
        ["player.vezero"] = ("A herd of vezeros appeared ({0}, {1}).", "Egy vezerócsorda bukkant fel ({0}, {1})."),
        ["animal.seen"] = ("{0} saw a {1} for the first time.", "{0} először látott ilyen állatot: {1}."),
        ["hunt.discovered"] = ("{0} was so hungry that it grabbed a {1} frozen in fright, and ate its meat. Hunting was born!",
            "{0} annyira éhes volt, hogy megragadott egy ijedtében megdermedt állatot ({1}), és megette a húsát. Megszületett a vadászat!"),
        ["hunt.rediscovered"] = ("{0} also caught a {1} with bare hands.", "{0} is puszta kézzel fogott el egy állatot ({1})."),
        ["hunt.learned"] = ("{0} learned to hunt by watching {1}.", "{0} ellesett a vadászatot tőle: {1}."),
        ["hunt.inherited"] = ("{0} learned hunting from the family.", "{0} a családjától tanult meg vadászni."),
        ["hunt.spread"] = ("{0} elves now hunt.", "Már {0} elf vadászik."),
        ["hunt.group.first"] = ("{0} hunters surrounded a vezero together and brought it down.", "{0} vadász együtt körbevett és elejtett egy vezerót."),
        ["hunt.group"] = ("{0} hunters brought down a vezero.", "{0} vadász elejtett egy vezerót."),
        ["vezero.attack"] = ("A vezero gored {0}.", "Egy vezeró megsebezte: {0}."),
        ["stone.first"] = ("{0} broke the first stone from the rocks.", "{0} kifejtette az első követ a sziklából."),
        ["wall.first"] = ("A wall now rings the village: \"{0}\", raised by {1} elves.", "Fal öleli körbe a falut: „{0}”. {1} elf emelte."),
        ["shrine.first"] = ("The elves built a shrine, \"{0}\", a place to gather where gifts fall from the sky.",
            "Az elfek szentélyt emeltek: „{0}”. Itt gyűlnek össze, mert az égből ajándékok szoktak hullani."),
        ["castle.first"] = ("A castle rose: \"{0}\", built by {1} elves for their most admired elf.", "Vár emelkedett: „{0}”. {1} elf építette a legcsodáltabb elfjüknek."),
        ["sky.answered.first"] = ("{0} elves were gathered at the shrine \"{1}\" when gifts fell from the sky. They believe the sky answered them.",
            "{0} elf gyűlt össze a(z) „{1}” szentélynél, amikor ajándék hullott az égből. Úgy hiszik, az ég válaszolt nekik."),
        ["sky.answered"] = ("The sky answered {0} elves at \"{1}\" again.", "Az ég ismét válaszolt {0} elfnek itt: „{1}”."),
        ["village.first"] = ("The first village was born: \"{0}\", with {1} buildings.", "Megszületett az első falu: „{0}”, {1} épülettel."),
        ["village"] = ("A new village: \"{0}\" ({1} buildings).", "Új falu született: „{0}” ({1} épület)."),
        ["town"] = ("\"{0}\" has grown into a town ({1} buildings).", "„{0}” várossá nőtt ({1} épület)."),
        ["village.abandoned"] = ("\"{0}\" was abandoned.", "„{0}” elnéptelenedett.")
    };

    // Argument positions that hold elf names, so the UI can turn them into links.
    private static readonly Dictionary<string, int[]> ElfArguments = new()
    {
        ["ice.first"] = [0], ["ice"] = [0], ["discover.first"] = [0], ["discover"] = [0], ["bake.first"] = [0],
        ["tool.first"] = [0], ["bow.first"] = [0], ["bow.crafted"] = [0], ["store.first"] = [0], ["gift.first"] = [0, 1], ["gift"] = [0, 1],
        ["share.first"] = [0, 1], ["share"] = [0, 1], ["theft.first"] = [0, 1], ["theft"] = [0, 1],
        ["knowledge.first"] = [0, 1], ["word.first"] = [0], ["word.invented"] = [0], ["word.drift"] = [0],
        ["build.start"] = [0], ["birth.first"] = [0, 1, 2], ["birth.firstFamily"] = [0, 2, 3], ["birth.generation"] = [0],
        ["birth"] = [0, 1, 2], ["birth.twins"] = [0, 1, 2, 3], ["birth.family"] = [0, 2, 3], ["death.first"] = [0], ["death"] = [0], ["grownup"] = [0],
        ["adopted"] = [3], ["leader.first"] = [0], ["leader"] = [0], ["role.first"] = [0], ["role"] = [0],
        ["farm.discovered"] = [0], ["farm.rediscovered"] = [0], ["farm.learned"] = [0, 1], ["farm.inherited"] = [0], ["farm.firstHarvest"] = [0],
        ["tame.first"] = [0], ["tame"] = [0], ["wolf.attack"] = [0],
        ["animal.seen"] = [0], ["hunt.discovered"] = [0], ["hunt.rediscovered"] = [0], ["hunt.learned"] = [0, 1],
        ["hunt.inherited"] = [0], ["vezero.attack"] = [0], ["stone.first"] = [0]
    };

    public static bool IsElfArgument(string key, int index) =>
        ElfArguments.TryGetValue(key, out var indices) && indices.Contains(index);

    /// <summary>The raw template with {n} placeholders, for UIs that render arguments as links.</summary>
    public static string Template(string language, string key) =>
        Events.TryGetValue(key, out var template) ? (language == Hungarian ? template.Hu : template.En) : key;

    public static string Argument(string language, string argument) =>
        argument.StartsWith('§') ? Term(language, argument[1..]) : argument;

    private static readonly Dictionary<string, (string En, string Hu)> Terms = new()
    {
        ["c.Food"] = ("food", "étel"),
        ["c.Danger"] = ("danger", "veszély"),
        ["c.Friend"] = ("friend", "barát"),
        ["c.Gift"] = ("gift", "ajándék"),
        ["c.Home"] = ("home", "otthon"),
        ["c.Forest"] = ("forest", "erdő"),
        ["c.Energy"] = ("energy", "energia"),
        ["c.Tool"] = ("tool", "szerszám"),
        ["c.Animal"] = ("game", "vad"),
        ["b.House"] = ("house", "ház"),
        ["b.Wall"] = ("wall", "városfal"),
        ["b.Shrine"] = ("shrine", "szentély"),
        ["b.Castle"] = ("castle", "vár"),
        ["r.Mushroom"] = ("mushrooms", "gomba"),
        ["r.Nut"] = ("nuts", "dió"),
        ["r.Meat"] = ("meat", "hús"),
        ["r.Stone"] = ("stone", "kő"),
        ["a.Reindeer"] = ("reindeer", "rénszarvas"),
        ["a.Wolf"] = ("wolf", "farkas"),
        ["a.Lokatepe"] = ("lokatepe", "lokatepe"),
        ["a.Vezero"] = ("vezero", "vezeró"),
        ["pop.Low"] = ("scarce", "szűkös"),
        ["pop.Normal"] = ("normal", "átlagos"),
        ["pop.High"] = ("abundant", "bőséges"),
        ["pop.Custom"] = ("custom", "egyéni"),
        ["role.hunter"] = ("hunter", "vadász"),
        ["role.stonemason"] = ("stonemason", "kőfaragó"),
        ["cause.vezero"] = ("a vezero's horns", "vezerótámadás"),
        ["b.Storage"] = ("storage", "raktár"),
        ["b.Workshop"] = ("workshop", "műhely"),
        ["b.Bakery"] = ("bakery", "pékség"),
        ["b.ChristmasTree"] = ("Christmas tree", "karácsonyfa"),
        ["r.Cookie"] = ("cookies", "süti"),
        ["r.Berry"] = ("berries", "bogyó"),
        ["r.Magic"] = ("Christmas magic", "karácsonyi varázslat"),
        ["r.Wood"] = ("wood", "fa"),
        ["r.Gift"] = ("gifts", "ajándék"),
        ["r.Tool"] = ("tools", "szerszám"),
        ["role.woodcutter"] = ("woodcutter", "favágó"),
        ["role.builder"] = ("builder", "építő"),
        ["role.baker"] = ("baker", "pék"),
        ["role.toolmaker"] = ("toolmaker", "szerszámkészítő"),
        ["role.explorer"] = ("explorer", "felfedező"),
        ["role.storyteller"] = ("storyteller", "mesemondó"),
        ["role.farmer"] = ("farmer", "földműves"),
        ["cause.wolf"] = ("a wolf attack", "farkastámadás"),
        ["cause.starvation"] = ("starvation", "éhezés"),
        ["cause.exhaustion"] = ("exhaustion", "kimerültség"),
        ["cause.old age"] = ("old age", "öregség"),
        ["time.midnight"] = ("midnight", "éjféli"),
        ["time.dawn"] = ("dawn", "hajnali"),
        ["time.morning"] = ("morning", "reggeli"),
        ["time.midday"] = ("midday", "déli"),
        ["time.afternoon"] = ("afternoon", "délutáni"),
        ["time.evening"] = ("evening", "esti"),
        ["time.night"] = ("night", "éjszakai")
    };

    public static string Format(string language, string key, IReadOnlyList<string> args)
    {
        if (!Events.TryGetValue(key, out var template))
        {
            return key;
        }

        var text = language == Hungarian ? template.Hu : template.En;
        var translated = args.Select(a => a.StartsWith('§') ? Term(language, a[1..]) : a).ToArray<object>();
        return string.Format(text, translated);
    }

    public static string Term(string language, string key)
    {
        if (key.StartsWith("tr."))
        {
            return Tradition(language, key[3..]);
        }

        if (!Terms.TryGetValue(key, out var term))
        {
            return key;
        }

        return language == Hungarian ? term.Hu : term.En;
    }

    public static string Concept(string language, Shared.Concept concept) => Term(language, $"c.{concept}");

    public static string Building(string language, Shared.BuildingType type) => Term(language, $"b.{type}");

    public static string Role(string language, string role) => Term(language, $"role.{role}");

    public static string TimeOfDay(int hour) => hour switch
    {
        < 5 => "midnight",
        < 9 => "dawn",
        < 12 => "morning",
        < 15 => "midday",
        < 18 => "afternoon",
        < 21 => "evening",
        _ => "night"
    };

    public static string Tradition(string language, string timeOfDay) =>
        language == Hungarian
            ? $"{Term(language, $"time.{timeOfDay}")} összejövetel a karácsonyfánál"
            : $"{Term(language, $"time.{timeOfDay}")} gathering at the Christmas tree";

    public static string Describe(string language, Shared.WorldEvent entry) =>
        entry.Key is null ? entry.Message : Format(language, entry.Key, entry.Args ?? []);

    // Events that are not scripted outcomes but patterns arising from many small individual decisions.
    private static readonly Dictionary<string, (string En, string Hu)> Emergence = new()
    {
        ["lexicon.new"] = ("Nobody defined this word. One elf made it up and it spread through countless small conversations until most elves agreed on it.",
            "Ezt a szót senki nem programozta be. Egy elf találta ki, és rengeteg apró beszélgetésen át terjedt, míg a legtöbben el nem fogadták."),
        ["lexicon.replaced"] = ("Language drifts by itself: a competing word slowly won over the speakers, just like in human languages.",
            "A nyelv magától változik: egy versengő szó lassan meghódította a beszélőket, akárcsak az emberi nyelvekben."),
        ["adopted"] = ("A word is spreading from elf to elf. No rule tells them to agree.",
            "Egy szó elfről elfre terjed. Semmilyen szabály nem írja elő, hogy egyetértsenek."),
        ["tradition.first"] = ("Gatherings are not scheduled. Elves who enjoyed meeting at a certain hour came back at that hour, and the habit spread.",
            "Az összejövetelek nincsenek beütemezve. Akik jól érezték magukat egy adott órában, visszatértek, és a szokás terjedni kezdett."),
        ["tradition"] = ("Another shared habit formed from individual routines.",
            "Egyéni szokásokból újabb közös szokás alakult ki."),
        ["tradition.gone"] = ("A tradition fades when nobody keeps it alive.",
            "A hagyomány elhalványul, ha senki sem tartja életben."),
        ["leader.first"] = ("There is no leader role in the code. Many elves simply like this one, so its words are copied more often.",
            "A kódban nincs vezető szerep. Ezt az elfet egyszerűen sokan kedvelik, ezért a szavait is gyakrabban átveszik."),
        ["leader"] = ("Admiration shifted between elves on its own.",
            "A csodálat magától vándorolt át egyik elfről a másikra."),
        ["role.first"] = ("Elves are never assigned jobs. Practice made this elf better at one task, so it kept choosing it.",
            "Az elfek nem kapnak munkát. A gyakorlás ügyesebbé tette ebben, ezért egyre inkább ezt választja."),
        ["knowledge.first"] = ("Language became useful: a word passed real knowledge from one mind to another.",
            "A nyelv hasznossá vált: egy szó valódi tudást vitt át egyik elméből a másikba."),
        ["share.first"] = ("There is no 'share' rule. A generous elf who liked its hungry companion decided to give.",
            "Nincs „ossz meg” szabály. Egy nagylelkű elf, aki kedvelte éhes társát, maga döntött úgy, hogy ad."),
        ["theft.first"] = ("Hunger and a selfish personality met an elf carrying food.",
            "Az éhség és az önzés találkozott egy elffel, akinél étel volt."),
        ["gathering.first"] = ("Several elves independently decided to visit the tree at the same time.",
            "Több elf egymástól függetlenül döntött úgy, hogy ugyanakkor megy a fához."),
        ["family.formed"] = ("Families grow from friendships that became strong enough for children.",
            "A családok olyan barátságokból nőnek ki, amelyek elég erősek lettek a gyermekekhez."),
        ["family.grown"] = ("Families grow from friendships that became strong enough for children.",
            "A családok olyan barátságokból nőnek ki, amelyek elég erősek lettek a gyermekekhez."),
        ["gift.first"] = ("The elf chose to give away something it could have kept.",
            "Az elf maga döntött úgy, hogy odaadja, amit megtarthatott volna."),
        ["store.first"] = ("Nobody told them to save for later. A generous elf started a shared pantry.",
            "Senki sem mondta nekik, hogy tegyenek félre. Egy nagylelkű elf közös kamrát kezdett."),
        ["birth.generation"] = ("Each generation inherits mixed personalities and fragments of its parents' language.",
            "Minden nemzedék a szülők keveredő személyiségét és nyelvük töredékeit örökli."),
        ["farm.discovered"] = ("Farming is not programmed: an elf connected rotting berries with the new bush that grew in their place.",
            "A földművelés nincs beprogramozva: egy elf összekapcsolta az elrohadt bogyókat a helyükön kinőtt bokorral."),
        ["farm.firstHarvest"] = ("Planting has paid off for the first time, so others may start copying it.",
            "Az ültetés most hozott először termést, ezért mások is utánozni kezdhetik."),
        ["farm.spread"] = ("Nobody teaches a class: elves copy what they see their neighbours doing.",
            "Nincs tanítás: az elfek azt lesik el, amit a szomszédaikon látnak."),
        ["tame.first"] = ("No elf was told to tame animals. A generous elf kept sharing food with a reindeer until it trusted them.",
            "Egyetlen elfnek sem mondta senki, hogy szelídítsen. Egy nagylelkű elf addig osztotta meg az ételét egy rénszarvassal, míg az meg nem bízott benne."),
        ["wolf.repelled.first"] = ("There is no rule for defence. Brave elves stood their ground and those nearby joined them.",
            "Nincs védekezési szabály. A bátrak nem hátráltak meg, a közelben lévők pedig melléjük álltak."),
        ["hunt.discovered"] = ("Hunting is not programmed: a starving, brave elf happened to be right next to a frightened animal.",
            "A vadászat nincs beprogramozva: egy éhező, bátor elf épp egy megrémült állat mellett volt."),
        ["hunt.spread"] = ("Nobody teaches a class: elves copy what they see their neighbours doing.",
            "Nincs tanítás: az elfek azt lesik el, amit a szomszédaikon látnak."),
        ["hunt.group.first"] = ("Nobody organises a group hunt. Hunters simply prefer prey that others are already chasing, and three together are enough.",
            "Senki nem szervez közös vadászatot. A vadászok azt az állatot választják, amit már mások is üldöznek, és hárman már elegen vannak."),
        ["wall.first"] = ("The wall exists because elves remembered wolf attacks, not because a rule said so.",
            "A fal azért épült, mert az elfek emlékeztek a farkastámadásokra, nem azért, mert egy szabály előírta."),
        ["shrine.first"] = ("Elves who saw gifts fall from the sky again and again built a place to gather. You are the sky.",
            "Az elfek, akik újra és újra láttak ajándékot hullani az égből, gyülekezőhelyet építettek. Az ég te vagy."),
        ["castle.first"] = ("Admiration, a large village and a wall together led the leader to build a castle.",
            "A csodálat, a nagy falu és a fal együtt vezette el a vezetőt a vár építéséig."),
        ["sky.answered.first"] = ("The elves cannot know you exist. To them, a gift that arrives while they gather is an answer.",
            "Az elfek nem tudhatják, hogy létezel. Számukra az összejövetel közben érkező ajándék: válasz."),
        ["village.first"] = ("Nobody planned a village: houses, stores and trees simply ended up close together.",
            "Senki nem tervezett falut: a házak, raktárak és fák egyszerűen egymás közelében épültek fel."),
        ["town"] = ("The village kept growing until it became a town.", "A falu addig nőtt, amíg várossá nem vált.")
    };

    /// <summary>True for events that arose from the simulation's evolution rather than a scripted rule.</summary>
    public static bool IsEmergent(Shared.WorldEvent entry)
    {
        if (entry.Key is null || !Emergence.ContainsKey(entry.Key))
        {
            return false;
        }

        var args = entry.Args ?? [];
        return entry.Key switch
        {
            "adopted" => args.Length > 0 && int.TryParse(args[0], out var speakers) && speakers >= 10,
            "family.grown" => args.Length > 1 && int.TryParse(args[1], out var size) && size >= 8,
            "farm.spread" or "hunt.spread" => args.Length > 0 && int.TryParse(args[0], out var farmers) && farmers >= 3,
            _ => true
        };
    }

    public static string? Explain(string language, string? key) =>
        key is not null && Emergence.TryGetValue(key, out var text) ? (language == Hungarian ? text.Hu : text.En) : null;
}
