namespace SantaWorkshop.Shared;

public enum TileType
{
    Snow,
    Forest,
    Ice,
    Workshop,
    Bakery,
    Storage,
    ChristmasTree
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
    Tool
}

public enum ResourceType
{
    Cookie,
    Berry,
    Magic,
    Wood,
    Gift,
    Tool
}

public enum BuildingType
{
    Storage,
    Workshop,
    Bakery,
    ChristmasTree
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
    FollowParent
}

public enum Activity
{
    Exploring,
    Chopping,
    Building,
    Baking,
    Crafting,
    Socializing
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
