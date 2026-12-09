namespace SantaWorkshop.Shared;

// New values are only ever appended so that older saves keep their meaning.

public enum TileType
{
    Snow,
    Forest,
    Ice,
    Workshop,
    Bakery,
    Storage,
    ChristmasTree,
    Water,
    Rock,
    Wall,
    House,
    Shrine,
    Castle
}

public enum Concept
{
    Food,
    Danger,
    Friend,
    Gift,
    Home,
    Forest,
    Energy,
    Tool,
    Animal
}

public enum ResourceType
{
    Cookie,
    Berry,
    Magic,
    Wood,
    Gift,
    Tool,
    Mushroom,
    Nut,
    Meat,
    Stone
}

public enum BuildingType
{
    Storage,
    Workshop,
    Bakery,
    ChristmasTree,
    House,
    Wall,
    Shrine,
    Castle
}

public enum ElfAction
{
    Idle,
    Explore,
    SeekFood,
    Rest,
    Socialize,
    Gathering,
    GatherWood,
    Build,
    Bake,
    Craft,
    Deposit,
    Collect,
    GiveGift,
    FollowParent,
    Farm,
    TendAnimal,
    Flee,
    Defend,
    Hunt,
    Mine
}

public enum Activity
{
    Exploring,
    Chopping,
    Building,
    Baking,
    Crafting,
    Socializing,
    Farming,
    Hunting,
    Mining
}

public enum AnimalKind
{
    Reindeer,
    Wolf,
    Lokatepe,
    Vezero
}

public enum PopulationLevel
{
    Low,
    Normal,
    High,
    Custom
}

public enum SettlementKind
{
    Village,
    Town
}

public enum EventCategory
{
    World,
    Language,
    Birth,
    Death,
    Building,
    Society,
    Discovery,
    Danger,
    Player
}

public enum EventImportance
{
    Minor,
    Normal,
    Major
}

public static class FoodInfo
{
    public static readonly ResourceType[] Types =
        [ResourceType.Cookie, ResourceType.Meat, ResourceType.Berry, ResourceType.Mushroom, ResourceType.Nut];

    public static bool IsFood(ResourceType type) => Nutrition(type) > 0;

    public static double Nutrition(ResourceType type) => type switch
    {
        ResourceType.Cookie => 0.6,
        ResourceType.Meat => 0.7,
        ResourceType.Berry => 0.35,
        ResourceType.Mushroom => 0.3,
        ResourceType.Nut => 0.3,
        _ => 0
    };

    /// <summary>Days before a pile of this food spoils; nuts and cookies keep.</summary>
    public static int? ShelfLife(ResourceType type) => type switch
    {
        ResourceType.Berry => 12,
        ResourceType.Mushroom => 8,
        ResourceType.Meat => 6,
        _ => null
    };

    public static bool IsPlantFood(ResourceType type) =>
        type is ResourceType.Berry or ResourceType.Mushroom or ResourceType.Nut;
}
