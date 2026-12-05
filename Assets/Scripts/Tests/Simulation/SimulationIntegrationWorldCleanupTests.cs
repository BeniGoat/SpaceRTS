using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SpaceRTS.Models.Components;
using SpaceRTS.Services;
using SpaceRTS.Simulation;
using UnityEngine;

namespace SpaceRTS.Tests.Simulation
{
	/// <summary>
	/// Verifies fixture cleanup releases owned resources while preserving teardown failures.
	/// </summary>
	public class SimulationIntegrationWorldCleanupTests
	{
		/// <summary>
		/// Removes all fixture roots and restores global state despite a failing ship lifecycle hook.
		/// </summary>
		[Test]
		public void Dispose_WhenShipTeardownFails_CleansObjectsAndRestoresGlobals()
		{
			Dictionary<Type, object> services = ReadDictionary<object>(typeof(ServiceLocator), "services");
			Dictionary<Type, Delegate> handlers = ReadDictionary<Delegate>(typeof(EventBus), "handlers");
			Dictionary<Type, object> previousServices = new(services);
			Dictionary<Type, Delegate> previousHandlers = new(handlers);
			SimulationIntegrationWorld world = new();
			try
			{
				List<GameObject> roots = ReadRoots(world);
				BreakShipTeardown(world);
				AggregateException failure = Assert.Throws<AggregateException>(() => world.Dispose());
				Assert.AreEqual(1, failure.InnerExceptions.Count);
				Assert.IsInstanceOf<TargetInvocationException>(failure.InnerExceptions[0]);
				Assert.IsInstanceOf<NullReferenceException>(failure.InnerExceptions[0].InnerException);
				foreach (GameObject root in roots)
					Assert.IsTrue(root == null, "Every fixture-owned root must be destroyed.");
				AssertDictionaryRestored(previousServices, services);
				AssertDictionaryRestored(previousHandlers, handlers);
				Assert.DoesNotThrow(() => world.Dispose());
			}
			finally
			{
				world.Dispose();
			}
		}

		/// <summary>
		/// Removes the ship object even when its explicit destruction hook throws.
		/// </summary>
		[Test]
		public void DestroyShip_WhenLifecycleHookFails_StillDestroysShipObject()
		{
			using SimulationIntegrationWorld world = new();
			GameObject shipObject = world.Ship.gameObject;
			BreakShipTeardown(world);
			Assert.Throws<TargetInvocationException>(() => world.DestroyShip());
			Assert.IsTrue(shipObject == null, "The ship object must not survive a failed hook.");
		}

		/// <summary>
		/// Prevents repeated disposal from overwriting a newer fixture's service registrations.
		/// </summary>
		[Test]
		public void Dispose_WhenRepeated_PreservesNewerFixtureServices()
		{
			using SimulationIntegrationWorld original = new();
			original.Dispose();
			using SimulationIntegrationWorld newer = new();
			Assert.DoesNotThrow(() => original.Dispose());
			Assert.AreSame(newer.Clock, ServiceLocator.Get<ISimulationClock>());
		}

		/// <summary>
		/// Removes the active route's renderer reference to trigger a deterministic visual cleanup failure.
		/// </summary>
		/// <param name="world">The fixture whose ship teardown should fail.</param>
		private static void BreakShipTeardown(SimulationIntegrationWorld world)
		{
			world.Depart();
			ShipPathFinder path = world.Ship.GetComponent<ShipPathFinder>();
			typeof(ShipPathFinder).GetField("pathLine", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(path, null);
		}

		/// <summary>
		/// Copies the fixture's tracked roots before disposal invalidates their Unity objects.
		/// </summary>
		/// <param name="world">The fixture whose roots are inspected.</param>
		/// <returns>A copy of the tracked root references.</returns>
		private static List<GameObject> ReadRoots(SimulationIntegrationWorld world) =>
			new((List<GameObject>)typeof(SimulationIntegrationWorld)
				.GetField("objects", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(world));

		/// <summary>
		/// Reads an existing global dictionary without modifying its ownership or registrations.
		/// </summary>
		/// <typeparam name="T">The dictionary's value type.</typeparam>
		/// <param name="owner">The static dictionary owner.</param>
		/// <param name="field">The dictionary field name.</param>
		/// <returns>The existing global dictionary.</returns>
		private static Dictionary<Type, T> ReadDictionary<T>(Type owner, string field) =>
			(Dictionary<Type, T>)owner.GetField(field, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);

		/// <summary>
		/// Requires the original keys and exact registered instances to survive fixture cleanup.
		/// </summary>
		/// <typeparam name="T">The reference type stored in the dictionary.</typeparam>
		/// <param name="expected">The registrations before fixture construction.</param>
		/// <param name="actual">The registrations after disposal.</param>
		private static void AssertDictionaryRestored<T>(Dictionary<Type, T> expected, Dictionary<Type, T> actual)
			where T : class
		{
			Assert.AreEqual(expected.Count, actual.Count);
			foreach (KeyValuePair<Type, T> entry in expected)
			{
				Assert.IsTrue(actual.TryGetValue(entry.Key, out T value));
				Assert.AreSame(entry.Value, value);
			}
		}
	}
}
