using System;
using SpaceRTS.Models.Enums;

namespace SpaceRTS.Models
{
	/// <summary>
	/// Maintains explicit state for orbital slots and provides validated transitions
	/// between free, reserved, and occupied states.
	/// </summary>
	public sealed class OrbitalSlotRegistry
	{
		/// <summary>
		/// Array of slot states representing the current state of each orbital slot.
		/// </summary>
		private readonly SlotState[] slots;

		/// <summary>
		/// Contains the ownership tokens associated with the instance.
		/// </summary>
		private readonly ulong[] ownershipTokens;

		/// <summary>
		/// Represents the next ownership token to assign.
		/// </summary>
		private ulong nextOwnershipToken;

		/// <summary>
		/// Initialises a new instance of the <see cref="OrbitalSlotRegistry"/> class with the specified number of slots.
		/// </summary>
		/// <param name="slotCount">The number of orbital slots to manage.</param>
		/// <exception cref="ArgumentOutOfRangeException">Thrown if <paramref name="slotCount"/> is less than or equal to zero.</exception>
		public OrbitalSlotRegistry(int slotCount)
		{
			if (slotCount <= 0)
				throw new ArgumentOutOfRangeException(nameof(slotCount));

			// Zero tokens represent free slots; generations are never reused.
			this.slots = new SlotState[slotCount];
			this.ownershipTokens = new ulong[slotCount];
		}
		
		/// <summary>
		/// Gets the total number of orbital slots managed by this registry.
		/// </summary>
		public int SlotCount => this.slots.Length;

		/// <summary>
		/// Gets the number of currently occupied orbital slots.
		/// </summary>
		public int OccupiedCount { get; private set; }

		/// <summary>
		/// Gets the number of currently reserved orbital slots.
		/// </summary>
		public int ReservedCount { get; private set; }

		/// <summary>
		/// Gets the total number of committed (occupied + reserved) orbital slots.
		/// </summary>
		public int CommittedCount => this.OccupiedCount + this.ReservedCount;

		/// <summary>
		/// Gets a value indicating whether there are available (free) orbital slots.
		/// </summary>
		public bool HasAvailableSlots => this.CommittedCount < this.SlotCount;

		/// <summary>
		/// Attempts to reserve an available orbital slot.
		/// </summary>
		/// <param name="reservation">When this method returns, contains the reservation handle if the reservation was successful; otherwise, <see cref="OrbitalSlotReservation.None"/>.</param>
		/// <returns><c>true</c> if a slot was successfully reserved; otherwise, <c>false</c>.</returns>
		public bool TryReserve(out OrbitalSlotReservation reservation)
		{
			for (int i = 0; i < this.slots.Length; i++)
			{
				if (this.slots[i] != SlotState.Free)				
					continue;

				// Reserve the slot and generate a unique token for this reservation
				ulong token = checked(this.nextOwnershipToken + 1UL);
				this.nextOwnershipToken = token;
				this.slots[i] = SlotState.Reserved;
				this.ownershipTokens[i] = token;
				this.ReservedCount++;
				reservation = new OrbitalSlotReservation(this, i, token);
				return true;
			}

			reservation = OrbitalSlotReservation.None;
			return false;
		}

		/// <summary>
		/// Releases a previously reserved orbital slot.
		/// </summary>
		/// <param name="reservation">The reservation handle to release.</param>
		/// <returns><c>true</c> if the reservation was successfully released; otherwise, <c>false</c>.</returns>
		public bool ReleaseReservation(OrbitalSlotReservation reservation)
		{
			// Validate the reservation before releasing it
			if (!this.IsValidReservation(reservation))			
				return false;

			// Release the reservation and mark the slot as free
			this.slots[reservation.SlotIndex] = SlotState.Free;
			this.ownershipTokens[reservation.SlotIndex] = 0;
			this.ReservedCount--;
			return true;
		}

