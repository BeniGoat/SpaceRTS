namespace SpaceRTS.Simulation.Enums
{
	/// <summary>
	/// Describes why a ship's route ended.
	/// </summary>
	public enum RouteTerminationReason
	{
		/// <summary>No route termination has been recorded.</summary>
		None = 0,

		/// <summary>The ship successfully entered its destination slot.</summary>
		Arrived = 1,

		/// <summary>The route was explicitly cancelled.</summary>
		Cancelled = 2,

		/// <summary>The destination became unavailable.</summary>
		DestinationUnavailable = 3,

		/// <summary>The destination reservation became invalid.</summary>
		InvalidReservation = 4,

		/// <summary>An accepted replacement route superseded this route.</summary>
		Superseded = 5,

		/// <summary>The ship was destroyed.</summary>
		ShipDestroyed = 6
	}
}