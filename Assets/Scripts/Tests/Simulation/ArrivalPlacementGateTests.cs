using System;
using NUnit.Framework;
using SpaceRTS.Models;
using SpaceRTS.Simulation;

namespace SpaceRTS.Tests.Simulation
{
	public class ArrivalPlacementGateTests
	{
		[Test]
		public void Suspension_BlocksAllSlotsUntilResumed()
		{
			ArrivalPlacementGate gate = new(2);
			gate.IsSuspended = true;
			Assert.IsTrue(gate.IsBlocked(0, 1));
			Assert.IsTrue(gate.IsBlocked(1, 1));
			gate.IsSuspended = false;
			Assert.IsFalse(gate.IsBlocked(0, 1));
		}

		[Test]
		public void Obstruction_BlocksOnlyTheSpecifiedSlotUntilCleared()
		{
			ArrivalPlacementGate gate = new(2);
			gate.SetSlotBlocked(0, true);
			Assert.IsTrue(gate.IsBlocked(0, 1));
			Assert.IsFalse(gate.IsBlocked(1, 1));
			Assert.IsTrue(gate.IsBlocked(0, 2));
			gate.SetSlotBlocked(0, false);
			Assert.IsFalse(gate.IsBlocked(0, 2));
		}

		[Test]
		public void Capacity_CountsSuccessfulArrivalsAndResetsOnNextTick()
		{
			ArrivalPlacementGate gate = new(2, maxArrivalsPerTick: 1);
			Assert.IsFalse(gate.IsBlocked(0, 1));
			gate.RecordSuccessfulArrival(1);
			Assert.IsTrue(gate.IsBlocked(1, 1));
			Assert.IsFalse(gate.IsBlocked(1, 2));
		}

		[Test]
		public void Capacity_ChecksAndFailedAttemptsDoNotConsumeCapacity()
		{
			ArrivalPlacementGate gate = new(2, maxArrivalsPerTick: 1);
			gate.SetSlotBlocked(0, true);
			for (int i = 0; i < 5; i++)
			{
				Assert.IsTrue(gate.IsBlocked(0, 1));
				Assert.IsFalse(gate.IsBlocked(1, 1));
			}
			gate.RecordSuccessfulArrival(1);
			Assert.IsTrue(gate.IsBlocked(1, 1));
		}

		[Test]
		public void Capacity_DefaultIsUnlimited()
		{
			ArrivalPlacementGate gate = new(1);
			for (int i = 0; i < 100; i++)
			{
				Assert.IsFalse(gate.IsBlocked(0, 1));
				gate.RecordSuccessfulArrival(1);
			}
		}

		[Test]
		public void CombinedBlockers_MustAllClearBeforeInsertion()
		{
			ArrivalPlacementGate gate = new(2, maxArrivalsPerTick: 1);
			gate.RecordSuccessfulArrival(1);
			gate.IsSuspended = true;
			gate.SetSlotBlocked(0, true);
			Assert.IsTrue(gate.IsBlocked(0, 1));
			gate.IsSuspended = false;
			gate.SetSlotBlocked(0, false);
			Assert.IsTrue(gate.IsBlocked(0, 1));
			Assert.IsFalse(gate.IsBlocked(0, 2));
		}

		[Test]
		public void Blockage_DoesNotConsumeOrReplaceReservation()
		{
			OrbitalSlotRegistry registry = new(1);
			Assert.IsTrue(registry.TryReserve(out OrbitalSlotReservation reservation));
			ArrivalPlacementGate gate = new(1);
			gate.SetSlotBlocked(reservation.SlotIndex, true);
			Assert.IsTrue(gate.IsBlocked(reservation.SlotIndex, 1));
			Assert.IsTrue(registry.IsValidReservation(reservation));
			Assert.AreEqual(1, registry.ReservedCount);
			Assert.AreEqual(0, registry.OccupiedCount);
			gate.SetSlotBlocked(reservation.SlotIndex, false);
			Assert.IsFalse(gate.IsBlocked(reservation.SlotIndex, 2));
			Assert.IsTrue(registry.TryCommitReservation(reservation, out _));
		}

		[Test]
		public void Capacity_OverRecordingThrows()
		{
			ArrivalPlacementGate gate = new(1, maxArrivalsPerTick: 1);
			gate.RecordSuccessfulArrival(1);
			Assert.Throws<InvalidOperationException>(() => gate.RecordSuccessfulArrival(1));
		}

		[Test]
		public void TickSequence_CannotMoveBackwardsToResetCapacity()
		{
			ArrivalPlacementGate gate = new(1, maxArrivalsPerTick: 1);
			gate.RecordSuccessfulArrival(2);
			Assert.Throws<ArgumentOutOfRangeException>(() => gate.IsBlocked(0, 1));
			Assert.IsTrue(gate.IsBlocked(0, 2));
		}

		[TestCase(-1)]
		[TestCase(2)]
		public void Obstruction_InvalidSlotThrows(int slotIndex)
		{
			ArrivalPlacementGate gate = new(2);
			Assert.Throws<ArgumentOutOfRangeException>(() => gate.SetSlotBlocked(slotIndex, true));
		}

		[Test]
		public void Configuration_InvalidValuesThrow()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => new ArrivalPlacementGate(0));
			Assert.Throws<ArgumentOutOfRangeException>(() => new ArrivalPlacementGate(1, -1));
		}
	}
}
