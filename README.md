# 🎅 Santa's Workshop / Télapó műhelye

A browser-based artificial-life simulation inspired by *Black Mirror: Plaything*, *Creatures* and Conway's Game of Life.
A small group of autonomous Christmas elves is left alone in a persistent world. Nobody controls them: they explore,
remember, make friends, invent their own language, build a village, raise children and develop traditions.
You only shape the environment.

The interface is in **Hungarian by default**. Use the **🇬🇧 EN / 🇭🇺 HU** button to switch languages.

## Play it in your browser

**https://csabsany.github.io/SantaWorkshop/** — no installation needed; every push to `main` is deployed
automatically by [deploy-pages.yml](.github/workflows/deploy-pages.yml). The world autosaves to your browser's
LocalStorage, so each visitor gets their own world.

## Running

Requires the .NET 9 SDK.

```powershell
dotnet run --project src/SantaWorkshop.Web
```

Open the printed URL (for example `http://localhost:5xxx`). The world autosaves to browser LocalStorage every 30 seconds
and is restored on the next visit.

```powershell
dotnet test   # simulation tests: long runs, language emergence, save/load, localization
```

## What you can do

| You can | You cannot |
| --- | --- |
| Drop cookies 🍪, add Christmas magic ✨, spawn gifts 🎁 and tools 🔧 (pick a tool, then click the map) | Move elves |
| Release reindeer 🦌, lokatepes 🐇, a vezero herd 🦬 or a wolf 🐺 | Teach them farming, hunting or taming |
| Turn the elves' voices on or off (🔊, off by default) | Tell them what to build |
| Pause, or run at 1× / 5× / 20× / 60× (starts at 1×, where 1 tick = 1 second = 1 in-world hour) | Assign tasks |
| Zoom gradually (mouse wheel or ＋/－, up to 6×), drag to pan, follow a selected elf 🎯 | Direct conversations |
| Click an elf to see its needs, personality, vocabulary, relationships, memories and conversations | Force relationships |

Elf names in the chronicle, in pop-ups and in the dialogue log are links: clicking one selects the elf and the map
jumps to it and follows it.

### Settings (⚙)

The **Settings** page (toolbar) adjusts the rules of the world while it runs; changes are saved with the world and
noted in the chronicle. Presets **scarce / normal / abundant** set everything at once, and sliders fine-tune:

* **Children:** pause between children (default 20 days), required affection (+35), chance of twins (8%), fertility.
* **Food:** amount of wild food, harvest of planted fields, days for a bush to ripen.
* **Life:** age of adulthood (28 days), lifespan (420–700 days), population limit (300).
* **New world:** map size (default 150×150) and number of starting elves (20). These apply when a new world is
  started, either with the **New world** button or **Start a new world with these** on the settings page.

**Pop-ups (🔔):** when something happens that was *not* scripted but emerged from the elves' behaviour (a word becoming
common, a tradition, a leader, the first specialist, the first act of charity or crime, a large family…), a pop-up
explains why it arose on its own. Such events are marked with ✨ in the chronicle as well.

**Dialogues (💬):** every utterance is recorded: who said which word to whom, what the speaker meant, and whether the
listener understood. On the map, speech bubbles and dashed lines show conversations as they happen.

## Solution structure

```text
SantaWorkshop.sln
src/SantaWorkshop.Shared        Domain models (Elf, Personality, MemorySystem, Vocabulary, RelationshipGraph, WorldState …)
src/SantaWorkshop.Simulation    Simulation engine, world generator, save serializer, localized event texts
src/SantaWorkshop.Web           Blazor WebAssembly UI + HTML5 canvas renderer (wwwroot/js/workshop.js)
tests/SantaWorkshop.Simulation.Tests
```

`SantaWorkshop.Shared` is a regular class library rather than a `.shproj` Shared Project. It is referenced by both
the engine and the Blazor app, and it works with the `dotnet` CLI and with Blazor trimming.

