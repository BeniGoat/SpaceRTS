using SpaceRTS.Models;
using SpaceRTS.Models.Components;
using SpaceRTS.Models.Interfaces;
using SpaceRTS.Simulation;
using SpaceRTS.Simulation.Enums;
using System;
using UnityEngine;

namespace SpaceRTS.Factories
{
	/// <summary>
	/// Coordinates ship creation and orbital placement for a single source body.
	/// Slot accounting and orbital transform behavior are delegated to focused collaborators.
	/// </summary>
	[RequireComponent(typeof(ShipOrbitController))]
	public class ShipFactory : MonoBehaviour
	{
		[SerializeField] private Ship shipPrefab;

		[SerializeField, Min(1)] private int minOrbitalSlots = 4;
		[SerializeField, Min(1)] private int maxOrbitalSlots = 16;
		[SerializeField, Min(0.01f)] private float bodyRadiusPerAdditionalSlot = 0.05f;
		[SerializeField, Min(0.1f)] private float shipPrefabScale = 0.25f;

		[Tooltip("Maximum successful orbital insertions per simulation tick. Zero means unlimited.")]
		[SerializeField, Min(0)] private int maxArrivalsPerTick = 0;

		private SystemBody sourceBody;
		private ShipOrbitController orbitController;
		private OrbitalSlotRegistry slotRegistry;
		private IOrbitalLayoutStrategy orbitalLayout;
		private ArrivalPlacementGate arrivalGate;

		/// <summary>
		/// Gets a value indicating whether there are available orbital slots.
		/// </summary>
		public bool HasOrbitalSlots => this.slotRegistry != null && this.slotRegistry.HasAvailableSlots;

		private void Start()
		{
			this.sourceBody = this.GetComponentInChildren<SystemBody>();
			if (this.sourceBody == null)
				return;

			// Initialize the orbital slot registry, arrival gate, and orbital layout strategy based on the source body's properties.
			int orbitalSlotCount = this.GetOrbitalSlotCount();
			this.slotRegistry = new OrbitalSlotRegistry(orbitalSlotCount);
			this.arrivalGate = new ArrivalPlacementGate(orbitalSlotCount, this.maxArrivalsPerTick);
			this.orbitalLayout = new CircularOrbitalLayout();

			// Initialize the orbit controller with the source body and layout strategy.
			this.orbitController = this.GetComponent<ShipOrbitController>();
			this.orbitController.Initialise(this.sourceBody, this.orbitalLayout);
		}

		/// <summary>
		/// Returns the <see cref="ShipFactory"/> associated with a given <see cref="SystemBody"/>,
		/// searching up the hierarchy if needed.
		/// </summary>
		/// <param name="body">The system body for which to find the associated ship factory.</param>
		/// <returns>The <see cref="ShipFactory"/> associated with the given system body, or null if none is found.</returns>
		public static ShipFactory GetForBody(SystemBody body)
		{
			if (body == null)			
				return null;			

			return body.GetComponentInParent<ShipFactory>(includeInactive: false);
		}

		/// <summary>
		/// Attempts to reserve an orbital slot for an incoming ship.
		/// </summary>
		/// <param name="reservation">The reserved orbital slot.</param>
		/// <returns>True if a slot was successfully reserved; otherwise, false.</returns>
		public bool TryReserveSlot(out OrbitalSlotReservation reservation)
		{
			if (this.slotRegistry == null)
			{
				reservation = OrbitalSlotReservation.None;
				return false;
			}

			return this.slotRegistry.TryReserve(out reservation);
		}

		/// <summary>
		/// Releases a previously reserved slot.
		/// </summary>
		/// <param name="reservation">The reserved orbital slot to release.</param>
		/// <returns>True if the reservation was successfully released; otherwise, false.</returns>
		public bool ReleaseReservation(OrbitalSlotReservation reservation)
		{
			return this.slotRegistry != null && this.slotRegistry.ReleaseReservation(reservation);
		}

		/// <summary>
		/// Frees a specific occupied slot when a ship departs.
		/// </summary>
		/// <param name="occupiedSlot">The occupied orbital slot to free.</param>
		/// <returns>True if the occupied slot was successfully freed; otherwise, false.</returns>
		public bool NotifyDeparture(OrbitalOccupiedSlot occupiedSlot)
		{
			return this.slotRegistry != null && this.slotRegistry.ReleaseOccupied(occupiedSlot);
		}

