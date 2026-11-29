namespace SpaceRTS.Simulation
{
	/// <summary>
	/// Defines priority values used to order simulation systems.
	/// </summary>
	/// <remarks>Lower values indicate earlier execution in the simulation update sequence.</remarks>
	public static class SimulationPriorities
	{
		public const int SystemBodies = 0;
		public const int ShipMovement = 100;
	}
}
