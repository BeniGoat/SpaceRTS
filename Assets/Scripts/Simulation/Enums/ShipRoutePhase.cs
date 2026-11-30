namespace SpaceRTS.Simulation.Enums
{
	/// <summary>
	/// Describes the current execution phase of a ship's route.
	/// </summary>
	public enum ShipRoutePhase
	{
		/// <summary>No active route. The ship may be stationary or in orbit.</summary>
		Idle = 0,

		/// <summary>Travel advances on simulation ticks.</summary>
		Travelling = 1,

		/// <summary>The arrival radius has been reached; orbital insertion is pending.</summary>
		AwaitingOrbitalInsertion = 2
	}
}