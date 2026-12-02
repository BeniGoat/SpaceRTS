using NUnit.Framework;
using SpaceRTS.Events;
using SpaceRTS.Managers.Enums;
using SpaceRTS.Services;
using SpaceRTS.Simulation.Enums;
using UnityEngine;

namespace SpaceRTS.Tests.Simulation
{
	/// <summary>
	/// Verifies complete journeys through the production clock, body, movement, and factory pipeline in Edit Mode.
	/// </summary>
	public class ShipSimulationIntegrationTests
	{
		/// <summary>
		/// Produces identical arrival ticks and ownership under different real-time frame batches.
		/// </summary>
		[Test]
		public void Journey_UnequalFrameBatchesProduceIdenticalArrival()
		{
			using SimulationIntegrationWorld single = new();
			using SimulationIntegrationWorld batched = new();
			single.Depart();
			batched.Depart();
			single.Clock.ApplySpeedRequest(GameSpeed.x1);
			batched.Clock.ApplySpeedRequest(GameSpeed.x1);
			single.Advance(1d);
			batched.Advance(0.125d);
			batched.Advance(0.375d);
			batched.Advance(0.5d);
			AssertArrived(single);
			AssertArrived(batched);
			Assert.AreEqual(single.ArrivalTick, batched.ArrivalTick);
			Assert.AreEqual(single.Destination.SimulationPosition, batched.Destination.SimulationPosition);
			Assert.AreEqual(single.Ship.transform.position, batched.Ship.transform.position);
			Assert.AreEqual(60UL, single.Clock.TickSequence);
			Assert.AreEqual(single.Clock.TickSequence, batched.Clock.TickSequence);
		}

		/// <summary>
		/// Scales emitted ticks and travelled distance without changing travel speed per simulation minute.
		/// </summary>
		/// <param name="speed">The clock speed request.</param>
		/// <param name="ticks">The expected number of one-minute ticks.</param>
		[TestCase(GameSpeed.x1, 60)]
		[TestCase(GameSpeed.x2, 120)]
		[TestCase(GameSpeed.x5, 300)]
		[TestCase(GameSpeed.x10, 600)]
		public void Speed_ChangesTickCountWithoutChangingDistancePerMinute(GameSpeed speed, int ticks)
		{
			using SimulationIntegrationWorld world = new(targetRadius: 10000f, angularSpeed: 0d, shipSpeed: 1f);
			world.Depart();
			world.Clock.ApplySpeedRequest(speed);
			world.Advance(1d);
			Assert.AreEqual((ulong)ticks, world.Clock.TickSequence);
			Assert.AreEqual(new Vector3(ticks, 0f, 0f), world.Travel.Position);
			Assert.AreEqual(1f, world.Travel.SpeedUnitsPerSimulationMinute);
			Assert.AreEqual(1, world.DestinationSlots.ReservedCount);
			Assert.AreEqual(0, world.DestinationSlots.OccupiedCount);
			Assert.AreEqual(0L, world.Clock.PendingTickCount);
		}

		/// <summary>
		/// Keeps bodies and ships stationary while the clock starts paused.
		/// </summary>
		[Test]
		public void StartupPause_FreezesBodyTravelAndReservation()
		{
			using SimulationIntegrationWorld world = new();
			world.Depart();
			Vector3 bodyPosition = world.Destination.SimulationPosition;
			world.Advance(10d);
			Assert.AreEqual(0UL, world.Clock.TickSequence);
			Assert.AreEqual(Vector3.zero, world.Travel.Position);
			Assert.AreEqual(bodyPosition, world.Destination.SimulationPosition);
			Assert.AreEqual(1, world.DestinationSlots.ReservedCount);
			Assert.IsNull(world.ArrivalTick);
		}

