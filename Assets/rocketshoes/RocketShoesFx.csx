public sealed class RocketShoesFx : Component
{
	const float LowPitch = 0.7f;
	const float SpoolSeconds = 0.25f;
	const float SpoolPitch = 0.75f;
	const float StopFade = 0.3f;
	const float ShakeAmplitude = 2f;
	const float ShakeFrequency = 40f;
	const float ShakeSeconds = 0.3f;
	const float GaugeLength = 120f;
	const float GaugeThickness = 3f;
	const float GaugeBarGap = 4f;
	const float GaugeBarHeight = GaugeThickness * 2 + GaugeBarGap;
	const float GaugeRadius = 2f;
	const float GaugeTrackAlpha = 0.3f;
	const float GaugeFillAlpha = 0.9f;
	const float GaugeLowAlpha = 0.35f;
	const float GaugeLowHz = 1.2f;
	const float GaugeNumberGap = 8f;   // from the bars' right end
	const float GaugeNumberWidth = 60f;
	const float GaugeNumberHeight = 18f;
	const float GaugeNumberSize = 15f;
	const float GaugeNumberAlpha = 0.75f;
	const string GaugeNumberShadow = "0px 0px 2px rgba(0, 0, 0, 0.5)";   // set as CSS: the script runtime cannot build a Shadow struct
	const float GaugeIdleSeconds = 1.5f;
	const float GaugeFadeOut = 0.6f;
	const float GaugeFadeIn = 0.15f;
	const float MaxLoudness = 0.5f;   // the Volume slider's 1 maps to half the stock thruster loop level
	const string LegsCopyName = "FPL Local Body Copy";   // the lower body "Legs for Sandbox" draws in first person, pushed back from the camera
	const int LegsHookOrder = 2100;   // after that addon poses its copy at PrepareRender 2000

	[RequireComponent] public RocketShoes Shoes { get; set; }
	[Property] public GameObject LeftFlame { get; set; }
	[Property] public GameObject RightFlame { get; set; }
	[Property] public SoundEvent ThrustSound { get; set; }

	ParticleEmitter[] _emitters;
	PointLight[] _lights;
	SoundHandle _sound;
	float _baseVolume;
	float _spool;
	bool _was;
	Panel _root;
	Panel _fillA;
	Panel _fillB;
	Label _label;
	float _fade = 1f;
	float _idle;
	int _seconds = -1;
	IDisposable _legsHook;
	Vector3 _legsOffset;

	protected override void OnEnabled()
	{
		_legsHook = Scene.AddHook( GameObjectSystem.Stage.PrepareRender, LegsHookOrder, MeasureLegs, nameof( RocketShoesFx ), "Rocket shoes legs offset" );
	}

	protected override void OnStart()
	{
		_emitters = LeftFlame.GetComponentsInChildren<ParticleEmitter>( true ).Concat( RightFlame.GetComponentsInChildren<ParticleEmitter>( true ) ).ToArray();
		_lights = LeftFlame.GetComponentsInChildren<PointLight>( true ).Concat( RightFlame.GetComponentsInChildren<PointLight>( true ) ).ToArray();

		foreach ( var effect in LeftFlame.GetComponentsInChildren<ParticleEffect>( true ).Concat( RightFlame.GetComponentsInChildren<ParticleEffect>( true ) ) )
			effect.Tint = Shoes.FlameColor;
		foreach ( var light in _lights )
			light.LightColor = Shoes.FlameColor;

		// Start dark: the stock thruster prefab has these on, and thrust turns them on.
		foreach ( var emitter in _emitters )
			emitter.Enabled = false;
		foreach ( var light in _lights )
			light.Enabled = false;
	}

	protected override void OnDisabled()
	{
		_sound?.Stop( StopFade );
		_sound = null;
		_root?.Delete();
		_legsHook?.Dispose();
		_legsHook = null;
	}

	protected override void OnDestroy()
	{
		_sound?.Stop( StopFade );
		_sound = null;
		_root?.Delete();
		_legsHook?.Dispose();
		_legsHook = null;
	}

	/// Wearer only. Measures how far a first-person legs copy is drawn from the real body, in the same frame, so the flames can follow it.
	void MeasureLegs()
	{
		_legsOffset = Vector3.Zero;
		if ( IsProxy ) return;   // another wearer with the same model would match our own copy
		PlayerController pc = GetComponentInParent<Player>()?.Controller;
		SkinnedModelRenderer body = pc?.Renderer;
		if ( !pc.IsValid() || !body.IsValid() || !body.SceneModel.IsValid() ) return;

		foreach ( var go in Scene.Children )
		{
			if ( go.Name != LegsCopyName || go.IsDestroyed ) continue;   // a copy destroyed this frame stays valid but stops moving
			SkinnedModelRenderer copy = go.GetComponent<SkinnedModelRenderer>();
			if ( !copy.IsValid() || copy.Model != body.Model ) continue;   // the body copy, not a clothing copy
			_legsOffset = go.WorldPosition - body.SceneModel.Transform.Position;
			return;
		}
	}

	protected override void OnUpdate()
	{
		if ( Connection.Local?.IsDedicatedServer == true ) return;

		var thrusting = Shoes.Thrusting;
		if ( thrusting && !_was )
		{
			foreach ( var e in _emitters ) e.Enabled = true;
			foreach ( var l in _lights ) l.Enabled = true;
			_spool = 0;
			SoundHandle started = Sound.Play( ThrustSound, WorldPosition );
			if ( started.IsValid() ) { _sound = started; _baseVolume = started.Volume; }
			if ( !IsProxy ) Scene.Camera?.AddShake( ShakeAmplitude, ShakeFrequency, ShakeSeconds );
		}
		else if ( !thrusting && _was )
		{
			foreach ( var e in _emitters ) e.Enabled = false;
			foreach ( var l in _lights ) l.Enabled = false;
			_sound?.Stop( StopFade );
			_sound = null;
		}
		_was = thrusting;

		if ( thrusting )
		{
			_spool = MathX.Approach( _spool, 1f, Time.Delta / SpoolSeconds );
			foreach ( var l in _lights ) l.Intensity = _spool;

			if ( !_sound.IsValid() )
			{
				SoundHandle restarted = Sound.Play( ThrustSound, WorldPosition );
				if ( restarted.IsValid() ) { _sound = restarted; _baseVolume = restarted.Volume; }
			}
			if ( _sound.IsValid() )
			{
				_sound.Position = WorldPosition;
				_sound.Volume = _baseVolume * MaxLoudness * MathX.Clamp( Shoes.Volume, 0f, 1f );
				_sound.Pitch = MathX.Lerp( SpoolPitch, 1f, _spool ) * ( Shoes.Low ? LowPitch : 1f );
			}
		}

		PlayerController pc = GetComponentInParent<Player>()?.Controller;
		SkinnedModelRenderer body = pc?.Renderer;
		if ( pc.IsValid() && body.IsValid() )
		{
			var eye = pc.EyeAngles.ToRotation();
			var rotation = Rotation.LookAt( -eye.Up, eye.Forward ) * Rotation.FromYaw( 90 );   // the flame prefab emits along its local -Y
			var left = body.GetBoneObject( "ankle_L" );
			if ( left.IsValid() )
			{
				LeftFlame.WorldPosition = left.WorldPosition + _legsOffset;
				LeftFlame.WorldRotation = rotation;
			}
			var right = body.GetBoneObject( "ankle_R" );
			if ( right.IsValid() )
			{
				RightFlame.WorldPosition = right.WorldPosition + _legsOffset;
				RightFlame.WorldRotation = rotation;
			}
		}

		if ( IsProxy ) return;
		if ( Shoes.Mode != RocketShoesMode.Fuel && Shoes.Mode != RocketShoesMode.Timed ) return;

		if ( !_root.IsValid() )
		{
			Panel hud = HudLayer.Find( this, false )?.Panel;
			if ( !hud.IsValid() ) return;
			_root = hud.AddChild<Panel>();
			_root.Style.Position = PositionMode.Absolute;
			_root.Style.Left = Hud.MarginLength;   // the health box's left edge
			_root.Style.Width = Length.Pixels( GaugeLength + GaugeNumberGap + GaugeNumberWidth );
			_root.Style.Height = Length.Pixels( GaugeBarHeight );
			_root.Style.PointerEvents = PointerEvents.None;
			_fillA = AddBar( 0 );
			_fillB = AddBar( GaugeThickness + GaugeBarGap );
			_seconds = -1;
			_label = _root.AddChild<Label>();
			_label.Style.Position = PositionMode.Absolute;
			_label.Style.Left = Length.Pixels( GaugeLength + GaugeNumberGap );
			_label.Style.Width = Length.Pixels( GaugeNumberWidth );
			_label.Style.Height = Length.Pixels( GaugeNumberHeight );
			_label.Style.Top = Length.Pixels( ( GaugeBarHeight - GaugeNumberHeight ) / 2 );
			_label.Style.FontSize = Length.Pixels( GaugeNumberSize );
			_label.Style.FontColor = Color.White.WithAlpha( GaugeNumberAlpha );
			_label.Style.TextAlign = TextAlign.Left;
			_label.Style.Set( "text-shadow", GaugeNumberShadow );
		}

		var timed = Shoes.Mode == RocketShoesMode.Timed;
		if ( !Hud.IsVisible( HudElement.Vitals ) )
		{
			_fade = MathX.Approach( _fade, 0f, Time.Delta / GaugeFadeOut );   // Sandbox hid its HUD (camera, freecam, preferences)
		}
		else if ( thrusting || timed || Shoes.Fraction < 1f )
		{
			_idle = 0;
			_fade = MathX.Approach( _fade, 1f, Time.Delta / GaugeFadeIn );
		}
		else
		{
			_idle += Time.Delta;
			if ( _idle > GaugeIdleSeconds ) _fade = MathX.Approach( _fade, 0f, Time.Delta / GaugeFadeOut );
		}
		_root.Style.Opacity = _fade;
		// Sandbox's own stack line: 10 units above the health box top, with its own fallback until the box is painted
		Panel hudPanel = _root.Parent;
		_root.Style.Bottom = Length.Pixels( Hud.VitalsTop * hudPanel.ScaleFromScreen );

		var alpha = Shoes.Low ? MathX.Lerp( GaugeLowAlpha, GaugeFillAlpha, 0.5f + 0.5f * MathF.Sin( Time.Now * GaugeLowHz * MathF.Tau ) ) : GaugeFillAlpha;
		var width = Length.Pixels( GaugeLength * MathX.Clamp( Shoes.Fraction, 0f, 1f ) );
		var tint = Shoes.FlameColor.WithAlpha( alpha );
		_fillA.Style.Width = width;
		_fillB.Style.Width = width;
		_fillA.Style.BackgroundColor = tint;
		_fillB.Style.BackgroundColor = tint;
		var seconds = timed ? MathX.CeilToInt( Shoes.SecondsLeft ) : -1;
		if ( seconds != _seconds )
		{
			_seconds = seconds;
			_label.Text = timed ? seconds.ToString() : "";
		}
	}

	Panel AddBar( float top )
	{
		var track = _root.AddChild<Panel>();
		track.Style.Position = PositionMode.Absolute;
		track.Style.Left = Length.Pixels( 0 );
		track.Style.Top = Length.Pixels( top );
		track.Style.Width = Length.Pixels( GaugeLength );
		track.Style.Height = Length.Pixels( GaugeThickness );
		track.Style.BackgroundColor = Color.Black.WithAlpha( GaugeTrackAlpha );
		track.Style.BorderTopLeftRadius = Length.Pixels( GaugeRadius );
		track.Style.BorderTopRightRadius = Length.Pixels( GaugeRadius );
		track.Style.BorderBottomLeftRadius = Length.Pixels( GaugeRadius );
		track.Style.BorderBottomRightRadius = Length.Pixels( GaugeRadius );
		var fill = track.AddChild<Panel>();
		fill.Style.Position = PositionMode.Absolute;
		fill.Style.Left = Length.Pixels( 0 );
		fill.Style.Top = Length.Pixels( 0 );
		fill.Style.Height = Length.Pixels( GaugeThickness );
		fill.Style.BorderTopLeftRadius = Length.Pixels( GaugeRadius );
		fill.Style.BorderTopRightRadius = Length.Pixels( GaugeRadius );
		fill.Style.BorderBottomLeftRadius = Length.Pixels( GaugeRadius );
		fill.Style.BorderBottomRightRadius = Length.Pixels( GaugeRadius );
		return fill;
	}
}
