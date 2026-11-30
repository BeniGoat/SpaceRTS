using SpaceRTS.Simulation.State;
using NUnit.Framework;
using UnityEngine;

namespace SpaceRTS.Simulation.Tests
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