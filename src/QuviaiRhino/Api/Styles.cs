using System.Collections.Generic;

namespace Quviai.Rhino.Api
{
    /// <summary>Render options offered by the QUVIAI web app (display name → API value).</summary>
    public static class Styles
    {
        public sealed record Option(string Label, string Value);

        public static readonly IReadOnlyList<Option> Architectural = new[]
        {
            new Option("No Style", "no style"),
            new Option("Art Deco", "Art Deco Architecture"),
            new Option("Art Nouveau", "Art Nouveau Architecture"),
            new Option("Baroque", "Baroque Architecture"),
            new Option("Bauhaus", "Bauhaus Architecture"),
            new Option("Chinese", "Chinese Architecture"),
            new Option("Classical", "Classical Architecture"),
            new Option("Colonial", "Colonial Architecture"),
            new Option("Deconstructivist", "Deconstructivist Architecture"),
            new Option("Expressionist", "Expressionist Architecture"),
            new Option("Futurist", "Futurist Architecture"),
            new Option("Gothic Revival", "Gothic Revival Architecture"),
            new Option("Industrial", "Industrial Architecture"),
            new Option("Islamic", "Islamic Architecture"),
            new Option("Japanese", "Japanese Architecture"),
            new Option("Landscape", "Landscape Architecture"),
            new Option("Line Art", "sai-line art_Uncategorized"),
            new Option("Mannerist", "Mannerist Architecture"),
            new Option("Metabolist", "Metabolist Architecture"),
            new Option("Modern", "Modern Architecture"),
            new Option("Modernist", "Modernist Architecture"),
            new Option("Neoclassical", "Neoclassical Architecture"),
            new Option("Neo-Gothic", "Neo-Gothic Architecture"),
            new Option("Postmodern", "Postmodern Architecture"),
            new Option("Remodernism", "Remodernism_Architecture"),
            new Option("Rococo", "Rococo Architecture"),
            new Option("Romanesque", "Romanesque Architecture"),
            new Option("Scandinavian", "Scandinavian Design"),
            new Option("Sustainable", "Sustainable Architecture"),
            new Option("Victorian", "Victorian Architecture"),
        };

        public static readonly IReadOnlyList<Option> General = new[]
        {
            new Option("No Style", "no style"),
            new Option("3D Animation", "3D Animation"),
            new Option("Action Films", "Action Films"),
            new Option("Aerial Photography", "Aerial Photography"),
            new Option("African Mask Art", "African Mask Art"),
            new Option("Analytical Cubism", "Analytical Cubism"),
            new Option("Animation", "Animation"),
            new Option("Art for Mobile Apps", "Art for Mobile Apps"),
            new Option("Assemblage Art", "Assemblage Art"),
            new Option("Automotive Design", "Automotive Design"),
            new Option("Caricature", "Caricature"),
            new Option("Ceramics", "Ceramics"),
            new Option("Cinematic", "sai-cinematic_Uncategorized"),
            new Option("Aardman", "Aardman_Uncategorized"),
            new Option("Animated Corpse", "Animated Corpse_Animation"),
            new Option("Cosplay Design", "Cosplay Design"),
            new Option("Cubism", "Cubism"),
            new Option("Cyberpunk", "Cyberpunk"),
            new Option("Digital Animation", "Digital Animation"),
            new Option("Artware Variant", "Artware Variant_Sci-Fi_Graffiti_Digital Media"),
            new Option("East African Art", "East African Art"),
            new Option("Engraving", "Engraving"),
            new Option("Expressionist", "Expressionist painting"),
            new Option("Fantasy", "Fantasy"),
            new Option("Art for Fashion", "Art for Fashion Industry"),
            new Option("Food Photography", "Food Photography"),
            new Option("Futuristic Sci-Fi", "futuristic-futuristic_Sci-Fi"),
            new Option("Addams Family", "Addams Family_Portraiture_Horror"),
            new Option("Gothic", "misc-gothic_Gothic"),
            new Option("Albrecht Dürer", "Albrecht Durer"),
            new Option("Ice Sculpture", "Ice Sculpture"),
            new Option("Light Art", "Light Art"),
            new Option("Line Art", "sai-line art_Uncategorized"),
            new Option("Art with Metalwork", "Art with Metalwork"),
            new Option("B&W Photography", "Black and White Photography"),
            new Option("Mosaic", "Mosaic"),
            new Option("Motion Design", "Motion Design"),
            new Option("Night Photography", "Night Photography"),
            new Option("Oil Painting", "Oil Painting"),
            new Option("Origami", "sai-origami_Uncategorized"),
            new Option("Photographic", "sai-photographic_Photography"),
            new Option("Pixel Art", "Pixel Art"),
            new Option("Pop Art", "Pop art style"),
            new Option("Robotics Art", "Robotics Art"),
            new Option("Sculpture", "Sculpture"),
            new Option("Steampunk", "Steampunk"),
            new Option("Street Art", "Street Art"),
            new Option("Tattoo Art", "American Traditional_Retro_Tattoo Art"),
            new Option("Bloodthirsty Vampire", "Bloodthirsty Vampire_Horror"),
        };

        public static readonly IReadOnlyList<Option> RenderTypes = new[]
        {
            new Option("Exterior", "exterior"),
            new Option("Interior", "interior"),
            new Option("Site", "site"),
        };

        public static readonly IReadOnlyList<Option> DayTimes = new[]
        {
            new Option("Day", "day"),
            new Option("Night", "night"),
        };

        public static readonly IReadOnlyList<Option> Weathers = new[]
        {
            new Option("Sunny", "sunny"),
            new Option("Cloudy", "cloudy"),
            new Option("Rainy", "rainy"),
            new Option("Snowy", "snowy"),
            new Option("Windy", "windy"),
            new Option("Foggy", "foggy"),
        };
    }
}
