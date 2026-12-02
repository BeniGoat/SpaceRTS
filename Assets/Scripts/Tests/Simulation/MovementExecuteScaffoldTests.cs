using NUnit.Framework;
using SpaceRTS.Simulation;
using SpaceRTS.Simulation.Enums;
using System.Collections.Generic;

namespace SpaceRTS.Tests.Simulation
{
	/// <summary>
	/// Tests movement, insertion eligibility, and route removal through the production helper.
	/// </summary>
	public class MovementExecuteScaffoldTests
	{
		[Test]
		public void Execute_RemovesNullOrMissingEntries()
		{
			List<FakeTravelShip> ships = new()
			{
				new FakeTravelShip(),
				null,
				new FakeTravelShip() { HasActiveRoute = false }
			};

			Execute(ships, 10);

			Assert.AreEqual(1, ships.Count);
			Assert.IsNotNull(ships[0]);
		}

		[Test]
		public void Execute_InsertionSucceeded_IsRemoved()
		{
			FakeTravelShip arrived = new() { IsAwaitingInsertion = true, InsertionResult = ArrivalAttemptResult.Succeeded };
			List<FakeTravelShip> ships = new() { arrived };

			Execute(ships, 10);

			Assert.AreEqual(0, ships.Count);
			Assert.AreEqual(1, arrived.InsertionCalls);
			Assert.AreEqual(1, arrived.ProcessTickCalls);
		}

		[Test]
		public void Execute_PendingInsertion_IsRetainedAndRetriedOncePerTick()
		{
			FakeTravelShip arrived = new() { IsAwaitingInsertion = true };
			List<FakeTravelShip> ships = new() { arrived };

			Execute(ships, 10);

			Assert.AreEqual(1, ships.Count);
			Assert.AreEqual(1, arrived.InsertionCalls);
			Assert.AreEqual(1, arrived.ProcessTickCalls);
			Execute(ships, 10);
			Assert.AreEqual(2, arrived.InsertionCalls);
			Assert.AreEqual(2, arrived.ProcessTickCalls);
		}

		[Test]
		public void Execute_InTransit_ProcessesTickWithProvidedStep()
		{
			FakeTravelShip moving = new();
			List<FakeTravelShip> ships = new() { moving };

			Execute(ships, 5);

			Assert.AreEqual(1, ships.Count);
			Assert.AreEqual(0, moving.InsertionCalls);
			Assert.AreEqual(1, moving.ProcessTickCalls);
			Assert.AreEqual(5, moving.LastTickStepMinutes, 0.00001);
		}

		[Test]
		public void Execute_ReachesRadius_AttemptsInsertionInSameTick()
		{
			FakeTravelShip ship = new() { ReachesRadiusOnTick = true, InsertionResult = ArrivalAttemptResult.Succeeded };
			List<FakeTravelShip> ships = new() { ship };
			Execute(ships, 1);
			Assert.AreEqual(1, ship.ProcessTickCalls);
			Assert.AreEqual(1, ship.InsertionCalls);
			Assert.AreEqual(0, ships.Count);
		}

		[TestCase(ArrivalAttemptResult.DestinationUnavailable)]
		[TestCase(ArrivalAttemptResult.InvalidReservation)]
		public void Execute_TerminalInsertionFailure_IsRemoved(ArrivalAttemptResult result)
		{
			FakeTravelShip ship = new() { IsAwaitingInsertion = true, InsertionResult = result };
			List<FakeTravelShip> ships = new() { ship };
			Execute(ships, 1);
			Assert.AreEqual(1, ship.InsertionCalls);
			Assert.AreEqual(0, ships.Count);
		}

		[Test]
		public void Execute_RouteEndsDuringTravel_RemovesWithoutInsertion()
		{
			FakeTravelShip ship = new() { EndsRouteOnTick = true, ReachesRadiusOnTick = true };
			List<FakeTravelShip> ships = new() { ship };
			Execute(ships, 1);
			Assert.AreEqual(1, ship.ProcessTickCalls);
			Assert.AreEqual(0, ship.InsertionCalls);
			Assert.AreEqual(0, ships.Count);
		}

		[Test]
		public void Execute_PendingTargetMovesAway_ResumesWithoutAttemptingInsertion()
		{
			FakeTravelShip ship = new() { IsAwaitingInsertion = true, TargetMovesAway = true };
			List<FakeTravelShip> ships = new() { ship };
			Execute(ships, 1);
			Assert.AreEqual(1, ship.ProcessTickCalls);
			Assert.AreEqual(0, ship.InsertionCalls);
			Assert.IsFalse(ship.IsAwaitingInsertion);
			Assert.AreEqual(1, ships.Count);
		}

		private static void Execute(List<FakeTravelShip> ships, long minutes) =>
			MovementExecuteCore.Execute(ships, minutes,
				s => s == null || !s.HasActiveRoute,
				s => s.IsAwaitingInsertion,
				s => s.AttemptInsertion(),
				(s, tickMinutes) => s.ProcessTravelTick(tickMinutes));

		private sealed class FakeTravelShip
		{
			public bool HasActiveRoute { get; set; } = true;
			public bool IsAwaitingInsertion { get; set; }
			public bool ReachesRadiusOnTick { get; set; }
			public bool EndsRouteOnTick { get; set; }
			public bool TargetMovesAway { get; set; }
			public ArrivalAttemptResult InsertionResult { get; set; } = ArrivalAttemptResult.RetryPending;

			public int InsertionCalls { get; private set; }
			public int ProcessTickCalls { get; private set; }
			public float LastTickStepMinutes { get; private set; }

			public void AttemptInsertion()
			{
				this.InsertionCalls++;
				if (this.InsertionResult != ArrivalAttemptResult.RetryPending)
					this.HasActiveRoute = false;
			}

			public void ProcessTravelTick(long minutes)
			{
				this.ProcessTickCalls++;
				this.LastTickStepMinutes = minutes;
				this.IsAwaitingInsertion = !this.TargetMovesAway && (this.IsAwaitingInsertion || this.ReachesRadiusOnTick);
				if (this.EndsRouteOnTick)
					this.HasActiveRoute = false;
			}
		}
	}
}