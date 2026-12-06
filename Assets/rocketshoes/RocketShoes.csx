public enum RocketShoesMode { Unlimited, Fuel, Timed }

public sealed class RocketShoes : Component
{
	public const string WornPrefabPath = "rocketshoes/rocket_shoes_worn.prefab";
	const float LowFuelFraction = 0.4f;
	const float LowSecondsLeft = 3f;
	const float HostRemovalGrace = 0.5f;

	// Set by the host before NetworkSpawn, fixed for the pair's life.
	[Property] public RocketShoesMode Mode { get; set; }
	[Property] public float Thrust { get; set; } = 1500f;
	[Property] public float MaxSpeed { get; set; } = 1200f;
	[Property] public float FuelSeconds { get; set; } = 5f;
	[Property] public float RefillSeconds { get; set; } = 3f;
	[Property] public float TimerSeconds { get; set; } = 30f;
	[Property] public Color FlameColor { get; set; } = new Color( 0.94f, 0.62f, 0.15f, 1f );
	[Property] public float Volume { get; set; } = 1f;

	[Sync] public bool Thrusting { get; set; }   // set by the wearer only

	/// Set by the wearer each step. Unlimited: stays at its default 1, nothing writes it. Fuel: fuel left, 0 to 1. Timed: SecondsLeft / TimerSeconds.
	public float Fraction { get; set; } = 1f;
	/// Set by the wearer each step. Timed: seconds left, never below 0. Other modes: 0.
	public float SecondsLeft { get; set; }
	/// Set by the wearer. Fuel: Fraction < LowFuelFraction. Timed: SecondsLeft < LowSecondsLeft. Unlimited: false.
	[Sync] public bool Low { get; set; }

	TimeSince _worn;

	/// Host only. Gives the player a pair with source's mode and values (numbers clamped), replacing any pair they wear. Leaves source alone.
	public static void GiveTo( Player player, RocketShoesPickup source )
	{
		if ( !Networking.IsHost || !player.IsValid() || !source.IsValid() ) return;

		RemoveFrom( player );

		var go = Sandbox.GameObject.Clone( WornPrefabPath );
		var worn = go.Components.Get<RocketShoes>();

		worn.Mode = source.Mode;
		var c = source.FlameColor;
		worn.FlameColor = new Color( Sane( c.r, 0, 1, 0.94f ), Sane( c.g, 0, 1, 0.62f ), Sane( c.b, 0, 1, 0.15f ), 1f );
		// keep in step with the Range attributes on RocketShoesPickup
		worn.Thrust = Sane( source.Thrust, 900, 4000, 1500 );
		worn.MaxSpeed = Sane( source.MaxSpeed, 300, 3500, 1200 );
		worn.FuelSeconds = Sane( source.FuelSeconds, 1, 60, 5 );
		worn.RefillSeconds = Sane( source.RefillSeconds, 0.5f, 30, 3 );
		worn.TimerSeconds = Sane( source.TimerSeconds, 5, 600, 30 );
		worn.Volume = Sane( source.Volume, 0, 1, 1 );

		go.NetworkSpawn( player.Network.Owner );
		go.SetParent( player.GameObject, false );
	}

	/// Host only. Removes the pair this player wears, if any.
	public static void RemoveFrom( Player player )
	{
		if ( !Networking.IsHost || !player.IsValid() ) return;

		foreach ( var pair in player.GetComponentsInChildren<RocketShoes>( true ) )
			pair.GameObject.Destroy();
	}

	/// Returns fallback when value is NaN or infinite, else value clamped to min..max.
	static float Sane( float value, float min, float max, float fallback )
	{
		if ( !float.IsFinite( value ) ) return fallback;
		return MathX.Clamp( value, min, max );
	}

	/// Pure. Returns the new fuel fraction after dt seconds, clamped to 0..1.
	/// fuelSeconds and refillSeconds below 0.01 are treated as 0.01.
	public static float StepFuel( float fuel, bool thrusting, bool grounded, float dt, float fuelSeconds, float refillSeconds )
	{
		if ( thrusting ) fuel -= dt / MathF.Max( fuelSeconds, 0.01f );
		else if ( grounded ) fuel += dt / MathF.Max( refillSeconds, 0.01f );
		return MathX.Clamp( fuel, 0f, 1f );
	}

	protected override void OnStart()
	{
		_worn = 0;
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost && Mode == RocketShoesMode.Timed && _worn > TimerSeconds + HostRemovalGrace )
		{
			GameObject.Destroy();
			return;
		}

		if ( IsProxy ) return;

		var player = GetComponentInParent<Player>();
		PlayerController pc = player?.Controller;
		if ( !pc.IsValid() ) return;

		var hasPower = true;
		if ( Mode == RocketShoesMode.Fuel )
		{
			hasPower = Fraction > 0f;
		}
		else if ( Mode == RocketShoesMode.Timed )
		{
			SecondsLeft = MathX.Clamp( TimerSeconds - _worn, 0f, TimerSeconds );
			Fraction = SecondsLeft / TimerSeconds;
			hasPower = SecondsLeft > 0f;
		}

		var wanted = hasPower && Input.Down( "jump" ) && pc.IsAirborne && !player.IsNoclipping && !player.IsSeated && !player.IsDriving;
		if ( Thrusting != wanted ) Thrusting = wanted;

		// keep the type name: unqualified, the script runtime fails to bind this call ("unavailable for these arguments")
		if ( Mode == RocketShoesMode.Fuel )
			Fraction = RocketShoes.StepFuel( Fraction, wanted, pc.IsOnGround, Time.Delta, FuelSeconds, RefillSeconds );

		var low = Mode == RocketShoesMode.Fuel ? Fraction < LowFuelFraction
			: Mode == RocketShoesMode.Timed ? SecondsLeft < LowSecondsLeft
			: false;
		if ( Low != low ) Low = low;

		if ( !wanted ) return;

		var dir = pc.EyeAngles.ToRotation().Up;
		if ( pc.Body.Velocity.Dot( dir ) < MaxSpeed )
			pc.Body.Velocity += dir * Thrust * Time.Delta;

		pc.PreventGrounding( 0.2f );
	}
}