		/// <summary>
		/// Validates the occupied handle's issuing registry and current generation.
		/// </summary>
		/// <param name="occupiedSlot">The occupied orbital slot to validate.</param>
		/// <returns>True if the occupied slot is valid; otherwise, false.</returns>
		public bool IsOccupiedSlotValid(OrbitalOccupiedSlot occupiedSlot) =>
			this.slotRegistry != null && this.slotRegistry.IsValidOccupiedSlot(occupiedSlot);

		/// <summary>
		/// Determines whether the specified orbital slot reservation is valid in the current slot registry.
		/// </summary>
		/// <param name="reservation">The reservation to validate.</param>
		/// <returns><see langword="true"/> if a slot registry is available and the reservation is valid in that registry; otherwise,
		/// <see langword="false"/>.</returns>
		public bool IsReservationValid(OrbitalSlotReservation reservation) =>
			this.slotRegistry != null &&
			this.slotRegistry.IsValidReservation(reservation);

		/// <summary>Suspends insertion without cancelling existing reservations. Apply through simulation commands or events.</summary>
		public void SetArrivalSuspended(bool suspended)
		{
			if (this.arrivalGate == null)
				throw new InvalidOperationException("The factory must be initialized before changing arrival blockers.");
			this.arrivalGate.IsSuspended = suspended;
		}

		/// <summary>Marks a slot's insertion area obstructed without reserving or occupying the slot.</summary>
		public void SetArrivalSlotBlocked(int slotIndex, bool blocked)
		{
			if (this.arrivalGate == null)
				throw new InvalidOperationException("The factory must be initialized before changing arrival blockers.");
			this.arrivalGate.SetSlotBlocked(slotIndex, blocked);
		}

		/// <summary>
		/// Places the arriving ship, commits its reservation, and records complete orbital ownership before returning success.
		/// </summary>
		/// <param name="ship">The ship to place in the reserved slot.</param>
		/// <param name="reservation">The reserved orbital slot.</param>
		/// <param name="tickSequence">The sequence of the currently processed simulation tick.</param>
		/// <returns>An <see cref="ArrivalAttemptResult"/> indicating the outcome of the attempt to place the ship in the reserved slot.</returns>
		public ArrivalAttemptResult CommitReservedArrival(
			Ship ship,
			OrbitalSlotReservation reservation,
			ulong tickSequence)
		{
			if (ship == null)
				throw new ArgumentNullException(nameof(ship), "Ship cannot be null when committing a reserved arrival.");

			// Validate that the factory has the necessary components to place ships.
			if (this.sourceBody == null ||
				this.slotRegistry == null ||
				this.arrivalGate == null ||
				this.orbitController == null ||
				!this.orbitController.CanPlaceShips)
			{
				return ArrivalAttemptResult.DestinationUnavailable;
			}

			// Validate the reservation before committing it
			if (!this.IsReservationValid(reservation))
				return ArrivalAttemptResult.InvalidReservation;

			// Validate that the ship is in a state that allows it to commit to the reserved arrival
			ship.ValidateReservedArrival(this, reservation);

			// Check if the arrival gate is currently blocked for the reserved slot at this tick sequence
			if (this.arrivalGate.IsBlocked(reservation.SlotIndex, tickSequence))
				return ArrivalAttemptResult.RetryPending;

			// Store the ship's current transform state in case we need to revert
			Transform shipTransform = ship.transform;
			Transform previousParent = shipTransform.parent;
			shipTransform.GetLocalPositionAndRotation(
				out Vector3 previousPosition,
				out Quaternion previousRotation);
			Vector3 previousScale = shipTransform.localScale;
			bool isCommitted = false;
			bool capacityRecorded = false;
			OrbitalOccupiedSlot occupiedSlot = OrbitalOccupiedSlot.None;

			try
			{
				// Attempt to place the ship in the reserved orbital slot
				if (!this.orbitController.TryPlaceShip(
					ship,
					reservation.SlotIndex,
					this.slotRegistry.SlotCount,
					this.sourceBody.OrbitalRadius))
				{
					// Temporary blockers were checked before placement; dependency loss is terminal.
					return this.IsReservationValid(reservation)
						? ArrivalAttemptResult.DestinationUnavailable
						: ArrivalAttemptResult.InvalidReservation;
				}

				// Attempt to commit the reservation and mark the slot as occupied
				if (!this.slotRegistry.TryCommitReservation(reservation, out occupiedSlot))
					return ArrivalAttemptResult.InvalidReservation;				

				// Update the ship's state to reflect the successful arrival and placement
				this.arrivalGate.RecordSuccessfulArrival(tickSequence);
				capacityRecorded = true;
				ship.SetInOrbit(this, this.sourceBody, occupiedSlot);
				isCommitted = true;
				return ArrivalAttemptResult.Succeeded;
			}
			finally
			{
				// If the commit failed, restore the reservation and refund any recorded capacity
				if (!isCommitted)
				{
					if (capacityRecorded)
						this.arrivalGate.RefundSuccessfulArrival(tickSequence);
					this.slotRegistry.RestoreReservation(occupiedSlot, reservation);

					// If the ship's transform was modified, revert it to its previous state
					if (shipTransform != null)
					{
						shipTransform.SetParent(previousParent, worldPositionStays: false);
						shipTransform.SetLocalPositionAndRotation(
							previousPosition, previousRotation);
						shipTransform.localScale = previousScale;
					}
				}				
			}
		}

