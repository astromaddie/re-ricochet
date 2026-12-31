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

    static void Outline( ClassicBrush brush )
    {
        var v = brush.Poly;
        for ( int i = 0; i < v.Length; i++ )
            Gizmo.Draw.Line( Stadium.World( v[i] ), Stadium.World( v[(i + 1) % v.Length] ) );
    }

    static void Arc( Vector3 start, Vector3 end, int ticks )
    {
        // Semi-implicit gravity yields this parabola at each simulation sample.
        float duration = ticks * Arena.Step;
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

    public static void Draw( Course course, bool beacon )
    {
        Gizmo.Draw.LineThickness = 2;
        Gizmo.Draw.Color = new Color( 1, 0.41f, 0.12f );
        if ( course.Classic == null ) Outline( Vector3.Zero, course.Rim, course.Walls.Length );
        else
        {
            foreach ( var rail in course.Classic.Rails ) Outline( rail );
            Gizmo.Draw.Color = new Color( 0.23f, 1, 0.67f );
            foreach ( var cell in course.Classic.Pickups ) Outline( Stadium.World( cell ), 19, 4 );
            Gizmo.Draw.Color = new Color( 0.84f, 0.35f, 1 );
            foreach ( var portal in course.Classic.Teleports ) Outline( portal );
        }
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
            if ( course.Classic == null ) Outline( center, course.Radius, course.Normals.Length );
            else Outline( course.Classic.Pads[i] );
            int seat = Array.IndexOf( course.Spawns, i );
            if ( seat >= 0 )
            {
                Gizmo.Draw.Color = Palette.Seat( seat );
                Gizmo.Draw.LineCapsule( new Capsule( center + Vector3.Up * 15, center + Vector3.Up * 60, 15 ) );
            }
            if ( course.GateExit( i ) >= 0 || (course.Classic == null && course.Cells.Contains( i )) )
            {
                Gizmo.Draw.Color = course.GateExit( i ) >= 0 ? new Color( 0.84f, 0.35f, 1 ) : new Color( 0.23f, 1, 0.67f );
                Outline( center, 37, 16 );
            }
            if ( course.Tabs != null )
            {
                Gizmo.Draw.Color = Palette.Gold;
                foreach ( var tab in course.Tabs[i] )
                {
                    var axis = Stadium.World( tab.Lane.Axis );
                    var across = Vector3.Cross( Vector3.Up, axis ) * tab.HalfBase;
                    var root = center + axis * tab.Root;
                    var tip = center + axis * tab.Lane.End + Vector3.Up * tab.Lift;
                    var hinge = center + axis * tab.Lane.Trigger;
                    var edge = Vector3.Cross( Vector3.Up, axis ) * tab.HalfWidth( tab.Lane.Trigger );
                    Gizmo.Draw.Line( root - across, root + across );
                    Gizmo.Draw.Line( root - across, hinge - edge );
                    Gizmo.Draw.Line( root + across, hinge + edge );
                    Gizmo.Draw.Line( hinge - edge, tip );
                    Gizmo.Draw.Line( hinge + edge, tip );
                }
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
                if ( course.Classic == null )
                {
                    if ( i < lane.To ) Arc( start, end, lane.Ticks );
                    continue;
                }
                var jump = course.Classic.Jumps[lane.Brush];
                if ( jump.Next >= 0 )
                {
                    var relay = Stadium.World( jump.Target ) - Vector3.Up * 36;
                    Arc( start, relay, course.Classic.Duration( lane.Brush ) );
                    Arc( relay, end, course.Classic.Duration( jump.Next ) );
                }
                else Arc( start, end, lane.Ticks );
            }
        }
    }
}
