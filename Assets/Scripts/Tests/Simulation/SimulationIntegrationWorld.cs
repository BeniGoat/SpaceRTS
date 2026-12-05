using System;
using System.Collections.Generic;
using System.Reflection;
using SpaceRTS.Factories;
using SpaceRTS.Managers;
using SpaceRTS.Models;
using SpaceRTS.Models.Components;
using SpaceRTS.Services;
using SpaceRTS.Simulation;
using SpaceRTS.Simulation.Enums;
using SpaceRTS.Simulation.State;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceRTS.Tests.Simulation
{
	/// <summary>
	/// Hosts real simulation systems with controlled time and explicit Edit Mode initialization.
	/// </summary>
	internal sealed class SimulationIntegrationWorld : IDisposable
	{
		private readonly List<GameObject> objects = new();
		private readonly Dictionary<Type, object> previousServices;
		private readonly Dictionary<Type, object> services;
		private readonly Dictionary<Type, Delegate> handlers;
		private readonly Dictionary<Type, Delegate> previousHandlers;
		private Action<SimulationTick> processTick;
		private bool disposed;

		public SimulationClockManager Manager { get; private set; }
		public MovementManager Movement { get; private set; }
		public SimulationClock Clock { get; private set; }
		public SystemBody Source { get; private set; }
		public SystemBody Destination { get; private set; }
		public ShipFactory SourceFactory { get; private set; }
		public ShipFactory DestinationFactory { get; private set; }
		public Ship Ship { get; private set; }
		public ulong? ArrivalTick { get; private set; }
		public ShipTravelState Travel => Read<ShipTravelState>(this.Ship, "travelState");
		public OrbitalSlotRegistry SourceSlots => Read<OrbitalSlotRegistry>(this.SourceFactory, "slotRegistry");
		public OrbitalSlotRegistry DestinationSlots => Read<OrbitalSlotRegistry>(this.DestinationFactory, "slotRegistry");
		public int ActiveRouteCount => Read<List<Ship>>(this.Movement, "activeShips").Count;

		/// <summary>
		/// Initializes the production pipeline and an occupied source slot without entering Play Mode.
		/// </summary>
		/// <param name="targetRadius">The destination's orbital distance from the origin.</param>
		/// <param name="angularSpeed">The destination's angular speed in degrees per simulation minute.</param>
		/// <param name="shipSpeed">The ship's speed in units per simulation minute.</param>
		/// <param name="maxTicks">The clock's per-advance tick limit.</param>
		public SimulationIntegrationWorld(float targetRadius = 20f, double angularSpeed = 0.25d,
			float shipSpeed = 2f, int maxTicks = 1000)
		{
			this.services = (Dictionary<Type, object>)typeof(ServiceLocator)
				.GetField("services", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
			this.previousServices = new Dictionary<Type, object>(this.services);
			this.handlers = (Dictionary<Type, Delegate>)typeof(EventBus)
				.GetField("handlers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
			this.previousHandlers = new Dictionary<Type, Delegate>(this.handlers);
			this.handlers.Clear();
			try
			{
				this.InitializeClock(maxTicks);
				this.InitializeBodies(targetRadius, angularSpeed);
				this.InitializeShip(shipSpeed);
			}
			catch
			{
				// Failed construction must not leave objects or static registrations behind.
				this.Dispose();
				throw;
			}
		}

		/// <summary>
		/// Initializes the clock manager and registers the real movement manager through its startup hook.
		/// </summary>
		/// <param name="maxTicks">The maximum ticks processed per clock advance.</param>
		private void InitializeClock(int maxTicks)
		{
			this.Manager = this.CreateObject("IntegrationClock").AddComponent<SimulationClockManager>();
			Write(this.Manager, "maxTicksPerFrame", maxTicks);
			Invoke(this.Manager, "Awake");
			this.Clock = (SimulationClock)ServiceLocator.Get<ISimulationClock>();
			this.processTick = (Action<SimulationTick>)Delegate.CreateDelegate(typeof(Action<SimulationTick>),
				this.Manager, typeof(SimulationClockManager).GetMethod("ProcessTick", BindingFlags.Instance | BindingFlags.NonPublic));
			this.Movement = this.CreateObject("IntegrationMovement").AddComponent<MovementManager>();
			Invoke(this.Movement, "Awake");
			Invoke(this.Movement, "Start");
		}

		/// <summary>
		/// Registers source and destination states with the manager's actual orbital-body system.
		/// </summary>
		/// <param name="radius">The destination's orbital radius.</param>
		/// <param name="angularSpeed">The destination's angular speed per simulation minute.</param>
		private void InitializeBodies(float radius, double angularSpeed)
		{
			OrbitalBodyState source = new(Vector3.zero);
			OrbitalBodyState destination = new(source, radius, 0d, angularSpeed, 0);
			this.SourceFactory = this.CreateFactory("IntegrationSource", source);
			this.DestinationFactory = this.CreateFactory("IntegrationDestination", destination);
			this.Source = this.SourceFactory.GetComponentInChildren<SystemBody>();
			this.Destination = this.DestinationFactory.GetComponentInChildren<SystemBody>();
			OrbitalBodySimulationSystem bodies = ServiceLocator.Get<OrbitalBodySimulationSystem>();
			bodies.Register(source);
			bodies.Register(destination);
		}

		/// <summary>
		/// Initializes a real factory and body while keeping rotation and slot poses presentation-only.
		/// </summary>
		/// <param name="name">The factory object's name.</param>
		/// <param name="state">The body's authoritative orbital state.</param>
		/// <returns>The initialized factory.</returns>
		private ShipFactory CreateFactory(string name, OrbitalBodyState state)
		{
			GameObject root = this.CreateObject(name);
			ShipFactory factory = root.AddComponent<ShipFactory>();
			GameObject bodyObject = new(name + "Body");
			bodyObject.transform.SetParent(root.transform, false);
			SystemBody body = bodyObject.AddComponent<SystemBody>();
			body.InitialiseOrbitalState(state);
			body.transform.position = state.Position;
			Write(factory, "maxArrivalsPerTick", 1);
			root.SetActive(true);
			Invoke(factory, "Start");
			return factory;
		}

		/// <summary>
		/// Configures a ship's presentation dependency and establishes source occupancy through the real factory.
		/// </summary>
		/// <param name="speed">The ship's speed in units per simulation minute.</param>
		private void InitializeShip(float speed)
		{
			this.Ship = this.CreateObject("IntegrationShip").AddComponent<Ship>();
			ShipPathFinder path = this.Ship.GetComponent<ShipPathFinder>();
			Write(path, "pathLine", this.Ship.GetComponent<LineRenderer>());
			Write(this.Ship, "pathFinder", path);
			Write(this.Ship, "travelSpeedUnitsPerSimulationMinute", speed);
			this.SourceFactory.TryReserveSlot(out OrbitalSlotReservation reservation);
			this.SourceFactory.CommitReservedArrival(this.Ship, reservation, 0);
		}

		/// <summary>
		/// Issues a travel order through the real movement manager.
		/// </summary>
		public void Depart() => this.Movement.SetDestination(this.Ship, this.Destination);

		/// <summary>
		/// Supplies controlled elapsed time to the production clock and tick pipeline.
		/// </summary>
		/// <param name="seconds">Elapsed real time, or zero to drain pending ticks.</param>
		public void Advance(double seconds) => this.Clock.AdvanceRealSeconds(seconds, this.DispatchTick);

		/// <summary>
		/// Executes the actual manager pipeline and records the first completed arrival tick.
		/// </summary>
		/// <param name="tick">The tick emitted by the authoritative clock.</param>
		private void DispatchTick(SimulationTick tick)
		{
			this.processTick(tick);
			// Record completion after all production systems execute; ignore removed ships.
			if (this.Ship != null && !this.ArrivalTick.HasValue && this.Ship.CurrentSystemBody == this.Destination &&
				!this.Ship.HasActiveRoute && this.Ship.LastTerminationReason == RouteTerminationReason.Arrived)
				this.ArrivalTick = tick.Sequence;
		}

		/// <summary>
		/// Invokes destruction explicitly because inactive Edit Mode objects have no automatic lifecycle guarantee.
		/// </summary>
		public void DestroyShip()
		{
			GameObject shipObject = this.Ship.gameObject;
			try
			{
				Invoke(this.Ship, "OnDestroy");
			}
			finally
			{
				Object.DestroyImmediate(shipObject);
			}
		}

		/// <summary>
		/// Destroys fixture objects and restores the static services present before construction.
		/// </summary>
		public void Dispose()
		{
			// Disposal may follow constructor failure or an earlier explicit disposal.
			if (this.disposed)
				return;
			this.disposed = true;
			List<Exception> failures = new();
			try
			{
				// Release ship ownership while factories still exist.
				if (this.Ship != null)
					TryCleanup(this.DestroyShip, failures);
				for (int index = this.objects.Count - 1; index >= 0; index--)
				{
					GameObject ownedObject = this.objects[index];
					// Ships can already have been removed by a destruction scenario.
					if (ownedObject != null)
						TryCleanup(() => Object.DestroyImmediate(ownedObject), failures);
				}
			}
			finally
			{
				this.services.Clear();
				foreach (KeyValuePair<Type, object> service in this.previousServices)
					this.services.Add(service.Key, service.Value);
				this.handlers.Clear();
				foreach (KeyValuePair<Type, Delegate> handler in this.previousHandlers)
					this.handlers.Add(handler.Key, handler.Value);
			}
			// Cleanup failures remain observable after every resource has been attempted.
			if (failures.Count > 0)
				throw new AggregateException("Simulation fixture cleanup failed.", failures);
		}

		/// <summary>
		/// Attempts cleanup and records a failure without preventing subsequent resource release.
		/// </summary>
		/// <param name="cleanup">The resource cleanup operation.</param>
		/// <param name="failures">The failures to report after cleanup completes.</param>
		private static void TryCleanup(Action cleanup, List<Exception> failures)
		{
			try
			{
				cleanup();
			}
			catch (Exception exception)
			{
				failures.Add(exception);
			}
		}

		/// <summary>
		/// Creates an inactive root whose lifetime belongs to this fixture.
		/// </summary>
		/// <param name="name">The object's descriptive name.</param>
		/// <returns>The tracked inactive object.</returns>
		private GameObject CreateObject(string name)
		{
			GameObject result = new(name);
			result.SetActive(false);
			this.objects.Add(result);
			return result;
		}

		/// <summary>
		/// Reads private state for fixture setup or independent assertions.
		/// </summary>
		/// <typeparam name="T">The field type.</typeparam>
		/// <param name="target">The component containing the field.</param>
		/// <param name="name">The field name.</param>
		/// <returns>The current field value.</returns>
		private static T Read<T>(object target, string name) =>
			(T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

		/// <summary>
		/// Sets a private configuration field without replacing production behavior.
		/// </summary>
		/// <param name="target">The object to configure.</param>
		/// <param name="name">The field name.</param>
		/// <param name="value">The configuration value.</param>
		private static void Write(object target, string name, object value) =>
			target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

		/// <summary>
		/// Invokes an explicit Unity lifecycle hook in Edit Mode.
		/// </summary>
		/// <param name="target">The component whose lifecycle hook is invoked.</param>
		/// <param name="name">The lifecycle method name.</param>
		private static void Invoke(object target, string name) =>
			target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
	}
}
