using System;
using NUnit.Framework;
using SpaceRTS.Managers.Enums;
using SpaceRTS.Simulation;
using SpaceRTS.Simulation.State;
using UnityEngine;

namespace SpaceRTS.Tests.Simulation
{
	/// <summary>
	/// Tests clock-driven travel progression using production simulation classes.
	/// No scene objects or rendered Transforms are required.
	/// </summary>
	public class TickDrivenShipMovementScaffoldTests
	{
		[Test]
		public void Travel_EquivalentFrameBatches_ProduceSamePosition()
		{
			SimulationClock clockA = CreateClock();
			SimulationClock clockB = CreateClock();
			ShipTravelState stateA = CreateTravelState();
			ShipTravelState stateB = CreateTravelState();

			clockA.ApplySpeedRequest(GameSpeed.x1);
			clockB.ApplySpeedRequest(GameSpeed.x1);

			// One frame supplies one second of elapsed real time.
			Advance(clockA, stateA, 1d);

			// Unequal frame durations supply the same total real time.
			// Binary-exact fractions avoid unrelated rounding at tick boundaries.
			Advance(clockB, stateB, 0.125d);
			Advance(clockB, stateB, 0.375d);
			Advance(clockB, stateB, 0.25d);
			Advance(clockB, stateB, 0.25d);

			Assert.AreEqual(60UL, clockA.TickSequence);
			Assert.AreEqual(clockA.TickSequence, clockB.TickSequence);
			Assert.AreEqual(0L, clockA.PendingTickCount);
			Assert.AreEqual(0L, clockB.PendingTickCount);
			Assert.AreEqual(stateA.Position, stateB.Position);
			Assert.AreEqual(stateA.HasReachedArrivalRadius, stateB.HasReachedArrivalRadius);
			Assert.AreEqual(95f, stateA.RemainingDistance, 0.001f);
		}

		[Test]
		public void Travel_CatchUpBacklog_ProducesSamePositionAfterDraining()
		{
			SimulationClock unrestrictedClock = CreateClock();
			SimulationClock limitedClock = CreateClock(maxTicksPerAdvance: 7);
			ShipTravelState unrestrictedState = CreateTravelState();
			ShipTravelState limitedState = CreateTravelState();

			unrestrictedClock.ApplySpeedRequest(GameSpeed.x1);
			limitedClock.ApplySpeedRequest(GameSpeed.x1);

			Advance(unrestrictedClock, unrestrictedState, 1d);
			Advance(limitedClock, limitedState, 1d);

			Assert.AreEqual(7UL, limitedClock.TickSequence);
			Assert.AreEqual(53L, limitedClock.PendingTickCount);

			// Drain existing work without adding elapsed real time.
			for (int i = 0; i < 8; i++)
			{
				Advance(limitedClock, limitedState, 0d);
			}

			Assert.AreEqual(0L, limitedClock.PendingTickCount);
			Assert.AreEqual(
				unrestrictedClock.TickSequence,
				limitedClock.TickSequence);
			Assert.AreEqual(unrestrictedState.Position, limitedState.Position);
		}

		[Test]
		public void Travel_ClockStartsPaused_ProducesNoMovement()
		{
			SimulationClock clock = CreateClock();
			ShipTravelState state = CreateTravelState();

			Advance(clock, state, 10d);

			Assert.AreEqual(GameSpeed.Paused, clock.EffectiveSpeed);
			Assert.AreEqual(0UL, clock.TickSequence);
			Assert.AreEqual(Vector3.zero, state.Position);
			Assert.IsFalse(state.HasReachedArrivalRadius);
		}

		[TestCase(GameSpeed.x1, 60, 5f)]
		[TestCase(GameSpeed.x2, 120, 10f)]
		[TestCase(GameSpeed.x5, 300, 25f)]
		[TestCase(GameSpeed.x10, 600, 50f)]
		public void Travel_SpeedChangesTickCount_NotDistancePerTick(
			GameSpeed speed,
			int expectedTicks,
			float expectedDistance)
		{
			SimulationClock clock = CreateClock();
			ShipTravelState state = CreateTravelState();
			clock.ApplySpeedRequest(speed);

			Advance(clock, state, 1d);

			Assert.AreEqual((ulong)expectedTicks, clock.TickSequence);
			Assert.AreEqual(0L, clock.PendingTickCount);
			Assert.AreEqual(expectedDistance, state.Position.x, 0.001f);
			Assert.IsFalse(state.HasReachedArrivalRadius);
		}

		[Test]
		public void Travel_LargeStep_StopsAtArrivalRadius()
		{
			SimulationClock clock = CreateClock();
			ShipTravelState state = new(
				Vector3.zero,
				new Vector3(0.1f, 0f, 0f),
				speedUnitsPerSimulationMinute: 1f,
				arrivalRadius: 0.02f);

			clock.ApplySpeedRequest(GameSpeed.x1);

			// Generates exactly one one-minute tick.
			Advance(clock, state, 1d / 60d);

			Assert.AreEqual(1UL, clock.TickSequence);
			Assert.AreEqual(0.08f, state.Position.x, 0.00001f);
			Assert.AreEqual(0f, state.RemainingDistance, 0.00001f);
			Assert.IsTrue(state.HasReachedArrivalRadius);
		}

