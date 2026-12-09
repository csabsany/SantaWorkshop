namespace SantaWorkshop.Shared;

public class WordAssociation
{
    public string Word { get; set; } = "";

    public Concept Concept { get; set; }

    public double Confidence { get; set; }
}

/// <summary>An elf's personal lexicon: word/concept pairs with confidence weights.</summary>
public class Vocabulary
{
    public const int MaxWords = 40;
    public const double ForgetThreshold = 0.03;
    public const double FluentThreshold = 0.3;

    public List<WordAssociation> Words { get; set; } = [];

    public WordAssociation? BestWordFor(Concept concept)
    {
        WordAssociation? best = null;
        foreach (var association in Words)
        {
            if (association.Concept == concept && (best is null || association.Confidence > best.Confidence))
            {
                best = association;
            }
        }

        return best;
    }

    /// <summary>Returns the concept this elf most strongly associates with the given word.</summary>
    public WordAssociation? Interpret(string word)
    {
        WordAssociation? best = null;
        foreach (var association in Words)
        {
            if (association.Word == word && (best is null || association.Confidence > best.Confidence))
            {
                best = association;
            }
        }

        return best;
    }

    public WordAssociation? Find(string word, Concept concept) =>
        Words.FirstOrDefault(w => w.Word == word && w.Concept == concept);

    public WordAssociation Strengthen(string word, Concept concept, double amount)
    {
        var association = Find(word, concept);
        if (association is null)
        {
            association = new WordAssociation { Word = word, Concept = concept, Confidence = 0 };
            Words.Add(association);
        }

        association.Confidence = Math.Clamp(association.Confidence + amount, 0, 1);
        return association;
    }

    /// <summary>Lateral inhibition: weakens competing words for a concept and competing meanings of a word.</summary>
    public void Inhibit(string word, Concept concept, double amount)
    {
        foreach (var association in Words)
        {
            var competingWord = association.Concept == concept && association.Word != word;
            var competingMeaning = association.Word == word && association.Concept != concept;
            if (competingWord || competingMeaning)
            {
                association.Confidence = Math.Max(0, association.Confidence - amount);
            }
        }
    }

    public void Prune()
    {
        Words.RemoveAll(w => w.Confidence < ForgetThreshold);
        if (Words.Count > MaxWords)
        {
            Words = Words.OrderByDescending(w => w.Confidence).Take(MaxWords).ToList();
        }
    }

    public int FluentCount => Words.Count(w => w.Confidence >= FluentThreshold);
}