		/// <summary>
		/// Freezes queued work during pause and matches an unrestricted journey after draining the backlog.
		/// </summary>
		[Test]
		public void PauseWithBacklog_ResumesToIdenticalJourney()
		{
			using SimulationIntegrationWorld reference = new();
			using SimulationIntegrationWorld limited = new(maxTicks: 7);
			reference.Depart();
			limited.Depart();
			reference.Clock.ApplySpeedRequest(GameSpeed.x1);
			limited.Clock.ApplySpeedRequest(GameSpeed.x1);
			reference.Advance(1d);
			limited.Advance(1d);
			Assert.AreEqual(53L, limited.Clock.PendingTickCount);
			Vector3 shipPosition = limited.Travel.Position;
			Vector3 bodyPosition = limited.Destination.SimulationPosition;
			limited.Clock.ApplySpeedRequest(GameSpeed.Paused);
			limited.Advance(10d);
			Assert.AreEqual(7UL, limited.Clock.TickSequence);
			Assert.AreEqual(shipPosition, limited.Travel.Position);
			Assert.AreEqual(bodyPosition, limited.Destination.SimulationPosition);
			Assert.AreEqual(53L, limited.Clock.PendingTickCount);
			limited.Clock.ApplySpeedRequest(GameSpeed.x1);
			DrainBacklog(limited);
			AssertArrived(limited);
			Assert.AreEqual(reference.ArrivalTick, limited.ArrivalTick);
			Assert.AreEqual(reference.Destination.SimulationPosition, limited.Destination.SimulationPosition);
			Assert.AreEqual(reference.Clock.TickSequence, limited.Clock.TickSequence);
		}

		/// <summary>
		/// Executes scheduled work and tick publication before body updates, then moves toward the updated center.
		/// </summary>
		[Test]
		public void TickPipeline_UpdatesBodiesBeforeMovementAfterEvents()
		{
			using SimulationIntegrationWorld world = new(targetRadius: 20f, angularSpeed: 90d, shipSpeed: 1f);
			world.Depart();
			Vector3 initialCenter = world.Destination.SimulationPosition;
			bool scheduled = false;
			bool tickPublished = false;
			Vector3 centerAtEvent = Vector3.zero;
			Vector3 shipAtEvent = Vector3.one;
			world.Manager.ScheduleAt(1, () => scheduled = world.Clock.Calendar.ElapsedMinutes == 1);
			System.Action<SimulationTickEvent> observer = evt =>
			{
				tickPublished = scheduled && evt.Tick.Sequence == 1;
				centerAtEvent = world.Destination.SimulationPosition;
				shipAtEvent = world.Travel.Position;
			};
			EventBus.Subscribe(observer);
			try
			{
				world.Clock.ApplySpeedRequest(GameSpeed.x1);
				world.Advance(1d / 60d);
				Assert.IsTrue(tickPublished);
				Assert.AreEqual(initialCenter, centerAtEvent);
				Assert.AreEqual(Vector3.zero, shipAtEvent);
				Assert.Less(Vector3.Distance(Vector3.back * 20f, world.Destination.SimulationPosition), 0.0001f);
				Assert.AreEqual(world.Destination.SimulationPosition, world.Travel.DestinationPosition);
				Assert.Less(Vector3.Distance(Vector3.back, world.Travel.Position), 0.0001f);
			}
			finally
			{
				EventBus.Unsubscribe(observer);
			}
		}

		/// <summary>
		/// Resumes pursuit of a moving blocked destination and inserts only after returning within its current radius.
		/// </summary>
		[Test]
		public void MovingBlockedInsertion_ResumesPursuitAndArrivesWithoutLeakingReservation()
		{
			using SimulationIntegrationWorld world = new(targetRadius: 1f, angularSpeed: 180d, shipSpeed: 0.5f);
			world.DestinationFactory.SetArrivalSuspended(true);
			world.Depart();
			world.Clock.ApplySpeedRequest(GameSpeed.x1);
			world.Advance(1d / 60d);
			Assert.AreEqual(ShipRoutePhase.AwaitingOrbitalInsertion, world.Ship.RoutePhase);
			Assert.AreEqual(1, world.DestinationSlots.ReservedCount);
			world.Manager.ScheduleAt(2, () => world.DestinationFactory.SetArrivalSuspended(false));
			world.Advance(1d / 60d);
			Assert.AreEqual(ShipRoutePhase.Travelling, world.Ship.RoutePhase);
			Assert.AreEqual(1, world.DestinationSlots.ReservedCount);
			Assert.AreEqual(0, world.DestinationSlots.OccupiedCount);
			world.Advance(1d / 60d);
			AssertArrived(world);
			Assert.AreEqual(3UL, world.ArrivalTick.Value);
		}

