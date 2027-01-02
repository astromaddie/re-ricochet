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
        Check( paths.Contains( "materials/nebula.vmat" ) && File.Exists( Asset( "materials/nebula_color.png" ) ) );
        Check( paths.Contains( "models/ricochet/player.json" ) );
        Check( paths.Contains( "shaders/ricochet_cloth.shader" ) );
        Check( paths.Contains( "shaders/ricochet_neon.shader" ) );
        foreach ( string name in new[] { "arena_glow", "gate_plasma" } )
        {
            string material = $"materials/{name}.vmat";
            string shader = $"shaders/{name}.shader";
            Check( paths.Contains( material ) && paths.Contains( shader ) );
            Check( File.ReadAllText( Asset( material ) ).Contains( shader + "_c" ) );
        }
        Check( paths.Contains( "materials/plasma.vmat" ) && paths.Contains( "shaders/disc_metal.shader" ) );
        Check( File.ReadAllText( Asset( "materials/plasma.vmat" ) ).Contains( "shaders/disc_metal.shader_c" ) );
        Check( paths.Contains( "materials/disc.vmat" ) );
        var disc = File.ReadAllText( Asset( "materials/disc.vmat" ) );
        Check( disc.Contains( "shaders/disc_metal.shader_c" ) && disc.Contains( "g_flDiscGlow" ) );
        using var pilot = JsonDocument.Parse( File.ReadAllText( Asset( "models/ricochet/player.json" ) ) );
        var surfaces = pilot.RootElement.GetProperty( "Surfaces" );
        Check( surfaces.GetArrayLength() == 7 );
        var bones = new HashSet<int>();
        var materials = new HashSet<string>();
        int triangles = 0;
        foreach ( var surface in surfaces.EnumerateArray() )
        {
            string name = surface.GetProperty( "Material" ).GetString();
            string file = $"materials/players/ricochet/{name}";
            Check( materials.Add( name ) && paths.Contains( file + ".vmat" ) );
            Check( File.Exists( Asset( file + ".png" ) ) );
            Check( File.ReadAllText( Asset( file + ".vmat" ) ).Contains( file + ".png" ) );
            var data = surface.GetProperty( "Vertices" ).EnumerateArray().Select( x => x.GetSingle() ).ToArray();
            const int stride = 11;
            Check( data.Length % stride == 0 && data.All( float.IsFinite ) );
            for ( int j = 0; j < data.Length; j += stride )
            {
                int a = (int)data[j+8], b = (int)data[j+9];
                Check( a == data[j+8] && b == data[j+9] && data[j+10] is >= 0 and <= 1 );
                if ( data[j+10] < 1 ) bones.Add( a );
                if ( data[j+10] > 0 ) bones.Add( b );
            }
            var indices = surface.GetProperty( "Indices" );
            Check( indices.GetArrayLength() % 3 == 0 );
            triangles += indices.GetArrayLength() / 3;
            foreach ( var index in indices.EnumerateArray() )
                Check( index.GetInt32() >= 0 && index.GetInt32() < data.Length / stride );
        }
        Check( triangles == 2560 && bones.SetEquals( Enumerable.Range( 0, 10 ) ) );
        const string classicCycle = "scenes/classic.scene";
        Check( paths.Contains( classicCycle ) && paths.Contains( "classic/layouts.json" ) );
        foreach ( string file in Directory.EnumerateFiles( Asset( "classic/materials" ), "*.vmat" ) )
        {
            string material = $"classic/materials/{Path.GetFileName( file )}";
            Check( paths.Contains( material ) && File.Exists( Path.ChangeExtension( file, ".png" ) ), material );
        }
        foreach ( var face in new[] { "rt", "lf", "bk", "ft", "up", "dn" } )
            Check( paths.Contains( $"classic/materials/disc{face}.vmat" ) );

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
            Check( !controller.GetProperty( "UsePreviousSkyboxes" ).GetBoolean() );
            var id = Enum.Parse<ArenaId>( controller.GetProperty( "StartingArena" ).GetString() );
            bool cycle = controller.GetProperty( "RotateArenas" ).GetBoolean();
            Check( controller.GetProperty( "EnableBeacon" ).GetBoolean() == (Courses.Get( id ).Classic == null) );
            Check( cycle == (path == startup || path == classicCycle) );
            if ( path == startup ) Check( id == ArenaId.Solstice );
            else if ( path == classicCycle ) Check( id == ArenaId.RcArena );
            else Check( path == $"scenes/{Courses.FileName( id )}.scene" );
        }
        foreach ( var id in Enum.GetValues<ArenaId>() )
        {
            var name = Courses.FileName( id );
            Check( paths.Contains( $"scenes/{name}.scene" ) );
            if ( Courses.Get( id ).Classic is { } layout )
            {
                string world = $"classic/{name}.json";
                Check( layout.Name == name && paths.Contains( world ) );
                using var data = JsonDocument.Parse( File.ReadAllBytes( Asset( world ) ) );
                var batches = data.RootElement.GetProperty( "Surfaces" );
                Check( batches.GetArrayLength() > 0 );
                foreach ( var batch in batches.EnumerateArray() )
                {
                    var frames = batch.GetProperty( "Frames" );
                    Check( frames.GetArrayLength() > 0 );
                    foreach ( var frame in frames.EnumerateArray() )
                        Check( paths.Contains( $"classic/materials/{frame.GetString()}.vmat" ) );
                    var vertices = batch.GetProperty( "Vertices" );
                    var indices = batch.GetProperty( "Indices" );
                    int count = vertices.GetArrayLength() / 12;
                    Check( count is > 0 and <= 65535 && vertices.GetArrayLength() == count * 12 );
                    Check( vertices.EnumerateArray().All( x => float.IsFinite( x.GetSingle() ) ) );
                    Check( indices.GetArrayLength() > 0 && indices.GetArrayLength() % 3 == 0 );
                    foreach ( var index in indices.EnumerateArray() )
                        Check( index.GetInt32() >= 0 && index.GetInt32() < count );
                }
            }
            else if ( id != ArenaId.Switchyard ) Check( paths.Contains( $"materials/arenas/{name}.vmat" ) );
        }
    }
}