		/// <summary>
		/// Commits a valid orbital slot reservation and marks the slot as occupied.
		/// </summary>
		/// <remarks>If the reservation is invalid, no slot state or counters are changed.</remarks>
		/// <param name="reservation">Reservation to commit.</param>
		/// <param name="occupiedSlot">When this method returns <see langword="true"/>, contains the occupied slot created from the reservation;
		/// otherwise, <see cref="OrbitalOccupiedSlot.None"/>.</param>
		/// <returns><see langword="true"/> if the reservation is valid and is committed; otherwise, <see langword="false"/>.</returns>
		public bool TryCommitReservation(
			OrbitalSlotReservation reservation,
			out OrbitalOccupiedSlot occupiedSlot)
		{
			// Validate the reservation before committing it
			if (!this.IsValidReservation(reservation))
			{
				occupiedSlot = OrbitalOccupiedSlot.None;
				return false;
			}

			// Commit the reservation and mark the slot as occupied
			this.slots[reservation.SlotIndex] = SlotState.Occupied;
			this.ReservedCount--;
			this.OccupiedCount++;
			occupiedSlot = new OrbitalOccupiedSlot(this, reservation.SlotIndex, reservation.Token);
			return true;
		}

		/// <summary>
		/// Restores the original reservation when an arrival fails after registry commitment.
		/// </summary>
		/// <param name="occupiedSlot">The occupancy created by the failed transaction.</param>
		/// <param name="reservation">The original reservation to restore.</param>
		/// <returns>True if the exact ownership generation was restored; otherwise, false.</returns>
		internal bool RestoreReservation(OrbitalOccupiedSlot occupiedSlot, OrbitalSlotReservation reservation)
		{
			// Validate the occupied slot and reservation before restoring it
			if (!this.IsValidOccupiedSlot(occupiedSlot) ||
				!ReferenceEquals(reservation.Registry, this) ||
				reservation.SlotIndex != occupiedSlot.SlotIndex || 
				reservation.Token != occupiedSlot.Token)
				return false;

			// Restore the reservation and mark the slot as reserved
			this.slots[occupiedSlot.SlotIndex] = SlotState.Reserved;
			this.OccupiedCount--;
			this.ReservedCount++;
			return true;
		}

		/// <summary>
		/// Attempts to reserve and commit the next available orbital slot in a single operation.
		/// </summary>
		/// <param name="occupiedSlot">When this method returns <see langword="true"/>, contains the occupied slot created from the reservation;
		/// otherwise, <see cref="OrbitalOccupiedSlot.None"/>.</param>
		/// <returns><see langword="true"/> if a slot was successfully reserved and committed; otherwise, <see langword="false"/>.</returns>
		public bool TryOccupyNext(out OrbitalOccupiedSlot occupiedSlot)
		{
			// Attempt to reserve the next available slot
			if (!this.TryReserve(out OrbitalSlotReservation reservation))
			{
				occupiedSlot = OrbitalOccupiedSlot.None;
				return false;
			}

			// Commit the reservation and mark the slot as occupied
			return this.TryCommitReservation(reservation, out occupiedSlot);
		}

		/// <summary>
		/// Releases a previously occupied orbital slot.
		/// </summary>
		/// <param name="occupiedSlot">The occupied slot to release.</param>
		/// <returns><c>true</c> if the occupied slot was successfully released; otherwise, <c>false</c>.</returns>
		public bool ReleaseOccupied(OrbitalOccupiedSlot occupiedSlot)
		{
			// Validate the occupied slot before releasing it
			if (!this.IsValidOccupiedSlot(occupiedSlot))
				return false;

			// Release the occupied slot and mark it as free
			this.slots[occupiedSlot.SlotIndex] = SlotState.Free;
			this.ownershipTokens[occupiedSlot.SlotIndex] = 0;
			this.OccupiedCount--;
			return true;
		}

