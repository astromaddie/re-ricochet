using ReRicochet;
using System.Runtime.CompilerServices;
using System.Text.Json;

static partial class SimulationChecks
{
    static string ProjectRoot( [CallerFilePath] string file = "" ) =>
        Directory.GetParent( file ).Parent.FullName;

    // Scene serialization and the explicit resource list must stay in step
    // with the names resolved dynamically by the game.
    static void SceneCatalog()
    {
        var root = ProjectRoot();
        string Asset( string path ) => Path.Combine( root, "Assets", path );
        using var project = JsonDocument.Parse( File.ReadAllText( Path.Combine( root, "re-ricochet.sbproj" ) ) );
        Check( project.RootElement.GetProperty( "Title" ).GetString() == "Re:Ricochet" );
        Check( project.RootElement.GetProperty( "Ident" ).GetString() == "re-ricochet" );
        Check( File.Exists( Path.Combine( root, "presentation", "description.md" ) ) );
        var metadata = project.RootElement.GetProperty( "Metadata" );
        var modes = metadata.GetProperty( "ControlModes" );
        Check( modes.GetProperty( "Keyboard" ).GetBoolean() );
        Check( modes.GetProperty( "VR" ).GetBoolean() );
        Check( !modes.GetProperty( "Gamepad" ).GetBoolean() );
        var paths = project.RootElement.GetProperty( "Resources" ).GetString()
            .Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ).ToHashSet();
        var startup = metadata.GetProperty( "StartupScene" ).GetString();
        int rate = metadata.GetProperty( "TickRate" ).GetInt32();
        Check( startup == "scenes/circuit.scene" && paths.Contains( startup ) && rate * Arena.Step == 1 );
        // s&box reads the simulation clock from the project's physics settings.
        // SceneProperties.FixedUpdateFrequency is a legacy field.
        using var config = JsonDocument.Parse( File.ReadAllText( Path.Combine( root, "ProjectSettings", "Physics.config" ) ) );
        var physics = config.RootElement;
        Check( physics.GetProperty( "__type" ).GetString() == "PhysicsSettings" );
        Check( physics.GetProperty( "UseFixedUpdate" ).GetBoolean() );
        Check( physics.GetProperty( "FixedUpdateFrequency" ).GetInt32() == rate );
        foreach ( string path in paths ) Check( File.Exists( Asset( path ) ), path );
        Check( paths.Contains( "materials/arenas/frame.vmat" ) && paths.Contains( "materials/signal.vmat" ) );
        var identifiers = new HashSet<Guid>();
        foreach ( string path in paths.Where( x => x.EndsWith( ".scene" ) ) )
        {
            using var document = JsonDocument.Parse( File.ReadAllText( Asset( path ) ) );
            var scene = document.RootElement;
            var timing = scene.GetProperty( "SceneProperties" );
            Check( timing.GetProperty( "Metadata" ).GetProperty( "Title" ).GetString().StartsWith( "Re:Ricochet · " ) );
            Check( timing.GetProperty( "FixedUpdateFrequency" ).GetInt32() == rate );
            Check( identifiers.Add( scene.GetProperty( "__guid" ).GetGuid() ) );
            var objects = scene.GetProperty( "GameObjects" ).EnumerateArray();
            var controller = objects.SelectMany( o => o.GetProperty( "Components" ).EnumerateArray() )
                .Single( c => c.GetProperty( "__type" ).GetString() == "ReRicochet.Switchyard" );
            Check( identifiers.Add( controller.GetProperty( "__guid" ).GetGuid() ) );
            var id = Enum.Parse<ArenaId>( controller.GetProperty( "StartingArena" ).GetString() );
            bool cycle = controller.GetProperty( "RotateArenas" ).GetBoolean();
            Check( cycle == (path == startup) );
            Check( cycle ? id == ArenaId.Solstice : path == $"scenes/{id.ToString().ToLowerInvariant()}.scene" );
        }
        foreach ( var id in Enum.GetValues<ArenaId>() )
        {
            var name = id.ToString().ToLowerInvariant();
            Check( paths.Contains( $"scenes/{name}.scene" ) );
            if ( id != ArenaId.Switchyard ) Check( paths.Contains( $"materials/arenas/{name}.vmat" ) );
        }
    }
}
