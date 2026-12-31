using System.IO;
using V = System.Numerics.Vector3;

namespace ReRicochet;

// Host -> clients only. Complete snapshots let a dropped packet or a late join
// recover on the very next tick. No authority, physics or inputs are decoded.
internal static class FrameWire
{
    static void WriteVector( BinaryWriter b, V v )
    {
        b.Write( v.X ); b.Write( v.Y ); b.Write( v.Z );
    }

    static V ReadVector( BinaryReader b ) => new( b.ReadSingle(), b.ReadSingle(), b.ReadSingle() );

    public static byte[] Write( Frame f )
    {
        using var stream = new MemoryStream( 1024 );
        using var b = new BinaryWriter( stream );
        b.Write( f.Tick );
        b.Write( (byte)f.Map );
        b.Write( f.Cycle );
        foreach ( float wait in f.CellWait ) b.Write( wait );
        b.Write( f.Target );
        b.Write( f.Winner );
        b.Write( f.WinnerName );
        b.Write( f.WinnerOwner.ToByteArray() );
        b.Write( f.HotPad );
        b.Write( f.Countdown );
        b.Write( f.Restart );
        b.Write( f.Feed );
        foreach ( var p in f.Players )
        {
            b.Write( p.Owner.ToByteArray() );
            b.Write( p.Name );
            b.Write( p.Life );
            b.Write( p.Score );
            WriteVector( b, p.Pos );
            WriteVector( b, p.Velocity );
            b.Write( p.Yaw ); b.Write( p.Pitch );
            b.Write( p.Respawn ); b.Write( p.Shield ); b.Write( p.Stun );
            b.Write( p.HitFlash ); b.Write( p.Capture );
            b.Write( p.GateWait ); b.Write( p.DashWait ); b.Write( p.Guard ); b.Write( p.GuardWait );
            b.Write( p.Cooldown ); b.Write( p.Charge );
        }
        b.Write( f.Discs.Count );
        foreach ( var d in f.Discs )
        {
            b.Write( d.Id ); b.Write( d.Owner ); b.Write( d.Banks );
            WriteVector( b, d.Pos );
            WriteVector( b, d.Velocity );
        }
        foreach ( var color in f.Uniforms )
        {
            b.Write( color.R ); b.Write( color.G ); b.Write( color.B );
        }
        // Append combat state so recordings ending at the uniform table still load.
        foreach ( var power in f.Powers ) b.Write( (byte)power );
        foreach ( var p in f.Players )
        {
            b.Write( (byte)p.Power ); b.Write( (byte)p.PowerShots );
            b.Write( p.AimTime ); b.Write( p.Frozen );
            b.Write( p.Decapitated ); b.Write( p.Shattered );
            if ( p.Decapitated ) WriteVector( b, p.DeathDirection );
        }
        foreach ( var d in f.Discs )
        {
            b.Write( (byte)d.Power ); b.Write( d.Lethal );
        }
        return stream.ToArray();
    }

    public static Frame Read( byte[] data )
    {
        using var stream = new MemoryStream( data );
        using var b = new BinaryReader( stream );
        var f = new Frame { Tick = b.ReadInt32(), Map = (ArenaId)b.ReadByte(), Cycle = b.ReadBoolean() };
        for ( int i = 0; i < f.CellWait.Length; i++ ) f.CellWait[i] = b.ReadSingle();
        f.Target = b.ReadInt32();
        f.Winner = b.ReadInt32();
        f.WinnerName = b.ReadString();
        f.WinnerOwner = new Guid( b.ReadBytes( 16 ) );
        f.HotPad = b.ReadInt32();
        f.Countdown = b.ReadSingle();
        f.Restart = b.ReadSingle();
        f.Feed = b.ReadString();
        for ( int i = 0; i < f.Players.Length; ++i )
        {
            f.Players[i] = new Runner {
                Owner = new Guid( b.ReadBytes( 16 ) ), Name = b.ReadString(),
                Life = b.ReadInt32(), Score = b.ReadInt32(), Pos = ReadVector( b ), Velocity = ReadVector( b ),
                Yaw = b.ReadSingle(), Pitch = b.ReadSingle(), Respawn = b.ReadSingle(), Shield = b.ReadSingle(),
                Stun = b.ReadSingle(), HitFlash = b.ReadSingle(), Capture = b.ReadSingle(), GateWait = b.ReadSingle(), DashWait = b.ReadSingle(),
                Guard = b.ReadSingle(), GuardWait = b.ReadSingle(), Cooldown = b.ReadSingle(), Charge = b.ReadInt32()
            };
        }
        int count = b.ReadInt32();
        for ( int i = 0; i < count; ++i )
            f.Discs.Add( new Disc {
                Id = b.ReadInt32(), Owner = b.ReadInt32(), Banks = b.ReadInt32(),
                Pos = ReadVector( b ), Velocity = ReadVector( b )
            } );
        // Older frames end after the discs and use the original uniform colors.
        if ( stream.Position == stream.Length ) return f;
        for ( int i = 0; i < f.Uniforms.Length; ++i )
            f.Uniforms[i] = new( b.ReadByte(), b.ReadByte(), b.ReadByte() );
        if ( stream.Position == stream.Length ) return f;
        for ( int i = 0; i < f.Powers.Length; ++i ) f.Powers[i] = (Power)b.ReadByte();
        foreach ( var p in f.Players )
        {
            p.Power = (Power)b.ReadByte(); p.PowerShots = b.ReadByte();
            p.AimTime = b.ReadSingle(); p.Frozen = b.ReadSingle();
            p.Decapitated = b.ReadBoolean(); p.Shattered = b.ReadBoolean();
            if ( p.Decapitated ) p.DeathDirection = ReadVector( b );
        }
        foreach ( var d in f.Discs )
        {
            d.Power = (Power)b.ReadByte(); d.Lethal = b.ReadBoolean();
        }
        return f;
    }
}
