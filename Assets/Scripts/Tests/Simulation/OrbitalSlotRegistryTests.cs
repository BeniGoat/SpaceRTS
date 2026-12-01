using System;
using System.Reflection;
using NUnit.Framework;
using SpaceRTS.Models;

namespace SpaceRTS.Tests.Simulation
{
	/// <summary>
	/// Contains unit tests for OrbitalSlotRegistry handle integrity and lifecycle rules, including default and stale
	/// handle invalidation, registry ownership checks, reservation-to-occupancy transitions, idempotent release behavior,
	/// and overflow safety.
	/// </summary>
	/// <remarks>These tests verify that slot operations are token- and registry-scoped, counts remain consistent
	/// across valid and invalid operations, and failures do not mutate slot state.</remarks>
	public class OrbitalSlotRegistryTests
	{
		[Test]
		public void DefaultHandles_AreInvalidAndCannotAffectSlotZero()
		{
			OrbitalSlotRegistry registry = new(1);
			Assert.IsTrue(registry.TryOccupyNext(out OrbitalOccupiedSlot occupied));
			Assert.IsFalse(default(OrbitalSlotReservation).IsValid);
			Assert.IsFalse(default(OrbitalOccupiedSlot).IsValid);
			Assert.IsFalse(OrbitalSlotReservation.None.IsValid);
			Assert.IsFalse(OrbitalOccupiedSlot.None.IsValid);
			Assert.IsFalse(registry.ReleaseOccupied(default));
			Assert.IsTrue(registry.IsValidOccupiedSlot(occupied));
		}

		[Test]
		public void StaleOccupiedHandle_CannotReleaseReusedSlot()
		{
			OrbitalSlotRegistry registry = new(1);
			Assert.IsTrue(registry.TryOccupyNext(out OrbitalOccupiedSlot previous));
			Assert.IsTrue(registry.ReleaseOccupied(previous));
			Assert.IsTrue(registry.TryOccupyNext(out OrbitalOccupiedSlot current));

			Assert.AreEqual(previous.SlotIndex, current.SlotIndex);
			Assert.AreNotEqual(previous.Token, current.Token);
			Assert.IsFalse(registry.IsValidOccupiedSlot(previous));
			Assert.IsFalse(registry.ReleaseOccupied(previous));
			Assert.IsTrue(registry.IsValidOccupiedSlot(current));
			Assert.AreEqual(1, registry.OccupiedCount);
		}

		[Test]
		public void StaleOccupiedHandle_CannotReleaseNewlyCommittedReservation()
		{
			OrbitalSlotRegistry registry = new(1);
			Assert.IsTrue(registry.TryOccupyNext(out OrbitalOccupiedSlot previous));
			Assert.IsTrue(registry.ReleaseOccupied(previous));
			Assert.IsTrue(registry.TryReserve(out OrbitalSlotReservation reservation));
			Assert.IsFalse(registry.ReleaseOccupied(previous));
			Assert.IsTrue(registry.TryCommitReservation(reservation, out OrbitalOccupiedSlot current));
			Assert.IsFalse(registry.ReleaseOccupied(previous));
			Assert.IsTrue(registry.IsValidOccupiedSlot(current));
		}

		[Test]
		public void WrongRegistryOccupiedHandle_IsRejectedEvenWhenIndexAndTokenMatch()
		{
			OrbitalSlotRegistry first = new(1);
			OrbitalSlotRegistry second = new(1);
			Assert.IsTrue(first.TryOccupyNext(out OrbitalOccupiedSlot firstSlot));
			Assert.IsTrue(second.TryOccupyNext(out OrbitalOccupiedSlot secondSlot));
			Assert.AreEqual(firstSlot.Token, secondSlot.Token);
			Assert.AreEqual(firstSlot.SlotIndex, secondSlot.SlotIndex);
			Assert.IsFalse(second.IsValidOccupiedSlot(firstSlot));
			Assert.IsFalse(second.ReleaseOccupied(firstSlot));
			Assert.IsTrue(second.IsValidOccupiedSlot(secondSlot));
			Assert.AreEqual(1, second.OccupiedCount);
		}

		[Test]
		public void WrongRegistryReservation_CannotCommitOrReleaseMatchingSlot()
		{
			OrbitalSlotRegistry first = new(1);
			OrbitalSlotRegistry second = new(1);
			Assert.IsTrue(first.TryReserve(out OrbitalSlotReservation firstReservation));
			Assert.IsTrue(second.TryReserve(out OrbitalSlotReservation secondReservation));
			Assert.AreEqual(firstReservation.Token, secondReservation.Token);
			Assert.AreNotEqual(firstReservation, secondReservation);
			Assert.IsFalse(second.ReleaseReservation(firstReservation));
			Assert.IsFalse(second.TryCommitReservation(firstReservation, out OrbitalOccupiedSlot invalid));
			Assert.IsFalse(invalid.IsValid);
			Assert.IsTrue(second.IsValidReservation(secondReservation));
			Assert.AreEqual(1, second.ReservedCount);
		}

		[Test]
		public void StaleReservation_CannotReleaseOrCommitReplacement()
		{
			OrbitalSlotRegistry registry = new(1);
			Assert.IsTrue(registry.TryReserve(out OrbitalSlotReservation previous));
			Assert.IsTrue(registry.ReleaseReservation(previous));
			Assert.IsTrue(registry.TryReserve(out OrbitalSlotReservation current));
			Assert.IsFalse(registry.ReleaseReservation(previous));
			Assert.IsFalse(registry.TryCommitReservation(previous, out _));
			Assert.IsTrue(registry.IsValidReservation(current));
			Assert.AreEqual(1, registry.ReservedCount);
		}

		[Test]
		public void Commit_PreservesGenerationButInvalidatesReservationState()
		{
			OrbitalSlotRegistry registry = new(1);
			Assert.IsTrue(registry.TryReserve(out OrbitalSlotReservation reservation));
			Assert.IsTrue(registry.TryCommitReservation(reservation, out OrbitalOccupiedSlot occupied));
			Assert.AreEqual(reservation.Token, occupied.Token);
			Assert.IsFalse(registry.IsValidReservation(reservation));
			Assert.IsFalse(registry.ReleaseReservation(reservation));
			Assert.IsTrue(registry.IsValidOccupiedSlot(occupied));
			Assert.AreEqual(0, registry.ReservedCount);
			Assert.AreEqual(1, registry.OccupiedCount);
		}

		[Test]
		public void RepeatedRelease_DoesNotChangeCountsAgain()
		{
			OrbitalSlotRegistry registry = new(1);
			Assert.IsTrue(registry.TryOccupyNext(out OrbitalOccupiedSlot occupied));
			Assert.IsTrue(registry.ReleaseOccupied(occupied));
			Assert.IsFalse(registry.ReleaseOccupied(occupied));
			Assert.AreEqual(0, registry.CommittedCount);
		}

		[Test]
		public void GenerationOverflow_ThrowsBeforeChangingSlotState()
		{
			OrbitalSlotRegistry registry = new(1);
			typeof(OrbitalSlotRegistry).GetField("nextOwnershipToken", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(registry, ulong.MaxValue);
			Assert.Throws<OverflowException>(() => registry.TryReserve(out _));
			Assert.AreEqual(0, registry.CommittedCount);
			Assert.IsTrue(registry.HasAvailableSlots);
		}
	}
}