		[Test]
		public void Travel_PauseWithBacklog_FreezesStateAndRetainsWorkUntilResume()
		{
			SimulationClock clock = CreateClock(maxTicksPerAdvance: 7);
			ShipTravelState state = CreateTravelState();
			clock.ApplySpeedRequest(GameSpeed.x1);

			// Generate 60 ticks, process seven, and retain 53.
			Advance(clock, state, 1d);

			Assert.AreEqual(7UL, clock.TickSequence);
			Assert.AreEqual(53L, clock.PendingTickCount);

			Vector3 positionBeforePause = state.Position;
			long minutesBeforePause = clock.Calendar.ElapsedMinutes;
			double pendingBeforePause = clock.PendingSimulationMinutes;

			// Paused is a toggle request in the current clock API.
			clock.ApplySpeedRequest(GameSpeed.Paused);
			Assert.IsTrue(clock.IsPaused);

			SimulationAdvanceResult pausedResult = clock.AdvanceRealSeconds(
				10d,
				tick => state.Advance(tick.TickMinutes));

			Assert.AreEqual(0, pausedResult.ProcessedTickCount);
			Assert.AreEqual(7UL, clock.TickSequence);
			Assert.AreEqual(minutesBeforePause, clock.Calendar.ElapsedMinutes);
			Assert.AreEqual(pendingBeforePause, clock.PendingSimulationMinutes);
			Assert.AreEqual(53L, clock.PendingTickCount);
			Assert.AreEqual(positionBeforePause, state.Position);

			// Explicitly resume, then process retained work without adding time.
			clock.ApplySpeedRequest(GameSpeed.x1);

			SimulationAdvanceResult resumedResult = clock.AdvanceRealSeconds(
				0d,
				tick => state.Advance(tick.TickMinutes));

			Assert.AreEqual(7, resumedResult.ProcessedTickCount);
			Assert.AreEqual(14UL, clock.TickSequence);
			Assert.AreEqual(46L, clock.PendingTickCount);
			Assert.Greater(state.Position.x, positionBeforePause.x);

			// Drain the remaining 46 ticks in seven capped advances.
			for (int i = 0; i < 7; i++)
			{
				Advance(clock, state, 0d);
			}

			Assert.AreEqual(60UL, clock.TickSequence);
			Assert.AreEqual(60L, clock.Calendar.ElapsedMinutes);
			Assert.AreEqual(0L, clock.PendingTickCount);
			Assert.AreEqual(5f, state.Position.x, 0.001f);
		}

		[Test]
		public void Travel_PauseDuringTick_StopsBeforeNextTick()
		{
			SimulationClock clock = CreateClock();
			ShipTravelState state = CreateTravelState();
			clock.ApplySpeedRequest(GameSpeed.x1);

			SimulationAdvanceResult result = clock.AdvanceRealSeconds(1d, tick =>
			{
				state.Advance(tick.TickMinutes);
				clock.ApplySpeedRequest(GameSpeed.Paused);
			});

			Assert.IsTrue(clock.IsPaused);
			Assert.AreEqual(1, result.ProcessedTickCount);
			Assert.AreEqual(1UL, clock.TickSequence);
			Assert.AreEqual(1L, clock.Calendar.ElapsedMinutes);
			Assert.AreEqual(59L, clock.PendingTickCount);
			Assert.AreEqual(5f / 60f, state.Position.x, 0.00001f);
		}

		[Test]
		public void MovingTarget_FrameBatchesAndPausePreserveAuthoritativeJourney()
		{
			SimulationClock firstClock = CreateClock();
			SimulationClock secondClock = CreateClock();
			ShipTravelState first = CreateTravelState();
			ShipTravelState second = CreateTravelState();
			OrbitalBodyState target = new(new OrbitalBodyState(Vector3.zero), 100f, 0d, 0.1d, 0);
			firstClock.ApplySpeedRequest(GameSpeed.x1);
			secondClock.ApplySpeedRequest(GameSpeed.x1);

			void AdvanceMoving(SimulationClock clock, ShipTravelState state, double seconds)
			{
				clock.AdvanceRealSeconds(seconds, tick =>
				{
					state.UpdateDestination(target.PositionAt(tick.Calendar.ElapsedMinutes));
					state.Advance(tick.TickMinutes);
				});
			}

			AdvanceMoving(firstClock, first, 1d);
			AdvanceMoving(secondClock, second, 0.125d);
			AdvanceMoving(secondClock, second, 0.375d);
			AdvanceMoving(secondClock, second, 0.5d);
			Assert.AreEqual(first.Position, second.Position);
			Assert.AreEqual(first.DestinationPosition, second.DestinationPosition);
			Assert.AreEqual(60UL, firstClock.TickSequence);

			firstClock.ApplySpeedRequest(GameSpeed.Paused);
			Vector3 pausedPosition = first.Position;
			Vector3 pausedDestination = first.DestinationPosition;
			AdvanceMoving(firstClock, first, 10d);
			Assert.AreEqual(pausedPosition, first.Position);
			Assert.AreEqual(pausedDestination, first.DestinationPosition);
			Assert.AreEqual(60UL, firstClock.TickSequence);
		}

		private static SimulationClock CreateClock(
			int maxTicksPerAdvance = 1_000)
		{
			return new SimulationClock(
				new DateTime(2050, 1, 1, 0, 0, 0, DateTimeKind.Utc),
				startingElapsedMinutes: 0,
				tickMinutes: 1,
				baseSimMinutesPerRealSecond: 60d,
				maxTicksPerAdvance: maxTicksPerAdvance);
		}

		private static ShipTravelState CreateTravelState()
		{
			return new ShipTravelState(
				Vector3.zero,
				new Vector3(100f, 0f, 0f),
				speedUnitsPerSimulationMinute: 5f / 60f,
				arrivalRadius: 0f);
		}

		private static void Advance(
			SimulationClock clock,
			ShipTravelState state,
			double realSeconds)
		{
			clock.AdvanceRealSeconds(
				realSeconds,
				tick => state.Advance(tick.TickMinutes));
		}
	}
}