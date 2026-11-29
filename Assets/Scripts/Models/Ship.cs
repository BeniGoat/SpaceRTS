using SpaceRTS.Factories;
using SpaceRTS.Models.Components;
using SpaceRTS.Models.Interfaces;
using SpaceRTS.Simulation.State;
using UnityEngine;

namespace SpaceRTS.Models
{
	/// <summary>
	/// Represents a ship in the game, which can be selected, moved to a destination system body, and visualized via a dedicated pathfinder component.
	/// </summary>
	[RequireComponent(typeof(SelectableComponent))]
	[RequireComponent(typeof(ShipPathFinder))]
	public class Ship : MonoBehaviour
	{
		/// <summary>
		/// Movement travel speed expressed in world units per simulation minute.
		/// </summary>
		[SerializeField] private float travelSpeedUnitsPerSimulationMinute = 5f / 60f;

		/// <summary>
		/// Yaw offset, in degrees, applied to the facing direction while traveling.
		/// </summary>
		[SerializeField] private float travelFacingYawOffsetDegrees = 0f;

		private ISelectable selectable;
		private ShipPathFinder pathFinder;
		private SystemBody destinationBody;

		/// <summary>
		/// Tracks the factory at which this ship currently has a reserved destination slot.
		/// </summary>
		private ShipFactory destinationFactory;

		/// <summary>
		/// Reservation handle for the destination slot while the ship is in transit.
		/// </summary>
		private OrbitalSlotReservation destinationReservation;

		/// <summary>
		/// Occupied slot handle for the ship's current orbit location.
		/// </summary>
		private OrbitalOccupiedSlot occupiedSlot;

		/// <summary>
		/// Represents the ship's current travel state.
		/// </summary>
		private ShipTravelState travelState;

		/// <summary>
		/// Gets or sets the current system body where the ship is located.
		/// </summary>
		public SystemBody CurrentSystemBody { get; set; }

		/// <summary>
		/// Gets a value indicating whether the ship has arrived at its destination system body.
		/// </summary>
		internal bool HasArrived => this.travelState?.HasArrived ?? false;

		private void Awake()
		{
			this.selectable = this.GetComponent<SelectableComponent>();
			this.pathFinder = this.GetComponent<ShipPathFinder>();
			this.selectable.ConfigureSelectionOutline(1f);
		}

		/// <summary>
		/// Attempts to set the destination system body for the ship.
		/// A valid destination reserves a specific slot at the target factory.
		/// </summary>
		/// <param name="target">The target system body to set as the destination.</param>
		/// <returns>True if the destination was successfully set; otherwise, false.</returns>
		public bool SetDestination(SystemBody target)
		{
			if (target == null || target == this.CurrentSystemBody)
				return false;

			// Reserve a slot at the target factory for the ship's arrival.
			ShipFactory targetFactory = ShipFactory.GetForBody(target);
			if (targetFactory == null || !targetFactory.TryReserveSlot(out OrbitalSlotReservation targetReservation))
				return false;

			// Create a new travel state for the ship, starting from its current position and moving toward the target position.
			ShipTravelState nextTravelState = new(
				this.travelState?.Position ?? this.transform.position,
				target.transform.position,
				this.travelSpeedUnitsPerSimulationMinute,
				target.OrbitalRadius);

			// Release the current occupied slot if the ship is already in orbit.
			if (this.occupiedSlot.IsValid)
			{
				ShipFactory sourceFactory = ShipFactory.GetForBody(this.CurrentSystemBody);
				if (sourceFactory == null || !sourceFactory.NotifyDeparture(this.occupiedSlot))
				{
					targetFactory.ReleaseReservation(targetReservation);
					return false;
				}

				this.occupiedSlot = OrbitalOccupiedSlot.None;
				this.transform.SetParent(null, worldPositionStays: true);
			}

			// Replace previous destination reservation only after the new reservation is secured.
			if (this.destinationFactory != null && this.destinationReservation.IsValid)
			{
				this.destinationFactory.ReleaseReservation(this.destinationReservation);
			}

			this.destinationBody = target;
			this.destinationFactory = targetFactory;
			this.destinationReservation = targetReservation;

			// Update the ship's travel state to begin moving toward the new destination.
			this.travelState = nextTravelState;
			this.pathFinder.ShowPath(target.transform);
			return true;
		}

		/// <summary>
		/// Commits the reserved destination slot and places the ship in orbit.
		/// </summary>
		/// <returns><c>true</c> if the travel was successfully completed; otherwise, <c>false</c>.</returns>
		internal bool CompleteTravel()
		{
			if (this.destinationFactory == null || !this.destinationReservation.IsValid)			
				return false;

			// Commit the reserved slot at the destination factory.
			// If the commit fails, keep the route context and continue trying on later frames.
			if (!this.destinationFactory.CommitReservedArrival(
				this,
				this.destinationReservation,
				out OrbitalOccupiedSlot committedSlot))
			{
				// Remain arrived and retry completion on the next tick.
				return false;
			}

			this.occupiedSlot = committedSlot;
			this.destinationFactory = null;
			this.destinationReservation = OrbitalSlotReservation.None;
			this.destinationBody = null;
			this.travelState = null;
			this.pathFinder.HidePath();
			return true;
		}

		/// <summary>
		/// Processes the ship's travel for a given simulation tick. Advances travel toward the current destination body,
		/// updates orientation and path visualization, and marks arrival when within the destination orbital radius.
		/// </summary>
		/// <remarks>Returns immediately when no destination body is set.</remarks>
		/// <param name="tickMinutes">The time step for this simulation tick, in minutes.</param>
		internal void ProcessTravelTick(long tickMinutes)
		{
			if (this.travelState == null || this.destinationBody == null)
				return;

			Vector3 previousPosition = this.travelState.Position;

			// Advance the travel state based on the elapsed simulation time.
			this.travelState.Advance(tickMinutes);

			// Update the ship's position and orientation based on the new travel state, and check for arrival at the destination.
			Vector3 direction = this.travelState.Position - previousPosition;
			this.transform.position = this.travelState.Position;

			// Update the ship's facing direction to look toward the travel direction, applying the yaw offset.
			if (direction.sqrMagnitude > 0f)
			{
				this.transform.rotation =
					Quaternion.LookRotation(direction) *
					Quaternion.Euler(0f, this.travelFacingYawOffsetDegrees, 0f);
			}
		}

		/// <summary>
		/// Marks this ship as occupying a specific orbit slot.
		/// </summary>
		/// <param name="slot">The orbital slot to occupy.</param>
		internal void SetInOrbit(OrbitalOccupiedSlot slot) => this.occupiedSlot = slot;
	}
}
