namespace ReRicochet;

internal static partial class Courses
{
    static ClassicDefinition[] ReadLayouts() =>
        FileSystem.Mounted.ReadJson<ClassicDefinition[]>( "classic/layouts.json" );
}
