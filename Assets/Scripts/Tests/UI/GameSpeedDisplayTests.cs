using System.Reflection;
using NUnit.Framework;
using SpaceRTS.Events;
using SpaceRTS.Managers.Enums;
using SpaceRTS.Services;
using SpaceRTS.Tests.Simulation;
using SpaceRTS.UI;
using UnityEngine;

namespace SpaceRTS.Tests.UI
{
	/// <summary>
	/// Verifies authoritative speed initialization and observer re-enable behavior.
	/// </summary>
	public class GameSpeedDisplayTests
	{
		private SimulationIntegrationWorld world;
		private GameObject root;
		private GameSpeedDisplay display;

		/// <summary>
		/// Initializes an isolated clock and inactive speed display.
		/// </summary>
		[SetUp]
		public void SetUp()
		{
			try
			{
				this.world = new SimulationIntegrationWorld();
				this.root = new GameObject("TestSpeedDisplay", typeof(RectTransform));
				this.root.SetActive(false);
				this.display = this.root.AddComponent<GameSpeedDisplay>();
				Invoke(this.display, "Awake");
			}
			catch
			{
				// Release partial setup before propagating the failure.
				this.TearDown();
				throw;
			}
		}

		/// <summary>
		/// Removes subscriptions and restores the simulation world's static state.
		/// </summary>
		[TearDown]
		public void TearDown()
		{
			try
			{
				// Inactive Edit Mode components require explicit subscription cleanup.
				if (this.display != null)
					Invoke(this.display, "OnDisable");
			}
			finally
			{
				try
				{
					// Setup may have failed before creating the display object.
					if (this.root != null)
						Object.DestroyImmediate(this.root);
				}
				finally
				{
					this.world?.Dispose();
					this.world = null;
				}
			}
		}

		/// <summary>
		/// Initializes from the clock and prevents Start from overwriting the authoritative speed.
		/// </summary>
		/// <param name="speed">The effective speed before the view enables.</param>
		/// <param name="expected">The expected UI text.</param>
		[TestCase(GameSpeed.Paused, "PAUSED")]
		[TestCase(GameSpeed.x1, "")]
		[TestCase(GameSpeed.x5, "x5")]
		public void Startup_UsesClockSpeed(GameSpeed speed, string expected)
		{
			// Paused requests toggle state; preserve it when the clock already has the desired speed.
			if (this.world.Clock.EffectiveSpeed != speed)
				this.world.Clock.ApplySpeedRequest(speed);
			Assert.AreEqual(speed, this.world.Clock.EffectiveSpeed);
			Invoke(this.display, "OnEnable");
			Invoke(this.display, "Start");
			Assert.AreEqual(expected, this.ReadText());
		}

		/// <summary>
		/// Recovers speed changes missed while the view was disabled.
		/// </summary>
		[Test]
		public void ReenabledDisplay_UsesCurrentClockSpeed()
		{
			Invoke(this.display, "OnEnable");
			Invoke(this.display, "OnDisable");
			this.world.Clock.ApplySpeedRequest(GameSpeed.x10);
			Invoke(this.display, "OnEnable");
			Assert.AreEqual("x10", this.ReadText());
		}

		/// <summary>
		/// Retains immediate speed-event updates after initial synchronization.
		/// </summary>
		[Test]
		public void SpeedEvent_UpdatesDisplayWithoutStartupOverwrite()
		{
			Invoke(this.display, "OnEnable");
			EventBus.Publish(new SpeedChangedEvent { Speed = GameSpeed.x2 });
			Invoke(this.display, "Start");
			Invoke(this.display, "Update");
			Assert.AreEqual("x2", this.ReadText());
		}

		/// <summary>
		/// Reads the text through the existing component without adding assembly dependencies.
		/// </summary>
		/// <returns>The displayed speed text.</returns>
		private string ReadText()
		{
			object label = typeof(GameSpeedDisplay).GetField("speedText", BindingFlags.Instance | BindingFlags.NonPublic)
				.GetValue(this.display);
			return (string)label.GetType().GetProperty("text").GetValue(label);
		}

		/// <summary>
		/// Invokes a lifecycle hook on an inactive Edit Mode component.
		/// </summary>
		/// <param name="component">The component under test.</param>
		/// <param name="method">The lifecycle hook name.</param>
		private static void Invoke(object component, string method) => component.GetType()
			.GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);
	}
}
