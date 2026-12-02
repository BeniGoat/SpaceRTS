using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SpaceRTS.Managers.Enums;
using SpaceRTS.Models;
using SpaceRTS.Simulation;
using SpaceRTS.Simulation.State;
using UnityEditor;
using UnityEngine;

namespace SpaceRTS.Tests.Simulation
{
	/// <summary>
	/// Verifies the shared ship prefab explicitly stores migrated simulation-minute speed configuration.
	/// </summary>
	public class ShipSpeedConfigurationTests
	{
		private const string PrefabPath = "Assets/Prefabs/Ship.prefab";
		private const string SpeedField = "travelSpeedUnitsPerSimulationMinute";
		private const float ExpectedSpeed = 5f / 60f;

		/// <summary>
		/// Requires explicit migrated serialization rather than a silent fallback to the runtime default.
		/// </summary>
		[Test]
		public void ShipPrefab_ExplicitlySerializesMigratedSpeedWithoutLegacyField()
		{
			string assetPath = Path.Combine(Application.dataPath, "Prefabs/Ship.prefab");
			string yaml = File.ReadAllText(assetPath);
			Assert.IsTrue(Regex.IsMatch(yaml, @"(?m)^\s*" + SpeedField + @":\s*\S+"));
			Assert.IsFalse(Regex.IsMatch(yaml, @"(?m)^\s*travelSpeed:\s*"));
			Assert.AreEqual(ExpectedSpeed, LoadPrefabSpeed(), 0.00000001f);
		}

		/// <summary>
		/// Preserves legacy x1 tuning and clock-speed ratios using the actual prefab's configured speed.
		/// </summary>
		/// <param name="speed">The clock speed applied for one real second.</param>
		/// <param name="expectedTicks">The expected number of one-minute ticks.</param>
		/// <param name="expectedDistance">The expected travel distance in world units.</param>
		[TestCase(GameSpeed.x1, 60, 5f)]
		[TestCase(GameSpeed.x2, 120, 10f)]
		[TestCase(GameSpeed.x5, 300, 25f)]
		[TestCase(GameSpeed.x10, 600, 50f)]
		public void ShipPrefab_ConfiguredSpeedPreservesClockPacing(GameSpeed speed, int expectedTicks, float expectedDistance)
		{
			SimulationClock clock = new(new DateTime(2050, 1, 1, 0, 0, 0, DateTimeKind.Utc), 0, 1, 60d, 1000);
			ShipTravelState travel = new(Vector3.zero, Vector3.right * 1000f, LoadPrefabSpeed(), 0f);
			clock.ApplySpeedRequest(speed);
			clock.AdvanceRealSeconds(1d, tick => travel.Advance(tick.TickMinutes));
			Assert.AreEqual((ulong)expectedTicks, clock.TickSequence);
			Assert.AreEqual(expectedDistance, travel.Position.x, 0.001f);
		}

		/// <summary>
		/// Reads Unity's serialized speed from the real ship prefab without instantiating scene objects.
		/// </summary>
		/// <returns>The prefab's configured speed in world units per simulation minute.</returns>
		private static float LoadPrefabSpeed()
		{
			GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
			Assert.IsNotNull(prefab, "The shared ship prefab must exist.");
			Ship ship = prefab.GetComponent<Ship>();
			Assert.IsNotNull(ship, "The shared ship prefab must contain a Ship component.");
			SerializedObject serializedShip = new(ship);
			SerializedProperty speed = serializedShip.FindProperty(SpeedField);
			Assert.IsNotNull(speed, "The ship speed must use the simulation-minute field.");
			return speed.floatValue;
		}
	}
}
