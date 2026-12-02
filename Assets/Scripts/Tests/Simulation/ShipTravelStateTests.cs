using SpaceRTS.Simulation.State;
using NUnit.Framework;
using UnityEngine;

namespace SpaceRTS.Tests.Simulation
{
	/// <summary>
	/// Provides unit tests for `ShipTravelState` advancement, movement distance, arrival detection, and deterministic
	/// progression across identical simulation ticks.
	/// </summary>
	/// <remarks>Covers movement based on simulation minutes, stopping at the configured arrival radius, no movement
	/// for zero-minute advances, and consistent results for identical tick sequences.</remarks>
	public class ShipTravelStateTests
	{
		[Test]
		public void Advance_MovesUsingSimulationMinutes()
		{
			ShipTravelState state = CreateState();

			state.Advance(3);

			Assert.AreEqual(6f, state.Position.x, 0.00001f);
			Assert.AreEqual(3f, state.RemainingDistance, 0.00001f);
			Assert.IsFalse(state.HasReachedArrivalRadius);
		}

		[Test]
		public void Advance_StopsAtArrivalRadius()
		{
			ShipTravelState state = CreateState();

			state.Advance(100);

			Assert.AreEqual(9f, state.Position.x, 0.00001f);
			Assert.IsTrue(state.HasReachedArrivalRadius);

			state.Advance(1);

			Assert.AreEqual(9f, state.Position.x, 0.00001f);
		}

		[Test]
		public void Advance_ZeroMinutes_Throws()
		{
			ShipTravelState state = CreateState();

			Assert.Throws<System.ArgumentOutOfRangeException>(() => state.Advance(0));

			Assert.AreEqual(Vector3.zero, state.Position);
		}

		[Test]
		public void Advance_IdenticalTickInputs_ProduceIdenticalPositions()
		{
			ShipTravelState first = CreateState();
			ShipTravelState second = CreateState();

			for (int i = 0; i < 3; i++)
			{
				first.Advance(1);
				second.Advance(1);

				Assert.AreEqual(first.Position, second.Position);
				Assert.AreEqual(first.HasReachedArrivalRadius, second.HasReachedArrivalRadius);
			}
		}

		[Test]
		public void UpdateDestination_UnchangedCenterPreservesCompletedArrival()
		{
			ShipTravelState state = new(Vector3.zero, new Vector3(3.1f, 0.7f, -2.3f), 1f, 0.02f);
			state.Advance(100);
			Vector3 position = state.Position;
			state.UpdateDestination(state.DestinationPosition);
			state.Advance(1);
			Assert.IsTrue(state.HasReachedArrivalRadius);
			Assert.AreEqual(position, state.Position);
		}

		[Test]
		public void UpdateDestination_MovingAwayReopensTravelWithoutResettingPosition()
		{
			ShipTravelState state = CreateState();
			state.Advance(100);
			state.UpdateDestination(new Vector3(20f, 0f, 0f));
			Assert.AreEqual(new Vector3(9f, 0f, 0f), state.Position);
			Assert.IsFalse(state.HasReachedArrivalRadius);
			state.Advance(1);
			Assert.AreEqual(new Vector3(11f, 0f, 0f), state.Position);
		}

		[Test]
		public void UpdateDestination_MovingWithinRadiusMakesInsertionEligibleWithoutMovement()
		{
			ShipTravelState state = CreateState();
			state.UpdateDestination(Vector3.right * 0.5f);
			Assert.IsTrue(state.HasReachedArrivalRadius);
			Assert.AreEqual(Vector3.zero, state.Position);
		}

		[Test]
		public void UpdateDestination_InvalidPositionLeavesStateUnchanged()
		{
			ShipTravelState state = CreateState();
			Assert.Throws<System.ArgumentException>(() => state.UpdateDestination(new Vector3(float.NaN, 0f, 0f)));
			Assert.AreEqual(new Vector3(10f, 0f, 0f), state.DestinationPosition);
			Assert.IsFalse(state.HasReachedArrivalRadius);
		}

