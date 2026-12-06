public sealed class RocketShoesPickup : Component, Component.IPressable
{
	const float MaxWearDistance = 250f;

	[Property] public RocketShoesMode Mode { get; set; }
	[Property] public string DisplayName { get; set; } = "Rocket Shoes";

	[Property, ClientEditable, Range( 900, 4000 ), Step( 50 )] public float Thrust { get; set; } = 1500f;
	[Property, ClientEditable, Range( 300, 3500 ), Step( 50 )] public float MaxSpeed { get; set; } = 1200f;
	[Property, ClientEditable, Range( 1, 60 ), Step( 1 )] public float FuelSeconds { get; set; } = 5f;
	[Property, ClientEditable, Range( 0.5f, 30 ), Step( 0.5f )] public float RefillSeconds { get; set; } = 3f;
	[Property, ClientEditable, Range( 5, 600 ), Step( 5 )] public float TimerSeconds { get; set; } = 30f;
	[Property, ClientEditable] public Color FlameColor { get; set; } = new Color( 0.94f, 0.62f, 0.15f, 1f );
	[Property, ClientEditable, Range( 0, 1 ), Step( 0.05f )] public float Volume { get; set; } = 1f;

	public IPressable.Tooltip? GetTooltip( IPressable.Event e )
	{
		return new IPressable.Tooltip( DisplayName, "rocket_launch", "Press to wear" );
	}

	public bool CanPress( IPressable.Event e )
	{
		return true;
	}

	public bool Press( IPressable.Event e )
	{
		RequestWear();
		return true;
	}

	[Rpc.Host]
	public void RequestWear()
	{
		if ( GameObject.IsDestroyed ) return;

		var player = Player.FindForConnection( Rpc.Caller );
		if ( !player.IsValid() ) return;
		if ( player.WorldPosition.Distance( WorldPosition ) > MaxWearDistance ) return;

		RocketShoes.GiveTo( player, this );
		GameObject.Destroy();
	}
}