		/// <summary>
		/// Validates whether the provided reservation is valid for the current state of the registry.
		/// </summary>
		/// <param name="reservation">The reservation to validate.</param>
		/// <returns><c>true</c> if the reservation is valid; otherwise, <c>false</c>.</returns>
		public bool IsValidReservation(OrbitalSlotReservation reservation)
			=> reservation.IsValid && ReferenceEquals(reservation.Registry, this)
			&& this.IsValidSlotIndex(reservation.SlotIndex)
			&& this.slots[reservation.SlotIndex] == SlotState.Reserved
			&& this.ownershipTokens[reservation.SlotIndex] == reservation.Token;

		/// <summary>Checks owning registry, occupied state, and generation to reject stale handles.</summary>
		public bool IsValidOccupiedSlot(OrbitalOccupiedSlot occupiedSlot)
			=> occupiedSlot.IsValid && ReferenceEquals(occupiedSlot.Registry, this)
			&& this.IsValidSlotIndex(occupiedSlot.SlotIndex)
			&& this.slots[occupiedSlot.SlotIndex] == SlotState.Occupied
			&& this.ownershipTokens[occupiedSlot.SlotIndex] == occupiedSlot.Token;

		/// <summary>
		/// Determines whether a slot index is within the bounds of the slots collection.
		/// </summary>
		/// <param name="slotIndex">The zero-based index of the slot to validate.</param>
		/// <returns><see langword="true"/> if <paramref name="slotIndex"/> is greater than or equal to 0 and less than the number of
		/// slots; otherwise, <see langword="false"/>.</returns>
		private bool IsValidSlotIndex(int slotIndex) => slotIndex >= 0 && slotIndex < this.slots.Length;
	}

	/// <summary>
	/// Runtime reservation handle minted by its owning registry. Not a persistence identifier.
	/// </summary>
	public readonly struct OrbitalSlotReservation
	{
		/// <summary>
		/// Represents a reservation that does not refer to any valid orbital slot.
		/// </summary>
		public static OrbitalSlotReservation None => default;

		/// <summary>
		/// Creates a reservation capability for a registry and generation.
		/// </summary>
		/// <param name="registry">The issuing registry.</param>
		/// <param name="slotIndex">Zero-based index of the orbital slot to reserve.</param>
		/// <param name="token">Token that identifies the reservation.</param>
		internal OrbitalSlotReservation(OrbitalSlotRegistry registry, int slotIndex, ulong token)
		{
			this.Registry = registry;
			this.SlotIndex = slotIndex;
			this.Token = token;
		}

		public int SlotIndex { get; }

		public ulong Token { get; }

		internal OrbitalSlotRegistry Registry { get; }

		/// <summary>
		/// Gets whether this is an initialized handle. Current ownership must be validated by its registry.
		/// </summary>
		public bool IsValid => this.Registry != null && this.SlotIndex >= 0 && this.Token > 0;
	}

	/// <summary>
	/// Runtime occupied-slot handle bound to its issuing registry and ownership generation.
	/// </summary>
	public readonly struct OrbitalOccupiedSlot
	{
		public static OrbitalOccupiedSlot None => default;

		/// <summary>
		/// Creates an occupied-slot capability for a registry and generation.
		/// </summary>
		/// <param name="registry">The issuing registry.</param>
		/// <param name="slotIndex">Zero-based index of the orbital slot to occupy.</param>
		/// <param name="token">The generation of this ownership.</param>
		internal OrbitalOccupiedSlot(OrbitalSlotRegistry registry, int slotIndex, ulong token)
		{
			this.Registry = registry;
			this.SlotIndex = slotIndex;
			this.Token = token;
		}

		public int SlotIndex { get; }

		public ulong Token { get; }

		internal OrbitalSlotRegistry Registry { get; }

		/// <summary>
		/// Gets whether this is an initialized handle. Current ownership must be validated by its registry.
		/// </summary>
		public bool IsValid => this.Registry != null && this.SlotIndex >= 0 && this.Token > 0;
	}
}
