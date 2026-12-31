namespace ReRicochet;

// Show the playable space without creating runtime objects in the editor.
// Select the controller for pad indices and the arcs of the launch lanes.
internal static class CoursePreview
{
    static void Outline( Vector3 center, float radius, int sides )
    {
        float degrees = 360f / sides;
        float corner = radius / MathF.Cos( MathF.PI / sides );
        Vector3 Point( int i ) => center + Rotation.FromYaw( degrees * (i - 0.5f) ).Forward * corner;
        for ( int i = 0; i < sides; i++ ) Gizmo.Draw.Line( Point( i ), Point( i + 1 ) );
    }

    public static void Draw( Course course, bool beacon )
    {
        Gizmo.Draw.LineThickness = 2;
        Gizmo.Draw.Color = new Color( 1, 0.41f, 0.12f );
        Outline( Vector3.Zero, course.Rim, course.Walls.Length );
        foreach ( var stack in course.Drums )
        {
            var at = Stadium.World( stack.Center );
            Outline( at + Vector3.Up * stack.Top, stack.Radius, 16 );
            Outline( at, stack.Radius, 16 );
            for ( int i = 0; i < 4; ++i )
            {
                var foot = at + Rotation.FromYaw( i * 90 ).Forward * stack.Radius;
                Gizmo.Draw.Line( foot, foot + Vector3.Up * stack.Top );
            }
        }
        for ( int i = 0; i < course.Pads.Length; ++i )
        {
            var center = Stadium.World( course.Pads[i] );
            Gizmo.Draw.Color = beacon && i == course.Beacons[0] ? Palette.Gold : Palette.Ivory;
            Outline( center, course.Radius, course.Normals.Length );
            int seat = Array.IndexOf( course.Spawns, i );
            if ( seat >= 0 )
            {
                Gizmo.Draw.Color = Palette.Seat( seat );
                Gizmo.Draw.LineCapsule( new Capsule( center + Vector3.Up * 15, center + Vector3.Up * 60, 15 ) );
            }
            if ( course.GateExit( i ) >= 0 || course.Cells.Contains( i ) )
            {
                Gizmo.Draw.Color = course.GateExit( i ) >= 0 ? new Color( 0.84f, 0.35f, 1 ) : new Color( 0.23f, 1, 0.67f );
                Outline( center, 37, 16 );
            }
            if ( !Gizmo.IsSelected ) continue;
            Gizmo.Draw.Color = Color.White;
            Gizmo.Draw.Text( i.ToString(), new Transform( center + Vector3.Up * 87 ), size: 14 );
            foreach ( var lane in course.Exits[i] )
            {
                var axis = Stadium.World( lane.Axis );
                var start = center + axis * lane.Trigger;
                var end = Stadium.World( course.Pads[lane.To] );
                Gizmo.Draw.Color = Palette.Ice;
                Gizmo.Draw.Arrow( start, start + axis * 42, 12, 3 );
                if ( i > lane.To ) continue;
                // Draw one representative path for the pair. Semi-implicit
                // gravity yields this parabola at each simulation sample.
                float duration = lane.Ticks * Arena.Step;
                var previous = start;
                Gizmo.Draw.Color = Palette.Ice.WithAlpha( 0.45f );
                for ( int j = 1; j <= 16; j++ )
                {
                    float t = j / 16f;
                    var height = 0.5f * Arena.Gravity * duration * duration * t * (1 - t);
                    var point = start + (end - start) * t + Vector3.Up * height;
                    Gizmo.Draw.Line( previous, point );
                    previous = point;
                }
            }
        }
    }
}
