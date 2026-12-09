using System.Text.Json;
using System.Text.Json.Serialization;
using SantaWorkshop.Shared;

namespace SantaWorkshop.Simulation;

[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(WorldState))]
internal partial class SaveJsonContext : JsonSerializerContext;

/// <summary>Serializes the whole world. Uses source generation so it survives Blazor trimming.</summary>
public static class SaveSerializer
{
    public static string Serialize(WorldState world) => JsonSerializer.Serialize(world, SaveJsonContext.Default.WorldState);

    public static WorldState? Deserialize(string json)
    {
        try
        {
            var world = JsonSerializer.Deserialize(json, SaveJsonContext.Default.WorldState);
            if (world is null || world.Tiles.Length != world.Width * world.Height)
            {
                return null;
            }

            return world;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
