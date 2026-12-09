using System.Text;
using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

public sealed partial class SimulationEngine
{
    private void Communicate(Elf elf)
    {
        if (elf.IsToddler || World.Tick - elf.LastSpokeTick < 3)
        {
            return;
        }

        var chatting = (elf.Action is ElfAction.Socialize or ElfAction.Gathering && elf.ActionProgress > 0)
                       || elf.Action == ElfAction.GiveGift;
        var probability = chatting ? 0.4 : 0.03 + 0.07 * elf.Personality.Sociability;
        if (!Chance(probability))
        {
            return;
        }

        var listener = ChooseListener(elf);
        if (listener is null)
        {
            return;
        }

        var (concept, place) = ChooseTopic(elf, listener);
        var understood = Speak(elf, listener, concept, place);

        // A hungry elf asking about food gets an answer from a listener who knows where to find some.
        if (concept == Concept.Food && place is null && understood)
        {
            var known = listener.KnownPlaces.Where(p => p.Concept == Concept.Food).MinBy(p => Distance(elf.X, elf.Y, p.X, p.Y));
            if (known is not null)
            {
                Speak(listener, elf, Concept.Food, known);
            }
        }
    }

    private Elf? ChooseListener(Elf elf)
    {
        if (elf.TargetId is { } id && elf.Action is ElfAction.Socialize or ElfAction.GiveGift)
        {
            var target = World.FindElf(id);
            if (target is not null && Distance(elf, target) <= 2)
            {
                return target;
            }
        }

        Elf? chosen = null;
        var seen = 0;
        foreach (var other in World.Elves)
        {
            if (other != elf && Distance(elf, other) <= 3 && _rng.Next(++seen) == 0)
            {
                chosen = other;
            }
        }

        return chosen;
    }

    private (Concept Concept, KnownPlace? Place) ChooseTopic(Elf elf, Elf listener)
    {
        var recentDanger = elf.KnownPlaces.FirstOrDefault(p => p.Concept == Concept.Danger && World.Day - p.Day <= 4);
        if (recentDanger is not null && Chance(0.5))
        {
            return (Concept.Danger, recentDanger);
        }

        if (elf.Hunger > 0.6 && !elf.KnownPlaces.Any(p => p.Concept == Concept.Food))
        {
            return (Concept.Food, null);
        }

        if (listener.Hunger > 0.5)
        {
            var food = elf.KnownPlaces.Where(p => p.Concept == Concept.Food).MinBy(p => Distance(listener.X, listener.Y, p.X, p.Y));
            if (food is not null)
            {
                return (Concept.Food, food);
            }
        }

        if (elf.Count(ResourceType.Gift) > 0 || (elf.Action == ElfAction.GiveGift && elf.TargetId == listener.Id))
        {
            return (Concept.Gift, null);
        }

        if (elf.Relationships.Get(listener.Id) > RelationshipGraph.FriendThreshold && Chance(0.3))
        {
            return (Concept.Friend, null);
        }

        if (listener.Energy < 0.4)
        {
            var energy = elf.KnownPlaces.FirstOrDefault(p => p.Concept == Concept.Energy);
            if (energy is not null)
            {
                return (Concept.Energy, energy);
            }
        }

        if (elf.KnownPlaces.Count > 0 && Chance(0.75))
        {
            var place = elf.KnownPlaces[_rng.Next(elf.KnownPlaces.Count)];
            return (place.Concept, place);
        }

        if (elf.HasTool && Chance(0.3))
        {
            return (Concept.Tool, null);
        }

        return ((Concept)_rng.Next(Enum.GetValues<Concept>().Length), null);
    }

