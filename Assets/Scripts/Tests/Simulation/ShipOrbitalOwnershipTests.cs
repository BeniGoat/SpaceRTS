using System.Reflection;
using NUnit.Framework;
using SpaceRTS.Factories;
using SpaceRTS.Models;
using SpaceRTS.Models.Components;
using SpaceRTS.Models.Interfaces;
using SpaceRTS.Simulation;
using SpaceRTS.Simulation.Enums;
using SpaceRTS.Simulation.State;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpaceRTS.Tests.Simulation
{
	/// <summary>
	/// Verifies ship orbital ownership behavior across reservation, arrival commitment, spawning, route termination, and
	/// destruction cleanup.
	/// </summary>
	/// <remarks>Covers success and failure paths to ensure slot registry state, ownership assignment, and route
	/// state remain consistent when arrivals retry, fail, or are cancelled.</remarks>
	public class ShipOrbitalOwnershipTests
	{
		private GameObject factoryObject;
		private GameObject shipObject;
		private ShipFactory factory;
		private SystemBody body;
		private Ship ship;
		private OrbitalSlotRegistry registry;

		[SetUp]
		public void SetUp()
		{
			// Initialize inactive scene objects explicitly so tests do not depend on Start ordering.
			this.factoryObject = new GameObject("OwnershipTestFactory");
			this.factoryObject.SetActive(false);
			this.factory = this.factoryObject.AddComponent<ShipFactory>();
			GameObject bodyObject = new("OwnershipTestBody");
			bodyObject.SetActive(false);
			bodyObject.transform.SetParent(this.factoryObject.transform, false);
			this.body = bodyObject.AddComponent<SystemBody>();
			this.body.InitialiseOrbitalState(new OrbitalBodyState(Vector3.zero));

			ShipOrbitController controller = this.factoryObject.GetComponent<ShipOrbitController>();
			controller.Initialise(this.body);
			this.registry = new OrbitalSlotRegistry(4);
			SetField(this.factory, "sourceBody", this.body);
			SetField(this.factory, "orbitController", controller);
			SetField(this.factory, "slotRegistry", this.registry);
			SetField(this.factory, "arrivalGate", new ArrivalPlacementGate(4));

			this.shipObject = new GameObject("OwnershipTestShip");
			this.shipObject.SetActive(false);
			this.ship = this.shipObject.AddComponent<Ship>();
			this.ship.transform.position = new Vector3(0.1f, 0f, 0f);
			ShipPathFinder pathFinder = this.shipObject.GetComponent<ShipPathFinder>();
			SetField(pathFinder, "pathLine", this.shipObject.GetComponent<LineRenderer>());
			SetField(this.ship, "pathFinder", pathFinder);
		}

		[TearDown]
		public void TearDown()
		{
			if (this.shipObject != null)
				Object.DestroyImmediate(this.shipObject);
			if (this.factoryObject != null)
				Object.DestroyImmediate(this.factoryObject);
		}

		[Test]
		public void DirectArrival_RecordsOwnershipAndEndsRouteBeforeReturningSuccess()
		{
			OrbitalSlotReservation reservation = this.PrepareArrival();

			ArrivalAttemptResult result = this.factory.CommitReservedArrival(this.ship, reservation, 1);

			Assert.AreEqual(ArrivalAttemptResult.Succeeded, result);
			this.AssertOwnership(this.ship);
			Assert.IsFalse(this.ship.HasActiveRoute);
			Assert.AreEqual(RouteTerminationReason.Arrived, this.ship.LastTerminationReason);
			Assert.IsNull(GetField<ShipTravelState>(this.ship, "travelState"));
			Assert.IsNull(GetField<ShipFactory>(this.ship, "destinationFactory"));
			Assert.IsFalse(GetField<OrbitalSlotReservation>(this.ship, "destinationReservation").IsValid);
			Assert.IsFalse(this.shipObject.GetComponent<LineRenderer>().enabled);
			Assert.AreEqual(0, this.registry.ReservedCount);
			Assert.AreEqual(1, this.registry.OccupiedCount);
		}

		[Test]
		public void Arrival_ExceptionRegressionCoverage_InsertionPoint()
		{
			Assert.Pass("Insertion point for arrival exception regression coverage.");
		}

		/// <summary>Verifies post-commit failures restore ownership, pose, and capacity before retry or cancellation.</summary>
		/// <param name="retry">Whether to retry successfully rather than cancel after rollback.</param>
		[TestCase(true)]
		[TestCase(false)]
		public void Arrival_PostCommitExceptionRestoresReservationAndCapacity(bool retry)
		{
			SetField(this.factory, "arrivalGate", new ArrivalPlacementGate(4, 1));
			Assert.IsTrue(this.registry.TryOccupyNext(out OrbitalOccupiedSlot otherOccupancy));
			Assert.IsTrue(this.registry.TryReserve(out OrbitalSlotReservation otherReservation));
			OrbitalSlotReservation reservation = this.PrepareArrival();
			ShipTravelState travel = GetField<ShipTravelState>(this.ship, "travelState");
			Vector3 position = this.ship.transform.localPosition;
			Quaternion rotation = this.ship.transform.localRotation;
			Vector3 scale = this.ship.transform.localScale;
			Transform parent = this.ship.transform.parent;
			ShipPathFinder pathFinder = this.shipObject.GetComponent<ShipPathFinder>();
			SetField(pathFinder, "pathLine", null);
			try
			{
				Assert.Throws<global::System.NullReferenceException>(() =>
					this.factory.CommitReservedArrival(this.ship, reservation, 1));
				Assert.IsTrue(this.registry.IsValidReservation(reservation));
				Assert.IsTrue(this.registry.IsValidReservation(otherReservation));
				Assert.IsTrue(this.registry.IsValidOccupiedSlot(otherOccupancy));
				Assert.AreEqual(2, this.registry.ReservedCount);
				Assert.AreEqual(1, this.registry.OccupiedCount);
				Assert.IsTrue(this.ship.IsAwaitingOrbitalInsertion);
				Assert.AreSame(travel, GetField<ShipTravelState>(this.ship, "travelState"));
				Assert.AreEqual(reservation, GetField<OrbitalSlotReservation>(this.ship, "destinationReservation"));
				Assert.IsNull(this.ship.CurrentSystemBody);
				Assert.IsNull(GetField<ShipFactory>(this.ship, "occupiedFactory"));
				Assert.IsFalse(GetField<OrbitalOccupiedSlot>(this.ship, "occupiedSlot").IsValid);
				Assert.AreEqual(RouteTerminationReason.None, this.ship.LastTerminationReason);
				Assert.AreSame(parent, this.ship.transform.parent);
				Assert.AreEqual(position, this.ship.transform.localPosition);
				Assert.AreEqual(rotation, this.ship.transform.localRotation);
				Assert.AreEqual(scale, this.ship.transform.localScale);
			}
			finally
			{
				SetField(pathFinder, "pathLine", this.shipObject.GetComponent<LineRenderer>());
			}

			ArrivalPlacementGate gate = GetField<ArrivalPlacementGate>(this.factory, "arrivalGate");
			Assert.IsFalse(gate.IsBlocked(reservation.SlotIndex, 1));
			if (retry)
			{
				Assert.AreEqual(ArrivalAttemptResult.Succeeded, this.ship.AttemptOrbitalInsertion(1));
				this.AssertOwnership(this.ship);
				Assert.IsTrue(gate.IsBlocked(otherReservation.SlotIndex, 1));
				Assert.AreEqual(2, this.registry.OccupiedCount);
			}
			else
			{
				this.ship.CancelTravel();
				Assert.AreEqual(RouteTerminationReason.Cancelled, this.ship.LastTerminationReason);
				Assert.IsFalse(this.registry.IsValidReservation(reservation));
				Assert.AreEqual(1, this.registry.OccupiedCount);
			}
			Assert.AreEqual(1, this.registry.ReservedCount);
		}

		[Test]
		public void Spawn_InstantiationExceptionReleasesOnlyAllocatedSlot()
		{
			Assert.IsTrue(this.registry.TryOccupyNext(out _));
			Assert.IsTrue(this.registry.TryReserve(out OrbitalSlotReservation existingReservation));
			SetField(this.factory, "shipPrefab", null);

			Assert.Catch(() => this.factory.GenerateShipInOrbit());

			Assert.AreEqual(1, this.registry.OccupiedCount);
			Assert.AreEqual(1, this.registry.ReservedCount);
			Assert.IsTrue(this.registry.IsValidReservation(existingReservation));
			Assert.IsTrue(this.registry.TryOccupyNext(out OrbitalOccupiedSlot reused));
			Assert.AreEqual(2, reused.SlotIndex);
		}

		[Test, Category("EditMode")]
		public void Spawn_PlacementExceptionDestroysPartialShipAndPropagatesOriginalException()
		{
			Assert.IsFalse(Application.isPlaying, "Run this immediate-destruction test in Unity Edit Mode.");
			SetField(this.factory, "shipPrefab", this.ship);
			ThrowingOrbitalLayout layout = new(this.ship.name + "(Clone)");
			SetField(this.factoryObject.GetComponent<ShipOrbitController>(), "layoutStrategy", layout);
			try
			{
				global::System.InvalidOperationException exception =
					Assert.Throws<global::System.InvalidOperationException>(() => this.factory.GenerateShipInOrbit());

				Assert.AreSame(layout.Failure, exception);
				Assert.IsFalse(ReferenceEquals(layout.PartialShip, null));
				Assert.AreEqual(0, this.registry.OccupiedCount);
				Assert.IsTrue(this.registry.TryOccupyNext(out OrbitalOccupiedSlot reused));
				Assert.AreEqual(0, reused.SlotIndex);
				Assert.IsTrue(layout.PartialShip == null);
				Assert.AreEqual(1, this.registry.OccupiedCount);
			}
			finally
			{
				if (layout.PartialShip != null)
					Object.DestroyImmediate(layout.PartialShip.gameObject);
			}
		}

		[Test, Category("EditMode")]
		public void Spawn_PlacementReturningFalseReleasesSlotAndDestroysPartialShip()
		{
			Assert.IsFalse(Application.isPlaying, "Run this immediate-destruction test in Unity Edit Mode.");
			SetField(this.factory, "shipPrefab", this.ship);
			SetField(this.factoryObject.GetComponent<ShipOrbitController>(), "sourceBody", null);
			int shipCount = Resources.FindObjectsOfTypeAll<Ship>().Length;

			Assert.IsNull(this.factory.GenerateShipInOrbit());

			Assert.AreEqual(0, this.registry.OccupiedCount);
			Assert.AreEqual(shipCount, Resources.FindObjectsOfTypeAll<Ship>().Length);
		}

		[Test]
		public void ClearedOwnership_DestructionDoesNotReleaseReusedSlot()
		{
			OrbitalSlotReservation reservation = this.PrepareArrival();
			Assert.AreEqual(ArrivalAttemptResult.Succeeded,
				this.factory.CommitReservedArrival(this.ship, reservation, 1));
			OrbitalOccupiedSlot original = GetField<OrbitalOccupiedSlot>(this.ship, "occupiedSlot");

			this.ship.ClearOrbitalOwnership();
			Assert.IsTrue(this.registry.ReleaseOccupied(original));
			Assert.IsTrue(this.registry.TryOccupyNext(out OrbitalOccupiedSlot replacement));
			Assert.AreEqual(original.SlotIndex, replacement.SlotIndex);
			typeof(Ship).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
				.Invoke(this.ship, null);

			Assert.AreEqual(1, this.registry.OccupiedCount);
			Assert.IsNull(this.ship.CurrentSystemBody);
		}

		[Test]
		public void DirectArrival_IdleShipDoesNotNeedCallerOwnershipAssignment()
		{
			Assert.IsTrue(this.factory.TryReserveSlot(out OrbitalSlotReservation reservation));

			Assert.AreEqual(ArrivalAttemptResult.Succeeded,
				this.factory.CommitReservedArrival(this.ship, reservation, 1));

			this.AssertOwnership(this.ship);
			Assert.AreEqual(RouteTerminationReason.None, this.ship.LastTerminationReason);
		}

		[Test]
		public void Retry_PreservesRouteReservationAndPoseUntilSuccessfulArrival()
		{
			OrbitalSlotReservation reservation = this.PrepareArrival();
			Vector3 position = this.ship.transform.position;
			Quaternion rotation = this.ship.transform.rotation;
			Transform parent = this.ship.transform.parent;
			this.factory.SetArrivalSuspended(true);

			Assert.AreEqual(ArrivalAttemptResult.RetryPending, this.ship.AttemptOrbitalInsertion(1));
			Assert.IsTrue(this.ship.IsAwaitingOrbitalInsertion);
			Assert.IsNull(this.ship.CurrentSystemBody);
			Assert.IsNull(GetField<ShipFactory>(this.ship, "occupiedFactory"));
			Assert.IsTrue(this.registry.IsValidReservation(reservation));
			Assert.AreEqual(0, this.registry.OccupiedCount);
			Assert.AreEqual(position, this.ship.transform.position);
			Assert.AreEqual(rotation, this.ship.transform.rotation);
			Assert.AreSame(parent, this.ship.transform.parent);

			this.factory.SetArrivalSuspended(false);
			Assert.AreEqual(ArrivalAttemptResult.Succeeded, this.ship.AttemptOrbitalInsertion(2));
			this.AssertOwnership(this.ship);
			Assert.IsFalse(this.ship.HasActiveRoute);
		}

		[Test]
		public void Spawn_RecordsCompleteOwnershipBeforeReturningShip()
		{
			SetField(this.factory, "shipPrefab", this.ship);

			Ship spawned = this.factory.GenerateShipInOrbit();

			Assert.IsNotNull(spawned);
			this.AssertOwnership(spawned);
			Assert.IsFalse(spawned.HasActiveRoute);
			Assert.AreEqual(1, this.registry.OccupiedCount);
		}

		[Test]
		public void DestructionCleanup_UsesExplicitOwnerWhenFactoryIsInactive()
		{
			OrbitalSlotReservation reservation = this.PrepareArrival();
			Assert.AreEqual(ArrivalAttemptResult.Succeeded,
				this.factory.CommitReservedArrival(this.ship, reservation, 1));
			Assert.IsFalse(this.factoryObject.activeInHierarchy);

			// Inactive test objects have not entered Play Mode; invoke the lifecycle hook explicitly.
			typeof(Ship).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
				.Invoke(this.ship, null);

			Assert.AreEqual(0, this.registry.OccupiedCount);
			Assert.IsNull(this.ship.CurrentSystemBody);
			Assert.IsNull(GetField<ShipFactory>(this.ship, "occupiedFactory"));
		}

		[Test]
		public void CurrentSystemBody_HasNoPublicSetter()
		{
			Assert.IsNull(typeof(Ship).GetProperty(nameof(Ship.CurrentSystemBody)).GetSetMethod());
		}

		[Test]
		public void StaleOwnership_DestructionCannotReleaseReplacementShipSlot()
		{
			OrbitalSlotReservation reservation = this.PrepareArrival();
			Assert.AreEqual(ArrivalAttemptResult.Succeeded,
				this.factory.CommitReservedArrival(this.ship, reservation, 1));
			OrbitalOccupiedSlot previous = GetField<OrbitalOccupiedSlot>(this.ship, "occupiedSlot");
			Assert.IsTrue(this.registry.ReleaseOccupied(previous));
			Assert.IsTrue(this.registry.TryOccupyNext(out OrbitalOccupiedSlot replacement));

			typeof(Ship).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
				.Invoke(this.ship, null);

			Assert.IsTrue(this.registry.IsValidOccupiedSlot(replacement));
			Assert.AreEqual(1, this.registry.OccupiedCount);
			Assert.IsNull(this.ship.CurrentSystemBody);
		}

		[Test]
		public void OwnershipAssignment_RejectsWrongRegistryBeforeChangingShip()
		{
			OrbitalSlotRegistry otherRegistry = new(1);
			Assert.IsTrue(otherRegistry.TryOccupyNext(out OrbitalOccupiedSlot foreign));
			Assert.Throws<global::System.InvalidOperationException>(() =>
				this.ship.SetInOrbit(this.factory, this.body, foreign));
			Assert.IsNull(this.ship.CurrentSystemBody);
			Assert.IsNull(GetField<ShipFactory>(this.ship, "occupiedFactory"));
			Assert.IsTrue(otherRegistry.IsValidOccupiedSlot(foreign));
		}

		[Test]
		public void IdleRoute_InsertionReturnsNotAttemptedRatherThanSuccess()
		{
			Assert.AreEqual(ShipRoutePhase.Idle, this.ship.RoutePhase);
			Assert.AreEqual(ArrivalAttemptResult.NotAttempted, this.ship.AttemptOrbitalInsertion(1));
			Assert.AreEqual(RouteTerminationReason.None, this.ship.LastTerminationReason);
		}

		[Test]
		public void UnavailableDestination_ReturnsFailureAndEndsRoute()
		{
			this.PrepareArrival();
			SetField(this.ship, "destinationBody", null);
			Assert.AreEqual(ArrivalAttemptResult.DestinationUnavailable, this.ship.AttemptOrbitalInsertion(1));
			Assert.IsFalse(this.ship.HasActiveRoute);
			Assert.AreEqual(RouteTerminationReason.DestinationUnavailable, this.ship.LastTerminationReason);
			Assert.AreEqual(0, this.registry.CommittedCount);
		}

		[Test]
		public void CancelledTravel_CacheRetainsPositionWithoutFollowingPresentation()
		{
			this.PrepareArrival();
			Vector3 authoritativeTravelPosition = GetField<ShipTravelState>(this.ship, "travelState").Position;
			this.ship.CancelTravel();
			this.ship.transform.position = Vector3.one * 100f;
			Assert.AreEqual(authoritativeTravelPosition, GetField<Vector3>(this.ship, "lastPosition"));
			Assert.AreEqual(ShipRoutePhase.Idle, this.ship.RoutePhase);
		}

		[Test]
		public void IdleDestruction_DoesNotOverwriteRouteHistory()
		{
			this.PrepareArrival();
			this.ship.CancelTravel();
			typeof(Ship).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
				.Invoke(this.ship, null);
			Assert.AreEqual(RouteTerminationReason.Cancelled, this.ship.LastTerminationReason);
		}

		[Test]
		public void Arrival_RejectsReplacementOfExistingOccupancy()
		{
			Assert.IsTrue(this.factory.TryReserveSlot(out OrbitalSlotReservation first));
			Assert.AreEqual(ArrivalAttemptResult.Succeeded,
				this.factory.CommitReservedArrival(this.ship, first, 1));
			Assert.IsTrue(this.factory.TryReserveSlot(out OrbitalSlotReservation second));

			Assert.Throws<global::System.InvalidOperationException>(() =>
				this.factory.CommitReservedArrival(this.ship, second, 2));

			this.AssertOwnership(this.ship);
			Assert.AreEqual(1, this.registry.OccupiedCount);
			Assert.IsTrue(this.registry.IsValidReservation(second));
		}

		[Test]
		public void Arrival_RejectsReservationDifferentFromActiveRoute()
		{
			OrbitalSlotReservation routeReservation = this.PrepareArrival();
			Assert.IsTrue(this.factory.TryReserveSlot(out OrbitalSlotReservation other));

			Assert.Throws<global::System.InvalidOperationException>(() =>
				this.factory.CommitReservedArrival(this.ship, other, 1));

			Assert.IsTrue(this.ship.IsAwaitingOrbitalInsertion);
			Assert.IsTrue(this.registry.IsValidReservation(routeReservation));
			Assert.IsTrue(this.registry.IsValidReservation(other));
			Assert.AreEqual(0, this.registry.OccupiedCount);
		}

		[Test]
		public void Departure_UsesBodyCenterAndIgnoresVisualSlotAndTargetTransforms()
		{
			GameObject destination = CreateDestination(out SystemBody target, out _, out _);
			try
			{
				OrbitalSlotReservation reservation = this.PrepareArrival();
				Assert.AreEqual(ArrivalAttemptResult.Succeeded,
					this.factory.CommitReservedArrival(this.ship, reservation, 1));
				this.body.transform.SetPositionAndRotation(Vector3.one * 100f, Quaternion.Euler(40f, 60f, 80f));
				this.ship.transform.position = Vector3.one * 500f;
				target.transform.position = Vector3.one * -500f;

				Assert.IsTrue(this.ship.SetDestination(target));
				ShipTravelState state = GetField<ShipTravelState>(this.ship, "travelState");
				Assert.AreEqual(Vector3.zero, state.Position);
				Assert.AreEqual(Vector3.right * 20f, state.DestinationPosition);
				Assert.AreEqual(state.Position, this.ship.transform.position);
				Assert.AreEqual(0, this.registry.OccupiedCount);
				Assert.IsNull(this.ship.transform.parent);
			}
			finally
			{
				this.ship.CancelTravel();
				Object.DestroyImmediate(destination);
			}
		}

		[Test]
		public void Retarget_UsesTravelPositionAndReleasesPreviousReservation()
		{
			this.PrepareArrival();
			Vector3 position = GetField<ShipTravelState>(this.ship, "travelState").Position;
			this.ship.transform.position = Vector3.one * 100f;
			GameObject destination = CreateDestination(out SystemBody target, out _, out OrbitalSlotRegistry targetRegistry);
			try
			{
				Assert.IsTrue(this.ship.SetDestination(target));
				Assert.AreEqual(position, GetField<ShipTravelState>(this.ship, "travelState").Position);
				Assert.AreEqual(0, this.registry.ReservedCount);
				Assert.AreEqual(1, targetRegistry.ReservedCount);
			}
			finally
			{
				this.ship.CancelTravel();
				Object.DestroyImmediate(destination);
			}
		}

		[Test]
		public void UninitializedDestination_RejectsOrderWithoutChangingExistingRoute()
		{
			OrbitalSlotReservation reservation = this.PrepareArrival();
			GameObject destination = CreateDestination(out SystemBody target, out _, out OrbitalSlotRegistry targetRegistry);
			try
			{
				SetField(target, "orbitalState", null);
				Assert.Throws<global::System.InvalidOperationException>(() => { _ = target.SimulationPosition; });
				Assert.IsFalse(this.ship.SetDestination(target));
				Assert.IsTrue(this.ship.IsAwaitingOrbitalInsertion);
				Assert.IsTrue(this.registry.IsValidReservation(reservation));
				Assert.AreEqual(0, targetRegistry.CommittedCount);
			}
			finally
			{
				Object.DestroyImmediate(destination);
			}
		}

		[Test]
		public void PendingInsertion_MovingBodyResumesTravelBeforeInsertionAndRetainsReservation()
		{
			OrbitalBodyState moving = new(new OrbitalBodyState(Vector3.zero), 10f, 0d, 180d, 0);
			SetField(this.body, "orbitalState", moving);
			this.ship.transform.position = moving.Position;
			OrbitalSlotReservation reservation = this.PrepareArrival();
			this.factory.SetArrivalSuspended(true);
			Assert.AreEqual(ArrivalAttemptResult.RetryPending, this.ship.AttemptOrbitalInsertion(1));
			this.factory.SetArrivalSuspended(false);
			moving.UpdateAt(1);
			this.body.transform.position = Vector3.one * 1000f;
			this.ship.ProcessTravelTick(1);

			Assert.AreEqual(ShipRoutePhase.Travelling, this.ship.RoutePhase);
			Assert.AreEqual(ArrivalAttemptResult.NotAttempted, this.ship.AttemptOrbitalInsertion(2));
			Assert.IsTrue(this.registry.IsValidReservation(reservation));
			ShipTravelState state = GetField<ShipTravelState>(this.ship, "travelState");
			Assert.AreEqual(moving.Position, state.DestinationPosition);
			Assert.AreEqual(9f, state.Position.x, 0.0001f);

			moving.UpdateAt(2);
			this.ship.ProcessTravelTick(1);
			Assert.AreEqual(ArrivalAttemptResult.Succeeded, this.ship.AttemptOrbitalInsertion(3));
			this.AssertOwnership(this.ship);
		}

		private static GameObject CreateDestination(out SystemBody target, out ShipFactory factory, out OrbitalSlotRegistry registry)
		{
			GameObject root = new("DestinationFactory");
			root.SetActive(false);
			factory = root.AddComponent<ShipFactory>();
			GameObject bodyObject = new("DestinationBody");
			bodyObject.SetActive(false);
			bodyObject.transform.SetParent(root.transform, false);
			target = bodyObject.AddComponent<SystemBody>();
			target.InitialiseOrbitalState(new OrbitalBodyState(Vector3.right * 20f));
			ShipOrbitController controller = root.GetComponent<ShipOrbitController>();
			controller.Initialise(target);
			registry = new OrbitalSlotRegistry(4);
			SetField(factory, "sourceBody", target);
			SetField(factory, "orbitController", controller);
			SetField(factory, "slotRegistry", registry);
			SetField(factory, "arrivalGate", new ArrivalPlacementGate(4));
			root.SetActive(true);
			return root;
		}

		private OrbitalSlotReservation PrepareArrival()
		{
			Assert.IsTrue(this.factory.TryReserveSlot(out OrbitalSlotReservation reservation));
			SetField(this.ship, "destinationFactory", this.factory);
			SetField(this.ship, "destinationBody", this.body);
			SetField(this.ship, "destinationReservation", reservation);
			SetField(this.ship, "routePhase", ShipRoutePhase.AwaitingOrbitalInsertion);
			SetField(this.ship, "travelState", new ShipTravelState(
				this.ship.transform.position, this.body.SimulationPosition, 1f, this.body.OrbitalRadius));
			this.shipObject.GetComponent<ShipPathFinder>().ShowPath(this.body.transform);
			return reservation;
		}

		private void AssertOwnership(Ship ownedShip)
		{
			Assert.AreSame(this.body, ownedShip.CurrentSystemBody);
			Assert.AreSame(this.factory, GetField<ShipFactory>(ownedShip, "occupiedFactory"));
			Assert.IsTrue(this.registry.IsValidOccupiedSlot(GetField<OrbitalOccupiedSlot>(ownedShip, "occupiedSlot")));
			Assert.AreEqual(ownedShip.transform.position, GetField<Vector3>(ownedShip, "lastPosition"));
		}

		private static void SetField(object target, string name, object value) =>
			target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

		private static T GetField<T>(object target, string name) =>
			(T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

		private sealed class ThrowingOrbitalLayout : IOrbitalLayoutStrategy
		{
			private readonly string cloneName;
			public global::System.InvalidOperationException Failure { get; } = new("Placement failed.");
			public Ship PartialShip { get; private set; }

			public ThrowingOrbitalLayout(string cloneName)
			{
				this.cloneName = cloneName;
			}

			public (Quaternion localRotation, Vector3 localPosition) CalculateLocalPose(
				int slotIndex, int slotCount, float orbitalRadius)
			{
				foreach (Ship candidate in Resources.FindObjectsOfTypeAll<Ship>())
				{
					if (candidate.name == this.cloneName)
						this.PartialShip = candidate;
				}
				throw this.Failure;
			}
		}
	}
}
