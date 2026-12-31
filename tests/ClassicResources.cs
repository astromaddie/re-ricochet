namespace ReRicochet;

internal static partial class Courses
{
    static ClassicDefinition[] ReadLayouts( [System.Runtime.CompilerServices.CallerFilePath] string file = "" )
    {
        var root = Directory.GetParent( file ).Parent.Parent.FullName;
        return System.Text.Json.JsonSerializer.Deserialize<ClassicDefinition[]>(
            File.ReadAllBytes( Path.Combine( root, "Assets", "classic", "layouts.json" ) ) );
    }
}