		/// <summary>
		/// Spawns a ship and places it in the next available orbit slot.
		/// </summary>
		public Ship GenerateShipInOrbit()
		{
			// Validate that the factory has the necessary components to place ships.
			if (this.slotRegistry == null || 
				this.sourceBody == null || 
				this.orbitController == null || 
				!this.slotRegistry.TryOccupyNext(out OrbitalOccupiedSlot committedSlot))
			{
				return null;
			}

			// Attempt to place the ship in the committed orbital slot
			Ship newShip = null;
			GameObject spawnedObject = null;
			bool succeeded = false;
			try
			{
				// Instantiate the ship prefab and attempt to place it in the committed orbital slot
				newShip = Instantiate(this.shipPrefab);
				spawnedObject = newShip.gameObject;
				if (!this.orbitController.TryPlaceShip(
					newShip,
					committedSlot.SlotIndex,
					this.slotRegistry.SlotCount,
					this.sourceBody.OrbitalRadius))
				{
					return null;
				}

				// Set the ship's scale and assign it to the source body and occupied slot.
				newShip.transform.localScale = this.shipPrefab.transform.localScale * this.shipPrefabScale;
				newShip.SetInOrbit(this, this.sourceBody, committedSlot);
				succeeded = true;
				return newShip;
			}
			finally
			{
				// If the placement or initialization failed, clean up by releasing the occupied slot and destroying the spawned ship.
				if (!succeeded)
				{
					// Clear ownership before releasing the slot so delayed OnDestroy cannot release a reused slot.
					if (newShip != null)
						newShip.ClearOrbitalOwnership();

					this.slotRegistry.ReleaseOccupied(committedSlot);

					// Destroy the spawned ship if it was created but not successfully placed or initialized.
					if (spawnedObject != null)
					{
						if (Application.isPlaying)
							Destroy(spawnedObject);
						else
							DestroyImmediate(spawnedObject);
					}
				}
			}
		}

		/// <summary>
		/// Calculates the number of orbital slots from the source body's world radius using the configured slot scaling and
		/// limits.
		/// </summary>
		/// <remarks>Additional slots are computed by dividing the world radius by the radius-per-slot value and
		/// rounding down to the nearest integer before applying bounds.</remarks>
		/// <returns>The orbital slot count, including additional slots from radius scaling, clamped between the minimum and maximum
		/// allowed slot counts.</returns>
		private int GetOrbitalSlotCount()
		{
			int additionalSlots = Mathf.FloorToInt(
				this.sourceBody.WorldRadius / this.bodyRadiusPerAdditionalSlot);

			return Mathf.Clamp(
				this.minOrbitalSlots + additionalSlots,
				this.minOrbitalSlots,
				this.maxOrbitalSlots);
		}
	}
}