    /// <summary>
    /// One round of the naming game. Returns true if the listener understood the intended concept.
    /// Understood places are passed on, which gives language real survival value.
    /// </summary>
    private bool Speak(Elf speaker, Elf listener, Concept concept, KnownPlace? place)
    {
        speaker.LastSpokeTick = World.Tick;
        var association = speaker.Vocabulary.BestWordFor(concept);
        string word;
        if (association is null || (association.Confidence < 0.12 && Chance(0.08 * speaker.Personality.Curiosity)))
        {
            word = InventWord(speaker, concept, derivedFrom: null);
            speaker.Vocabulary.Strengthen(word, concept, 0.3);
        }
        else
        {
            word = association.Word;
            if (Chance(0.01 * (1.2 - speaker.Personality.Intelligence)))
            {
                var drifted = Mutate(word);
                if (drifted != word)
                {
                    RegisterWord(drifted, concept, speaker, derivedFrom: word);
                    speaker.Vocabulary.Strengthen(drifted, concept, association.Confidence * 0.6);
                    word = drifted;
                }
            }
        }

        speaker.Utterance = word;
        speaker.UtteranceTick = World.Tick;
        speaker.UtteranceTo = listener.Id;
        var invented = association is null || association.Word != word;
        var origin = FindOrigin(word, concept);
        if (origin is not null)
        {
            origin.LastSpokenDay = World.Day;
        }

        var interpretation = listener.Vocabulary.Interpret(word);
        var understood = interpretation is not null && interpretation.Concept == concept;
        if (understood)
        {
            speaker.Vocabulary.Strengthen(word, concept, 0.08);
            speaker.Vocabulary.Inhibit(word, concept, 0.03);
            listener.Vocabulary.Strengthen(word, concept, 0.1);
            listener.Vocabulary.Inhibit(word, concept, 0.05);
            speaker.Relationships.Adjust(listener.Id, 1);
            listener.Relationships.Adjust(speaker.Id, 1);

            if (place is not null && LearnPlace(listener, place.Concept, place.X, place.Y, heard: true) && place.Concept == Concept.Food
                && Milestone("first-shared-knowledge"))
            {
                Log(EventCategory.Language, EventImportance.Major, "knowledge.first", speaker.Name, listener.Name, word);
            }
        }
        else
        {
            // The listener infers meaning from shared context: pointing, gestures, what is in view.
            var prestige = InfluenceOf(speaker.Id) / 100.0;
            var affection = Math.Max(0, listener.Relationships.Get(speaker.Id)) / 100.0;
            var isParent = listener.ParentA == speaker.Id || listener.ParentB == speaker.Id;
            var learnChance = 0.25 + 0.4 * listener.Personality.Intelligence + 0.3 * prestige + 0.15 * affection + (isParent ? 0.3 : 0);
            if (Chance(learnChance))
            {
                listener.Vocabulary.Strengthen(word, concept, 0.12 + 0.1 * prestige + (isParent ? 0.1 : 0));
            }

            if (association is not null)
            {
                association.Confidence = Math.Max(0, association.Confidence - 0.02);
            }
        }

        RecordConversation(new Conversation(World.Tick, speaker.Id, speaker.Name, listener.Id, listener.Name, word, concept,
            understood, understood && place is not null, invented));
        return understood;
    }

    public const int MaxConversations = 400;

    private readonly List<Conversation> _conversations = [];

    /// <summary>The most recent utterances, oldest first. Kept in memory only.</summary>
    public IReadOnlyList<Conversation> Conversations => _conversations;

    private void RecordConversation(Conversation conversation)
    {
        _conversations.Add(conversation);
        if (_conversations.Count > MaxConversations)
        {
            _conversations.RemoveRange(0, _conversations.Count - MaxConversations);
        }
    }

    private string InventWord(Elf inventor, Concept concept, string? derivedFrom)
    {
        string word;
        var attempts = 0;
        do
        {
            var builder = new StringBuilder();
            var syllables = 2 + (Chance(0.35) ? 1 : 0);
            for (var i = 0; i < syllables; i++)
            {
                builder.Append(SimConstants.Syllables[_rng.Next(SimConstants.Syllables.Length)]);
            }

            word = builder.ToString();
        }
        while (++attempts < 8 && World.WordOrigins.Any(o => o.Word == word));

        RegisterWord(word, concept, inventor, derivedFrom);
        return word;
    }

    private void RegisterWord(string word, Concept concept, Elf inventor, string? derivedFrom)
    {
        if (FindOrigin(word, concept) is not null)
        {
            return;
        }

        World.WordOrigins.Add(new WordOrigin
        {
            Word = word,
            Concept = concept,
            InventorId = inventor.Id,
            InventorName = inventor.Name,
            Day = World.Day,
            DerivedFrom = derivedFrom,
            LastSpokenDay = World.Day
        });

        var meaning = $"§c.{concept}";
        var first = Milestone("first-word");
        if (first)
        {
            Log(EventCategory.Language, EventImportance.Major, "word.first", inventor.Name, word, meaning);
        }
        else if (derivedFrom is null)
        {
            Log(EventCategory.Language, EventImportance.Minor, "word.invented", inventor.Name, word, meaning);
        }
        else
        {
            Log(EventCategory.Language, EventImportance.Minor, "word.drift", inventor.Name, derivedFrom, word, meaning);
        }
    }

    private WordOrigin? FindOrigin(string word, Concept concept)
    {
        foreach (var origin in World.WordOrigins)
        {
            if (origin.Word == word && origin.Concept == concept)
            {
                return origin;
            }
        }

        return null;
    }

    private string Mutate(string word)
    {
        var syllables = Enumerable.Range(0, word.Length / 2).Select(i => word.Substring(i * 2, 2)).ToList();
        var operation = _rng.Next(3);
        if (operation == 0 && syllables.Count > 0)
        {
            syllables[_rng.Next(syllables.Count)] = SimConstants.Syllables[_rng.Next(SimConstants.Syllables.Length)];
        }
        else if (operation == 1 && syllables.Count >= 3)
        {
            syllables.RemoveAt(_rng.Next(syllables.Count));
        }
        else if (syllables.Count <= 3)
        {
            syllables.Insert(_rng.Next(syllables.Count + 1), SimConstants.Syllables[_rng.Next(SimConstants.Syllables.Length)]);
        }

        return string.Concat(syllables);
    }
}
