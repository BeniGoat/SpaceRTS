using System;

namespace SpaceRTS.Simulation
{
	/// <summary>
	/// Controls temporary orbital-insertion blockers independently of slot ownership.
	/// </summary>
	public sealed class ArrivalPlacementGate
	{
		private readonly bool[] blockedSlots;
		private readonly int maxArrivalsPerTick;
		private ulong tickSequence;
		private int successfulArrivals;

		/// <summary>
		/// Gets or sets a value indicating whether the instance is suspended.
		/// </summary>
		public bool IsSuspended { get; set; }

		/// <summary>
		/// Initializes a new instance of the <see cref="ArrivalPlacementGate"/> class.
		/// </summary>
		/// <param name="slotCount">Number of orbital insertion areas.</param>
		/// <param name="maxArrivalsPerTick">Successful arrivals allowed per tick; zero means unlimited.</param>
		public ArrivalPlacementGate(int slotCount, int maxArrivalsPerTick = 0)
		{
			if (slotCount <= 0)
				throw new ArgumentOutOfRangeException(nameof(slotCount));
			if (maxArrivalsPerTick < 0)
				throw new ArgumentOutOfRangeException(nameof(maxArrivalsPerTick));

			this.blockedSlots = new bool[slotCount];
			this.maxArrivalsPerTick = maxArrivalsPerTick;
		}

		/// <summary>
		/// Sets an explicit obstruction flag without changing slot ownership.
		/// </summary>
		/// <param name="slotIndex">The index of the slot to block or unblock.</param>
		/// <param name="blocked">True to block the slot; false to unblock it.</param>
		public void SetSlotBlocked(int slotIndex, bool blocked)
		{
			this.ValidateSlot(slotIndex);
			this.blockedSlots[slotIndex] = blocked;
		}

		/// <summary>
		/// Checks temporary blockers without consuming arrival capacity.
		/// </summary>
		/// <param name="slotIndex">The index of the slot to check.</param>
		/// <param name="tickSequence">The current tick sequence.</param>
		/// <returns>True if the slot is blocked; otherwise, false.</returns>
		public bool IsBlocked(int slotIndex, ulong tickSequence)
		{
			this.ValidateSlot(slotIndex);
			this.AdvanceTick(tickSequence);

			// A slot is considered blocked if the gate is suspended, the specific slot is blocked,
			// or the maximum arrivals per tick has been reached.
			return
				this.IsSuspended || 
				this.blockedSlots[slotIndex] ||
				(this.maxArrivalsPerTick > 0 && this.successfulArrivals >= this.maxArrivalsPerTick);
		}

		/// <summary>
		/// Consumes capacity only after placement and reservation commitment succeed.
		/// </summary>
		/// <param name="tickSequence">The current tick sequence.</param>
		/// <exception cref="InvalidOperationException">
		/// Thrown when arrival capacity for the current tick is exhausted.
		/// </exception>
		public void RecordSuccessfulArrival(ulong tickSequence)
		{
			this.AdvanceTick(tickSequence);
			if (this.maxArrivalsPerTick == 0)
				return;
			if (this.successfulArrivals >= this.maxArrivalsPerTick)
				throw new InvalidOperationException("Arrival capacity for this tick is exhausted.");

			this.successfulArrivals++;
		}

		/// <summary>Refunds capacity recorded by a failed arrival in the current tick.</summary>
		/// <param name="tickSequence">The tick in which the failed arrival consumed capacity.</param>
		internal void RefundSuccessfulArrival(ulong tickSequence)
		{
			if (this.maxArrivalsPerTick > 0 && this.tickSequence == tickSequence && this.successfulArrivals > 0)
				this.successfulArrivals--;
		}

		/// <summary>
		/// Advances the tick state to the specified sequence and resets per-tick arrival tracking when the sequence changes.
		/// </summary>
		/// <param name="sequence">The tick sequence to apply. Must be greater than or equal to the current sequence.</param>
		/// <exception cref="ArgumentOutOfRangeException">
		/// Thrown when <paramref name="sequence"/> is less than the current tick sequence.
		/// </exception>
		private void AdvanceTick(ulong sequence)
		{
			if (sequence < this.tickSequence)
				throw new ArgumentOutOfRangeException(nameof(sequence), "Tick sequence cannot move backwards.");
			if (sequence == this.tickSequence)
				return;

			this.tickSequence = sequence;
			this.successfulArrivals = 0;
		}

		/// <summary>
		/// Validates that a slot index is within the bounds of the blocked slots array.
		/// </summary>
		/// <param name="slotIndex">Zero-based index of the slot to validate.</param>
		/// <exception cref="ArgumentOutOfRangeException">
		/// Thrown when slotIndex is less than 0 or greater than or equal to the number of blocked slots.
		/// </exception>
		private void ValidateSlot(int slotIndex)
		{
			if (slotIndex < 0 || slotIndex >= this.blockedSlots.Length)
				throw new ArgumentOutOfRangeException(nameof(slotIndex));
		}
	}
}