		/// <summary>
		/// Releases reservations or occupancy and prunes the real movement list after cancellation or destruction.
		/// </summary>
		/// <param name="destroy">Whether to invoke ship destruction rather than route cancellation.</param>
		/// <param name="afterArrival">Whether cleanup occurs after successful orbital insertion.</param>
		[TestCase(false, false)]
		[TestCase(true, false)]
		[TestCase(true, true)]
		public void Cleanup_ReleasesSlotsAndPrunesMovement(bool destroy, bool afterArrival)
		{
			using SimulationIntegrationWorld world = new();
			world.Depart();
			world.Clock.ApplySpeedRequest(GameSpeed.x1);
			world.Advance(afterArrival ? 1d : 1d / 60d);
			// Confirm the scenario reaches the intended lifecycle boundary before cleanup.
			if (afterArrival)
				AssertArrived(world);
			else
				Assert.AreEqual(1, world.DestinationSlots.ReservedCount);

			// Explicit destruction exercises the real hook without relying on Edit Mode callbacks.
			if (destroy)
				world.DestroyShip();
			else
				world.Ship.CancelTravel();

			world.Advance(1d / 60d);
			Assert.AreEqual(0, world.SourceSlots.CommittedCount);
			Assert.AreEqual(0, world.DestinationSlots.CommittedCount);
			Assert.AreEqual(0, world.ActiveRouteCount);
		}

		/// <summary>
		/// Terminates travel and releases the reservation when the destination body disappears.
		/// </summary>
		[Test]
		public void DestinationDestroyed_TerminatesRouteOnNextProductionTick()
		{
			using SimulationIntegrationWorld world = new();
			world.Depart();
			world.Clock.ApplySpeedRequest(GameSpeed.x1);
			world.Advance(1d / 60d);
			Object.DestroyImmediate(world.Destination.gameObject);
			world.Advance(1d / 60d);
			Assert.AreEqual(RouteTerminationReason.DestinationUnavailable, world.Ship.LastTerminationReason);
			Assert.IsFalse(world.Ship.HasActiveRoute);
			Assert.AreEqual(0, world.DestinationSlots.CommittedCount);
			Assert.AreEqual(0, world.ActiveRouteCount);
		}

		/// <summary>
		/// Drains known queued work with a bounded number of zero-time advances.
		/// </summary>
		/// <param name="world">The world whose existing backlog is processed.</param>
		private static void DrainBacklog(SimulationIntegrationWorld world)
		{
			for (int batch = 0; batch < 10; batch++)
				world.Advance(0d);
			Assert.AreEqual(0L, world.Clock.PendingTickCount);
		}

		/// <summary>
		/// Verifies final route, factory ownership, and active-list cleanup.
		/// </summary>
		/// <param name="world">The completed journey's world.</param>
		private static void AssertArrived(SimulationIntegrationWorld world)
		{
			Assert.AreEqual(RouteTerminationReason.Arrived, world.Ship.LastTerminationReason);
			Assert.AreSame(world.Destination, world.Ship.CurrentSystemBody);
			Assert.IsFalse(world.Ship.HasActiveRoute);
			Assert.IsNotNull(world.ArrivalTick);
			Assert.AreEqual(0, world.SourceSlots.CommittedCount);
			Assert.AreEqual(0, world.DestinationSlots.ReservedCount);
			Assert.AreEqual(1, world.DestinationSlots.OccupiedCount);
			Assert.AreEqual(0, world.ActiveRouteCount);
		}
	}
}