## How the simulation works

Each tick runs, for every elf: `UpdateNeeds → ProcessMemories → MakeDecision → Move → Interact → Communicate`,
followed by `CreateEvents` (world-level analysis that writes the chronicle).

* **Needs:** hunger, energy, happiness and health. Elves starve or die of old age, and they sleep mostly at night.
* **Decisions:** utility scores combine needs, personality, learned habits and skills, plus a little noise. Nothing is
  assigned.
* **Memory:** a bounded store in which emotional memories outlive neutral ones. Mood follows recent memories. Elves
  remember places (food, forest, danger, home…) and forget stale ones.
* **Relationships:** opinions from -100 to +100, shaped by personality similarity, chats, gifts, shared food, theft and
  grief.
* **Language:** a *naming game*. With no word for a concept, an elf invents one from the syllables
  `ba bo ka ki la mi ra zu`. Listeners guess meanings from context, successful communication strengthens a word and
  weakens its competitors, admired elves and parents are imitated more, and mispronunciations make words drift. A word
  also carries knowledge (for example where food is), so language has real survival value.
* **Inheritance:** children blend their parents' personalities with mutation and inherit fragments of their vocabulary
  and hat colour, so lineages are visible on the map.
* **Society:** buildings (storage, workshop, bakery, Christmas tree) are proposed and built cooperatively. Families,
  leaders (most admired elf), specialists (skills improve with practice) and traditions (gathering habits that lock
  onto an hour of the day) are detected rather than scripted.
* **Farming (discovered, not taught):** berries eaten or left to rot near a settlement sometimes sprout into wild bushes.
  An elf harvesting one may realise the connection and start planting berries on purpose next to the village.
  Neighbours who watch may copy it, and children may learn it from farming parents. Farmers improve with practice, and
  planted fields raise the population the land can feed.
* **Animals:**
  * **Reindeer** wander and breed. An elf who keeps feeding the same reindeer can tame it; a tamed reindeer follows
    its elf and doubles the wood it chops.
  * **Wolves** hunt reindeer and elves. Elves remember the danger and flee, but when brave elves are not alone they
    stand together, and a group can drive a wolf away. Hungry wolves starve; well-fed ones only die of old age, and
    wolves never breed.
  * **Lokatepe** (invented creature): small, quick, breeds fast in forests and bolts from anything nearby.
  * **Vezero** (invented creature): a big shaggy herd beast. It fights back and can only be brought down by three or
    more hunters together.
* **Hunting (discovered, not taught):** a starving, brave elf next to a frightened animal may grab it. Others learn by
  watching a hunt. Hunters prefer prey that others are already chasing, which is how group hunts form.
* **Terrain:** rivers and lakes of open water, plus rocky mountains, block both elves and animals; frozen fords and ice
  can be crossed. Elves use A* pathfinding around obstacles, while animals only sidestep. Rocks provide stone.
* **Food:** berries, mushrooms and nuts grow in forests, meat comes from hunting, and cookies come from bakeries. Each
  food has its own nutrition and shelf life (nuts never spoil), and a varied diet makes elves happier.
* **Buildings answer needs the elves themselves perceive:**
  * a **house** for a family without one;
  * a **wall** after wolf attacks (wolves cannot cross it);
  * a **shrine** after seeing gifts fall from the sky — gifts dropped near a shrine during a gathering feel like an
    answer;
  * a **castle** built by the most admired elf of a big, walled village.

  Clusters of buildings with houses are recognised as **villages** and later **towns**, named with the elves' own
  word for home.
* **Visible activity:** every elf shows an icon for what it is doing and the item it carries. Zoomed in, the activity
  is also written out.
* **Voices:** speech synthesis pronounces the words elves say (selected elf, or visible elves when zoomed in), each
  with its own pitch.

Balance was tuned with long headless runs. Populations stabilise at different levels per world (roughly 15–60 elves,
limited by food), and every seed tells a different story.
