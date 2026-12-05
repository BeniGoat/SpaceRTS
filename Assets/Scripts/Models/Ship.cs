using System;
using SpaceRTS.Factories;
using SpaceRTS.Models.Components;
using SpaceRTS.Models.Interfaces;
using SpaceRTS.Simulation.Enums;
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

		/// <summary>
		/// Provides pathfinding services for ship navigation.
		/// </summary>
		private ShipPathFinder pathFinder;

		/// <summary>
		/// Represents the destination system body.
		/// </summary>
		private SystemBody destinationBody;

		/// <summary>
		/// Tracks the factory at which this ship currently has a reserved destination slot.
		/// </summary>
		private ShipFactory destinationFactory;

		/// <summary>
		/// Reservation handle for the destination slot while the ship is in transit.
		/// Defaults to <see cref="OrbitalSlotReservation.None"/> when no reservation is active.
		/// </summary>
		private OrbitalSlotReservation destinationReservation = OrbitalSlotReservation.None;

		/// <summary>
		/// Occupied slot handle for the ship's current orbit location.
		/// Defaults to <see cref="OrbitalOccupiedSlot.None"/> when the ship is not in orbit.
		/// </summary>
		private OrbitalOccupiedSlot occupiedSlot = OrbitalOccupiedSlot.None;

		/// <summary>
		/// Ship factory currently marked as occupied.
		/// </summary>
		private ShipFactory occupiedFactory;

		/// <summary>
		/// Selects lifecycle behavior independently of the travel leg's movement data.
		/// </summary>
		private ShipRoutePhase routePhase = ShipRoutePhase.Idle;

		/// <summary>
		/// Cached fallback position from travel or placement, retained after a route ends.
		/// </summary>
		/// <remarks>Used only when no active travel or occupied body supplies an authoritative position.</remarks>
		private Vector3 lastPosition;

		/// <summary>
		/// Represents the ship's current travel state.
		/// </summary>
		private ShipTravelState travelState;

		/// <summary>
		/// Gets the system body whose orbital slot the ship currently occupies.
		/// </summary>
		public SystemBody CurrentSystemBody { get; private set; }

		/// <summary>
		/// Gets the route lifecycle phase. Idle means no active route, not necessarily successful arrival.
		/// </summary>
		public ShipRoutePhase RoutePhase => this.routePhase;

		/// <summary>
		/// Gets a value indicating whether the ship currently has an active route.
		/// </summary>
		public bool HasActiveRoute => this.routePhase != ShipRoutePhase.Idle;

		/// <summary>
		/// Gets route progress, or null when no route is active.
		/// </summary>
		public float? TravelProgress => this.travelState?.Progress;

		/// <summary>
		/// Gets estimated simulation minutes to the current target center, excluding orbital insertion delays.
		/// </summary>
		public double? EstimatedTravelMinutes => this.travelState?.EstimatedRemainingMinutes;

		/// <summary>
		/// Gets the historical outcome of the most recent route. It remains unchanged while a new route runs.
		/// </summary>
		/// <remarks>This is not ship-lifetime status; destroying an idle ship does not end another route.</remarks>
		public RouteTerminationReason LastTerminationReason { get; private set; }

		/// <summary>
		/// Gets a value indicating whether the ship is awaiting orbital insertion at its destination system body.
		/// </summary>
		internal bool IsAwaitingOrbitalInsertion => this.routePhase == ShipRoutePhase.AwaitingOrbitalInsertion;

		private void Awake()
		{
			// Initialize the ship's last known position to its current transform position.
			this.lastPosition = this.transform.position;

			// Configure the selection outline for the ship's selectable component.
			this.selectable = this.GetComponent<SelectableComponent>();
			this.selectable.ConfigureSelectionOutline(1f);

			this.pathFinder = this.GetComponent<ShipPathFinder>();
		}

		private void OnDestroy()
		{
			// If the ship is destroyed while in transit, terminate the route and release any reserved slots.
			this.TerminateRoute(RouteTerminationReason.ShipDestroyed);

			// If the ship is destroyed while occupying a slot, notify the occupied factory of departure.
			ShipFactory factory = this.occupiedFactory;
			OrbitalOccupiedSlot slot = this.occupiedSlot;
			this.ClearOrbitalOwnership();

			// Notify the factory of departure if the ship was occupying a valid slot.
			if (factory != null && slot.IsValid)
				factory.NotifyDeparture(slot);
		}

		/// <summary>
		/// Attempts to set the destination system body for the ship.
		/// A valid destination reserves a specific slot at the target factory.
		/// </summary>
		/// <remarks>Orbital departure uses the source body's simulation center. The destination center is refreshed each tick.</remarks>
		/// <param name="target">The target system body to set as the destination.</param>
		/// <returns>True if the destination was successfully set; otherwise, false.</returns>
		public bool SetDestination(SystemBody target)
		{
			// Validate the target system body before proceeding.
			// If the target is null or the same as the current system body, return false.
			if (target == null || target == this.CurrentSystemBody || target.OrbitalState == null)
				return false;

			// Attempt to retrieve the ship factory associated with the target system body.
			// If no factory is found, return false.
			ShipFactory targetFactory = ShipFactory.GetForBody(target);
			if (targetFactory == null)
				return false;

			if (this.occupiedSlot.IsValid &&
				(this.CurrentSystemBody == null || this.CurrentSystemBody.OrbitalState == null))
				return false;

			Vector3 startingPosition = this.GetTravelStartingPosition();

			// Create a new travel state for the ship, starting from its current position and moving toward the target position.
			ShipTravelState nextTravelState = new(
				startingPosition,
				target.SimulationPosition,
				this.travelSpeedUnitsPerSimulationMinute,
				target.OrbitalRadius);

			// Attempt to reserve a slot at the target factory for the ship's arrival.
			if (!targetFactory.TryReserveSlot(out OrbitalSlotReservation reservation))
				return false;

			// Release source occupancy only after securing the destination reservation.
			if (!this.TryDepartCurrentOrbit())
			{
				// Failed departure leaves source ownership intact; release only the new reservation.
				targetFactory.ReleaseReservation(reservation);
				return false;
			}

			// The replacement reservation is secured before ending the old route.
			this.TerminateRoute(RouteTerminationReason.Superseded);
			this.BeginReservedTravel(target, targetFactory, reservation, nextTravelState);
			return true;
		}

		/// <summary>
		/// Resolves the authoritative origin for a new route without changing ownership.
		/// </summary>
		/// <returns>The current travel position, occupied body's center, or retained position after route termination.</returns>
		private Vector3 GetTravelStartingPosition()
		{
			// Retargeting preserves the position already owned by the active travel state.
			if (this.travelState != null)
				return this.travelState.Position;

			// Occupied ships depart from the body's center rather than their visual slot.
			if (this.occupiedSlot.IsValid)
				return this.CurrentSystemBody.SimulationPosition;

			return this.lastPosition;
		}

		/// <summary>
		/// Releases source occupancy and detaches presentation after the destination reservation is secured.
		/// </summary>
		/// <returns>True when no departure is required or source occupancy is successfully released.</returns>
		private bool TryDepartCurrentOrbit()
		{
			// In-flight or unoccupied ships have no source slot to release.
			if (!this.occupiedSlot.IsValid)
				return true;

			// Failed release must preserve source ownership for the caller to reject the order.
			if (this.occupiedFactory == null || !this.occupiedFactory.NotifyDeparture(this.occupiedSlot))
				return false;

			this.occupiedSlot = OrbitalOccupiedSlot.None;
			this.occupiedFactory = null;
			this.transform.SetParent(null, worldPositionStays: true);
			return true;
		}

		/// <summary>
		/// Initializes an accepted route after source departure and previous-route termination.
		/// </summary>
		/// <param name="target">The new destination body.</param>
		/// <param name="targetFactory">The factory holding the new reservation.</param>
		/// <param name="reservation">The secured destination reservation.</param>
		/// <param name="nextTravelState">The prepared authoritative travel state.</param>
		private void BeginReservedTravel(SystemBody target, ShipFactory targetFactory,
			OrbitalSlotReservation reservation, ShipTravelState nextTravelState)
		{
			// Clear the current system body reference and update the last known position to the starting position.
			this.CurrentSystemBody = null;
			this.lastPosition = nextTravelState.Position;
			this.transform.position = nextTravelState.Position;

			// Update the ship's destination fields and travel state to reflect the new route.
			this.destinationBody = target;
			this.destinationFactory = targetFactory;
			this.destinationReservation = reservation;
			this.travelState = nextTravelState;

			// Reaching the radius allows insertion attempts; it does not establish occupancy.
			this.routePhase = nextTravelState.HasReachedArrivalRadius
				? ShipRoutePhase.AwaitingOrbitalInsertion
				: ShipRoutePhase.Travelling;

			// Visualize the path to the destination using the ship's pathfinder component.
			this.pathFinder.ShowPath(target.transform);
		}

		/// <summary>
		/// Attempts orbital insertion and handles terminal route outcomes without conflating success with route removal.
		/// </summary>
		/// <param name="tickSequence">Simulation tick sequence used when committing the reserved arrival attempt.</param>
		/// <returns>The insertion outcome, or NotAttempted when the route is not awaiting insertion.</returns>
		/// <exception cref="InvalidOperationException">Thrown when the arrival attempt returns an unexpected result value.</exception>
		internal ArrivalAttemptResult AttemptOrbitalInsertion(ulong tickSequence)
		{
			if (!this.IsAwaitingOrbitalInsertion)
				return ArrivalAttemptResult.NotAttempted;

			// If the destination body or factory is missing, terminate the route as unavailable.
			if (this.destinationBody == null || this.destinationFactory == null)
			{
				this.TerminateRoute(RouteTerminationReason.DestinationUnavailable);
				return ArrivalAttemptResult.DestinationUnavailable;
			}

			this.travelState.UpdateDestination(this.destinationBody.SimulationPosition);
			if (!this.travelState.HasReachedArrivalRadius)
			{
				this.routePhase = ShipRoutePhase.Travelling;
				return ArrivalAttemptResult.NotAttempted;
			}

			// The factory returns success only after recording occupancy and finishing the route.
			ArrivalAttemptResult result = this.destinationFactory.CommitReservedArrival(
				this,
				this.destinationReservation,
				tickSequence);

			switch (result)
			{
				// The ship successfully arrived and was placed in orbit.
				case ArrivalAttemptResult.Succeeded:
				// The ship's arrival is pending due to a temporary condition; it should be retried in the next tick.
				case ArrivalAttemptResult.RetryPending:
					return result;

				// The destination is unavailable, so the route is terminated.
				case ArrivalAttemptResult.DestinationUnavailable:
					this.TerminateRoute(RouteTerminationReason.DestinationUnavailable);
					return result;

				// The reservation is invalid, so the route is terminated.
				case ArrivalAttemptResult.InvalidReservation:
					Debug.LogWarning("Arrival failed: invalid destination reservation.", this);
					this.TerminateRoute(RouteTerminationReason.InvalidReservation);
					return result;

				// No arrival attempt has been made, which is unexpected in this context.
				default:
					throw new InvalidOperationException(
						$"Unexpected arrival result: {result}.");
			}
		}

		/// <summary>
		/// Advances authoritative travel toward the current destination center and applies its pose for presentation.
		/// </summary>
		/// <remarks>Reaching the radius changes the phase to awaiting insertion; it does not commit a slot.</remarks>
		/// <param name="tickMinutes">The time step for this simulation tick, in minutes.</param>
		internal void ProcessTravelTick(long tickMinutes)
		{
			// Pending insertion must also reevaluate the moving destination before attempting placement.
			if (!this.HasActiveRoute)
				return;

			// If the destination body or factory is missing, terminate the route as unavailable.
			if (this.destinationBody == null || this.destinationFactory == null)
			{
				this.TerminateRoute(RouteTerminationReason.DestinationUnavailable);
				return;
			}

			// If the destination reservation is no longer valid, terminate the route as an invalid reservation.
			if (!this.destinationFactory.IsReservationValid(this.destinationReservation))
			{
				this.TerminateRoute(RouteTerminationReason.InvalidReservation);
				return;
			}

			Vector3 previousPosition = this.travelState.Position;
			this.travelState.UpdateDestination(this.destinationBody.SimulationPosition);

			// Advance the travel state based on the elapsed simulation time.
			this.travelState.Advance(tickMinutes);

			// Update the ship's position to the new travel state position.
			this.lastPosition = this.travelState.Position;
			this.transform.position = this.lastPosition;

			// Update the ship's facing direction to look toward the travel direction, applying the yaw offset.
			Vector3 direction = this.lastPosition - previousPosition;
			if (direction.sqrMagnitude > 0f)
			{
				this.transform.rotation =
					Quaternion.LookRotation(direction) *
					Quaternion.Euler(0f, this.travelFacingYawOffsetDegrees, 0f);
			}

			// Check if the ship has reached the arrival radius and update the route state accordingly.
			this.routePhase = this.travelState.HasReachedArrivalRadius
				? ShipRoutePhase.AwaitingOrbitalInsertion
				: ShipRoutePhase.Travelling;
		}

		/// <summary>
		/// Cancels the current travel route.
		/// </summary>
		public void CancelTravel() =>
			this.TerminateRoute(RouteTerminationReason.Cancelled);

		/// <summary>
		/// Terminates the current route, preserves the latest travel position when needed, resets route-related state, and
		/// releases destination resources.
		/// </summary>
		/// <remarks>Ownership fields are cleared before releasing external reservations. If termination is not due to
		/// arrival, the current travel position is applied before state reset.</remarks>
		/// <param name="reason">The reason for ending the active route.</param>
		/// <param name="hidePath">Whether to hide the path, unless already hidden before ownership assignment.</param>
		private void TerminateRoute(RouteTerminationReason reason, bool hidePath = true)
		{
			// If the ship has no active route, there is nothing to terminate.
			if (!this.HasActiveRoute)
				return;

			// If the route is being terminated for a reason other than arrival,
			// preserve the last known position from the travel state.
			if (reason != RouteTerminationReason.Arrived && this.travelState != null)
			{
				this.lastPosition = this.travelState.Position;
				this.transform.position = this.lastPosition;
			}

			// Cache the factory and reservation before clearing ownership fields, so they can be released after state reset.
			ShipFactory factory = this.destinationFactory;
			OrbitalSlotReservation reservation = this.destinationReservation;

			// Clear/reset fields before releasing external resources to avoid potential re-entrancy issues.
			this.destinationFactory = null;
			this.destinationReservation = OrbitalSlotReservation.None;
			this.destinationBody = null;
			this.travelState = null;
			this.routePhase = ShipRoutePhase.Idle;

			// Record the reason for route termination for external reference.
			this.LastTerminationReason = reason;

			// Release the reserved destination slot if it is still valid and the factory is available.
			if (factory != null && reservation.IsValid)
				factory.ReleaseReservation(reservation);

			// Hide the pathfinder visualization when the route is terminated.
			if (hidePath && this.pathFinder != null)
				this.pathFinder.HidePath();
		}

		/// <summary>
		/// Records orbital ownership and completes an active route after successful placement and commitment.
		/// </summary>
		/// <param name="factory">The factory that owns the committed slot.</param>
		/// <param name="body">The system body at which the ship is placed.</param>
		/// <param name="slot">Orbital slot to assign as occupied.</param>
		internal void SetInOrbit(ShipFactory factory, SystemBody body, OrbitalOccupiedSlot slot)
		{
			if (factory == null)
				throw new ArgumentNullException(nameof(factory));
			if (body == null)
				throw new ArgumentNullException(nameof(body));
			if (!factory.IsOccupiedSlotValid(slot))
				throw new InvalidOperationException("The occupied slot is stale or belongs to a different factory registry.");

			// Complete fallible presentation work before changing ownership or consuming the route.
			Vector3 placedPosition = this.transform.position;
			if (this.HasActiveRoute && this.pathFinder != null)
				this.pathFinder.HidePath();

			this.CurrentSystemBody = body;
			this.occupiedSlot = slot;
			this.occupiedFactory = factory;
			this.lastPosition = placedPosition;

			// The destination reservation has become occupancy; do not release it during route cleanup.
			this.destinationReservation = OrbitalSlotReservation.None;
			this.TerminateRoute(RouteTerminationReason.Arrived, hidePath: false);
		}

		/// <summary>Rejects arrival calls that would replace existing ownership or a different active reservation.</summary>
		internal void ValidateReservedArrival(ShipFactory factory, OrbitalSlotReservation reservation)
		{
			if (this.occupiedSlot.IsValid)
				throw new InvalidOperationException("An orbiting ship must depart before accepting another occupied slot.");

			if (this.HasActiveRoute &&
				(!this.IsAwaitingOrbitalInsertion || this.destinationFactory != factory ||
				!this.destinationReservation.Equals(reservation)))
			{
				throw new InvalidOperationException("The arrival must match the ship's pending destination reservation.");
			}
		}

		/// <summary>
		/// Clears local ownership before destruction or rollback. The caller releases the registry slot.
		/// </summary>
		internal void ClearOrbitalOwnership()
		{
			this.occupiedFactory = null;
			this.occupiedSlot = OrbitalOccupiedSlot.None;
			this.CurrentSystemBody = null;
		}
	}
}
