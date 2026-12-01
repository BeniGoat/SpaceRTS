using NUnit.Framework;
using SpaceRTS.Managers.Enums;
using SpaceRTS.Simulation;
using SpaceRTS.Simulation.State;
using UnityEngine;

namespace SpaceRTS.Tests.Simulation
{
	/// <summary>
	/// Provides integration tests for orbital body simulation execution order and hierarchical position updates.
	/// </summary>
	/// <remarks>Verifies that orbital bodies are updated before movement observers regardless of system
	/// registration order, and that child bodies use their parent’s position from the same simulation tick.</remarks>
	public class OrbitalBodySimulationTests
	{
		[Test]
		public void Execute_BodiesUpdateBeforeMovement_RegardlessOfRegistrationOrder()
		{
			OrbitalBodyState root = new(Vector3.zero);
			OrbitalBodyState planet = new(
				root, 10f, 0d, 90d, epochElapsedMinutes: 0);

			OrbitalBodySimulationSystem bodies = new();
			bodies.Register(planet);

			PositionObserver movement = new(planet);
			SimulationSystemDispatcher dispatcher = new();

			dispatcher.Register(movement);
			dispatcher.Register(bodies);

			SimulationTick tick = new(
				1UL, 1L, new SimulationCalendar(1), GameSpeed.x1);

			dispatcher.Execute(tick);

			Assert.That(
				Vector3.Distance(
					movement.ObservedPosition,
					new Vector3(0f, 0f, -10f)),
				Is.LessThan(0.0001f));
		}

		[Test]
		public void Execute_MoonUsesParentPositionAtTheSameTimestamp()
		{
			OrbitalBodyState root = new(Vector3.zero);
			OrbitalBodyState planet = new(
				root, 10f, 0d, 90d, epochElapsedMinutes: 0);
			OrbitalBodyState moon = new(
				planet, 2f, 0d, 0d, epochElapsedMinutes: 0);

			OrbitalBodySimulationSystem bodies = new();

			// Even child-first registration must not use stale parent state.
			bodies.Register(moon);
			bodies.Register(planet);

			SimulationTick tick = new(
				1UL, 1L, new SimulationCalendar(1), GameSpeed.x1);

			bodies.Execute(tick);

			Assert.That(
				Vector3.Distance(moon.Position, new Vector3(2f, 0f, -10f)),
				Is.LessThan(0.0001f));
		}

		[Test]
		public void NegativeAngularSpeed_OrbitsCounterclockwiseViewedFromAbove()
		{
			OrbitalBodyState root = new(Vector3.zero);
			OrbitalBodyState planet = new(
				root,
				10f,
				0d,
				-90d,
				epochElapsedMinutes: 0);

			planet.UpdateAt(1);

			Assert.That(
				Vector3.Distance(
					planet.Position,
					new Vector3(0f, 0f, 10f)),
				Is.LessThan(0.0001f));
		}

		private sealed class PositionObserver : ISimulationSystem
		{
			private readonly OrbitalBodyState body;

			public PositionObserver(OrbitalBodyState body)
			{
				this.body = body;
			}

			public int Priority => SimulationPriorities.ShipMovement;

			public Vector3 ObservedPosition { get; private set; }

			public void Execute(in SimulationTick tick)
			{
				this.ObservedPosition = this.body.Position;
			}
		}
	}
}