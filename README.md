# 🎅 Santa's Workshop / Télapó műhelye

A browser-based artificial-life simulation inspired by *Black Mirror: Plaything*, *Creatures* and Conway's Game of Life.
A small group of autonomous Christmas elves is left alone in a persistent world. Nobody controls them: they explore,
remember, make friends, invent their own language, build a village, raise children and develop traditions.
You only shape the environment.

The interface is in **Hungarian by default**. Use the **🇬🇧 EN / 🇭🇺 HU** button to switch languages.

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
| Release reindeer 🦌 or a wolf 🐺 | Teach them farming or taming |
| Pause, or run at 1× / 5× / 20× / 60× (starts at 1×, where 1 tick = 1 second = 1 in-world hour) | Assign tasks |
| Zoom gradually (mouse wheel or ＋/－, up to 6×), drag to pan, follow a selected elf 🎯 | Direct conversations |
| Click an elf to see its needs, personality, vocabulary, relationships, memories and conversations | Force relationships |

Elf names in the chronicle, in pop-ups and in the dialogue log are links: clicking one selects the elf and the map
jumps to it and follows it.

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

Balance was tuned with long headless runs. Populations stabilise at different levels per world (roughly 15–60 elves,
limited by food), and every seed tells a different story.
