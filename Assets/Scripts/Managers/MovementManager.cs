using System.Collections.Generic;
using SpaceRTS.Models;
using SpaceRTS.Services;
using SpaceRTS.Simulation;
using UnityEngine;

namespace SpaceRTS.Managers
{
	/// <summary>
	/// Manages the movement of ships in the game, including setting destinations and processing travel over time.
	/// </summary>
	public class MovementManager : MonoBehaviour, ISimulationSystem
	{
		private readonly List<Ship> activeShips = new();
		private SimulationClockManager simulationClockManager;

		/// <summary>
		/// Gets the priority used to order this simulation system.
		/// </summary>
		public int Priority => SimulationPriorities.ShipMovement;

		private void Awake()
		{
			ServiceLocator.Register(this);
		}

		private void Start()
		{
			// Attempt to retrieve the simulation clock manager from the service locator.
			if (!ServiceLocator.TryGet(out this.simulationClockManager))
			{
				Debug.LogError("Simulation clock manager not found. MovementManager requires a simulation clock manager to function.");
				return;
			}

			this.simulationClockManager.RegisterSystem(this);
		}

		private void OnDestroy()
		{
			// Unregister from the simulation clock manager when this object is destroyed.
			if (this.simulationClockManager != null)
				this.simulationClockManager.UnregisterSystem(this);
		}

		/// <summary>
		/// Advances active travel and attempts eligible orbital insertion for the current simulation tick.
		/// </summary>
		/// <remarks>Insertion is first attempted in the tick that reaches the arrival radius. Pending insertion
		/// retries once on each subsequent tick; missing or inactive routes are removed.</remarks>
		/// <param name="tick">Authoritative simulation minutes and tick identity for this step.</param>
		public void Execute(in SimulationTick tick)
		{
			ulong tickSequence = tick.Sequence;
			// Process the movement of all registered ships for this simulation tick.
			MovementExecuteCore.Execute(
				this.activeShips,
				tick.TickMinutes,
				ship => ship == null || !ship.HasActiveRoute,
				ship => ship.IsAwaitingOrbitalInsertion,
				ship => ship.AttemptOrbitalInsertion(tickSequence),
				(ship, minutes) => ship.ProcessTravelTick(minutes));
		}

		/// <summary>
		/// Attempts to set the destination for a given ship.
		/// If the destination is accepted, the ship is added to the active ships list if not already present.
		/// If the destination is rejected (no factory or no free slot), the existing order is left unchanged.
		/// </summary>
		/// <param name="ship">The ship to set the destination for.</param>
		/// <param name="destination">The destination system body.</param>
		public void SetDestination(Ship ship, SystemBody destination)
		{
			// Validate the ship and destination before proceeding.
			if (ship == null || destination == null)
				return;

			bool accepted = ship.SetDestination(destination);

			// Only register the ship if the order was accepted and it is not already traveling.
			if (accepted && !this.activeShips.Contains(ship))
			{
				this.activeShips.Add(ship);
			}
		}
	}
}