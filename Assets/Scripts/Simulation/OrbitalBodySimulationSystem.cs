using System;
using System.Collections.Generic;
using SpaceRTS.Simulation.State;

namespace SpaceRTS.Simulation
{
	/// <summary>
	/// Represents a simulation system that updates the positions of orbital bodies
	/// based on their defined orbits and the elapsed simulation time.
	/// </summary>
	public sealed class OrbitalBodySimulationSystem : ISimulationSystem
	{
		private readonly List<OrbitalBodyState> bodies = new();

		/// <summary>
		/// Gets the execution priority for system bodies in the simulation.
		/// </summary>
		public int Priority => SimulationPriorities.SystemBodies;
		
		/// <summary>
		/// Registers an orbital body with the simulation system.
		/// </summary>
		/// <param name="body">The orbital body to register.</param>
		public void Register(OrbitalBodyState body)
		{
			if (body == null)
				throw new ArgumentNullException(nameof(body));

			if (!this.bodies.Contains(body))
				this.bodies.Add(body);
		}

		/// <summary>
		/// Unregisters an orbital body from the simulation system.
		/// </summary>
		/// <param name="body">The orbital body to unregister.</param>
		public void Unregister(OrbitalBodyState body)
		{
			this.bodies.Remove(body);
		}

		/// <summary>
		/// Executes the simulation system for a given simulation tick.
		/// </summary>
		/// <param name="tick">The simulation tick to execute.</param>
		public void Execute(in SimulationTick tick)
		{
			foreach (OrbitalBodyState body in this.bodies)
			{
				body.UpdateAt(tick.Calendar.ElapsedMinutes);
			}
		}
	}
}