		[Test]
		public void MovingDestination_IdenticalTicksProduceIdenticalPursuit()
		{
			ShipTravelState first = CreateState();
			ShipTravelState second = CreateState();
			OrbitalBodyState target = new(new OrbitalBodyState(Vector3.zero), 10f, 0d, 3d, 0);
			for (int minute = 1; minute <= 60; minute++)
			{
				first.UpdateDestination(target.PositionAt(minute));
				second.UpdateDestination(target.PositionAt(minute));
				first.Advance(1);
				second.Advance(1);
				Assert.AreEqual(first.Position, second.Position);
				Assert.AreEqual(first.HasReachedArrivalRadius, second.HasReachedArrivalRadius);
			}
		}

		/// <summary>
		/// Measures actual travel, normalized progress, and remaining simulation duration.
		/// </summary>
		[Test]
		public void Metrics_AdvanceAndCompleteAtRadius()
		{
			ShipTravelState state = CreateState();
			Assert.AreEqual(0f, state.Progress);
			Assert.AreEqual(4.5d, state.EstimatedRemainingMinutes.Value);
			state.Advance(3);
			Assert.AreEqual(Vector3.zero, state.OriginPosition);
			Assert.AreEqual(6d, state.TravelledDistance);
			Assert.AreEqual(2f / 3f, state.Progress, 0.00001f);
			Assert.AreEqual(1.5d, state.EstimatedRemainingMinutes.Value);
			state.Advance(100);
			state.Advance(1);
			Assert.AreEqual(9d, state.TravelledDistance);
			Assert.AreEqual(1f, state.Progress);
			Assert.AreEqual(0d, state.EstimatedRemainingMinutes.Value);
		}

		/// <summary>
		/// Recalculates estimates when a target moves away without resetting accumulated travel.
		/// </summary>
		[Test]
		public void Metrics_MovingTargetCanReduceProgress()
		{
			ShipTravelState state = CreateState();
			state.Advance(100);
			state.UpdateDestination(Vector3.right * 20f);
			Assert.AreEqual(9d, state.TravelledDistance);
			Assert.AreEqual(9f / 19f, state.Progress, 0.00001f);
			Assert.AreEqual(5d, state.EstimatedRemainingMinutes.Value);
			ShipTravelState replacement = new(state.Position, Vector3.right * 30f, 2f, 1f);
			Assert.AreEqual(state.Position, replacement.OriginPosition);
			Assert.AreEqual(0d, replacement.TravelledDistance);
			Assert.AreEqual(0f, replacement.Progress);
		}

		/// <summary>
		/// Distinguishes unavailable stationary ETA from zero-duration arrival eligibility.
		/// </summary>
		[Test]
		public void Metrics_ZeroSpeedHasNoEtaUnlessWithinRadius()
		{
			ShipTravelState state = new(Vector3.zero, Vector3.right * 10f, 0f, 1f);
			state.Advance(10);
			Assert.IsNull(state.EstimatedRemainingMinutes);
			Assert.AreEqual(0d, state.TravelledDistance);
			state.UpdateDestination(Vector3.zero);
			Assert.AreEqual(1f, state.Progress);
			Assert.AreEqual(0d, state.EstimatedRemainingMinutes.Value);
		}

		/// <summary>
		/// Creates a ship travel state from the world origin to (10, 0, 0) with a speed of 2 simulation units per minute and
		/// an arrival radius of 1 unit.
		/// </summary>
		/// <returns>A configured <see cref="ShipTravelState"/> instance representing the defined travel path and movement settings.</returns>
		private static ShipTravelState CreateState() =>
			new ShipTravelState(
				Vector3.zero,
				new Vector3(10f, 0f, 0f),
				speedUnitsPerSimulationMinute: 2f,
				arrivalRadius: 1f);
	}
}