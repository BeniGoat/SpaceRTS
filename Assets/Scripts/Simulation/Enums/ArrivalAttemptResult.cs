namespace SpaceRTS.Simulation.Enums
{
	/// <summary>
	/// Describes the outcome of an attempt to commit and place an arriving ship.
	/// </summary>
	public enum ArrivalAttemptResult
	{
		/// <summary>No arrival attempt has produced a result.</summary>
		NotAttempted = 0,

		/// <summary>Placement succeeded and the reservation became an occupied slot.</summary>
		Succeeded = 1,

		/// <summary>
		/// Temporary placement failure. The same reservation and ship pose remain valid.
		/// Retry on the next simulation tick.
		/// </summary>
		RetryPending = 2,

		/// <summary>The destination is destroyed or permanently unusable.</summary>
		DestinationUnavailable = 3,

		/// <summary>The owning registry cannot validate the reservation.</summary>
		InvalidReservation = 4
	}
}