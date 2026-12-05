using System.Reflection;
using NUnit.Framework;
using SpaceRTS.Events;
using SpaceRTS.Models;
using SpaceRTS.Models.Interfaces;
using SpaceRTS.Services;
using SpaceRTS.Tests.Simulation;
using SpaceRTS.UI;
using UnityEngine;

namespace SpaceRTS.Tests.UI
{
	/// <summary>
	/// Verifies runtime-generated selected-ship HUD visibility and read-only route presentation.
	/// </summary>
	public class SelectedShipTravelPanelTests
	{
		private SimulationIntegrationWorld world;
		private GameObject canvas;
		private SelectedShipTravelPanel display;
		private Transform panel;

		/// <summary>
		/// Initializes an isolated simulation world and inactive Edit Mode panel.
		/// </summary>
		[SetUp]
		public void SetUp()
		{
			try
			{
				this.world = new SimulationIntegrationWorld();
				this.canvas = new GameObject("TestTravelCanvas", typeof(RectTransform), typeof(Canvas));
				this.canvas.SetActive(false);
				this.display = this.canvas.AddComponent<SelectedShipTravelPanel>();
				Invoke(this.display, "Awake");
				Invoke(this.display, "OnEnable");
				this.panel = this.canvas.transform.Find("Selected Ship Travel");
			}
			catch
			{
				// Failed setup still owns resources; release them before propagating the failure.
				this.TearDown();
				throw;
			}
		}

		/// <summary>
		/// Releases the panel before restoring the simulation world's static services and events.
		/// </summary>
		[TearDown]
		public void TearDown()
		{
			try
			{
				// Explicit hooks preserve deterministic cleanup for inactive Edit Mode objects.
				if (this.display != null)
				{
					Invoke(this.display, "OnDisable");
					Invoke(this.display, "OnDestroy");
				}
			}
			finally
			{
				try
				{
					// Construction or explicit cleanup may already have removed the Canvas.
					if (this.canvas != null)
						Object.DestroyImmediate(this.canvas);
				}
				finally
				{
					this.world?.Dispose();
					this.world = null;
				}
			}
		}

		/// <summary>
		/// Keeps the generated panel hidden before any ship selection.
		/// </summary>
		[Test]
		public void Startup_NoSelectionHidesPanel()
		{
			Assert.IsFalse(this.panel.gameObject.activeSelf);
			Invoke(this.display, "LateUpdate");
			Assert.IsFalse(this.panel.gameObject.activeSelf);
		}

		/// <summary>
		/// Shows travel progress and updates the bar from the selected ship's authoritative metrics.
		/// </summary>
		[Test]
		public void SelectedShip_UpdatesTravelProgress()
		{
			this.SelectTravellingShip();
			Assert.IsTrue(this.panel.gameObject.activeSelf);
			Assert.IsTrue(this.panel.Find("Progress").gameObject.activeSelf);
			this.world.Clock.ApplySpeedRequest(SpaceRTS.Managers.Enums.GameSpeed.x1);
			this.world.Advance(1d / 60d);
			Invoke(this.display, "LateUpdate");
			RectTransform fill = (RectTransform)this.panel.Find("Progress/Fill");
			Assert.AreEqual(this.world.Ship.TravelProgress.Value, fill.anchorMax.x);
		}

		/// <summary>
		/// Removes route metrics and hides the progress bar after cancellation without hiding the selected ship.
		/// </summary>
		[Test]
		public void CancelledRoute_HidesProgressBar()
		{
			this.SelectTravellingShip();
			this.world.Ship.CancelTravel();
			Invoke(this.display, "LateUpdate");
			Assert.IsNull(this.world.Ship.TravelProgress);
			Assert.IsNull(this.world.Ship.EstimatedTravelMinutes);
			Assert.IsTrue(this.panel.gameObject.activeSelf);
			Assert.IsFalse(this.panel.Find("Progress").gameObject.activeSelf);
		}

		/// <summary>
		/// Hides the ship panel when selection changes to a system body.
		/// </summary>
		[Test]
		public void NonShipSelection_HidesPanel()
		{
			this.SelectTravellingShip();
			Select(this.world.Destination.GetComponent<SelectableComponent>());
			Invoke(this.display, "LateUpdate");
			Assert.IsFalse(this.panel.gameObject.activeSelf);
		}

		/// <summary>
		/// Hides the panel when the selected ship is destroyed without a selection event.
		/// </summary>
		[Test]
		public void SelectedShipDestroyed_HidesPanel()
		{
			this.SelectTravellingShip();
			this.world.DestroyShip();
			Invoke(this.display, "LateUpdate");
			Assert.IsFalse(this.panel.gameObject.activeSelf);
		}

		/// <summary>
		/// Hides the visible panel when selection is explicitly cleared.
		/// </summary>
		[Test]
		public void SelectionCleared_HidesPanel()
		{
			this.SelectTravellingShip();
			Select(null);
			Invoke(this.display, "LateUpdate");
			Assert.IsFalse(this.panel.gameObject.activeSelf);
		}

		/// <summary>
		/// Recovers the current selection when re-enabled without another selection event.
		/// </summary>
		[Test]
		public void ReenabledPanel_RecoversCurrentSelection()
		{
			this.SelectTravellingShip();
			ServiceLocator.Register<ISelectionService>(new SelectionSnapshot(this.world.Ship.GetComponent<SelectableComponent>()));
			Invoke(this.display, "OnDisable");
			Assert.IsFalse(this.panel.gameObject.activeSelf);
			Invoke(this.display, "OnEnable");
			Invoke(this.display, "LateUpdate");
			Assert.IsTrue(this.panel.gameObject.activeSelf);
		}

		/// <summary>
		/// Resolves initial selection after the service becomes available during startup.
		/// </summary>
		[Test]
		public void LateSelectionService_InitializesPanel()
		{
			Invoke(this.display, "OnDisable");
			ServiceLocator.Clear();
			Invoke(this.display, "OnEnable");
			Invoke(this.display, "LateUpdate");
			Assert.IsFalse(this.panel.gameObject.activeSelf);
			ServiceLocator.Register<ISelectionService>(new SelectionSnapshot(this.world.Ship.GetComponent<SelectableComponent>()));
			Invoke(this.display, "LateUpdate");
			Assert.IsTrue(this.panel.gameObject.activeSelf);
		}

		/// <summary>
		/// Skips text formatting for unchanged state but refreshes when a displayed name changes.
		/// </summary>
		[Test]
		public void UnchangedState_DoesNotRewriteText()
		{
			this.SelectTravellingShip();
			object label = typeof(SelectedShipTravelPanel).GetField("label", BindingFlags.Instance | BindingFlags.NonPublic)
				.GetValue(this.display);
			PropertyInfo text = label.GetType().GetProperty("text");
			text.SetValue(label, "Unchanged marker");
			Invoke(this.display, "LateUpdate");
			Assert.AreEqual("Unchanged marker", text.GetValue(label));
			this.world.Ship.name = "Renamed ship";
			Invoke(this.display, "LateUpdate");
			StringAssert.Contains("Renamed ship", (string)text.GetValue(label));
		}

		/// <summary>
		/// Supplies a fixed selection snapshot without camera or input dependencies.
		/// </summary>
		private sealed class SelectionSnapshot : ISelectionService
		{
			public ISelectable CurrentSelection { get; private set; }

			/// <summary>
			/// Initializes the current selection for UI synchronization tests.
			/// </summary>
			/// <param name="selection">The selection reported by the service.</param>
			public SelectionSnapshot(ISelectable selection) => this.CurrentSelection = selection;

			/// <inheritdoc/>
			public void Select(ISelectable selection) => this.CurrentSelection = selection;
		}

		/// <summary>
		/// Selects a ship with an active route and renders its initial summary.
		/// </summary>
		private void SelectTravellingShip()
		{
			this.world.Depart();
			Select(this.world.Ship.GetComponent<SelectableComponent>());
			Invoke(this.display, "LateUpdate");
		}

		/// <summary>
		/// Publishes selection through the production event bus.
		/// </summary>
		/// <param name="selection">The selection component, or null to clear selection.</param>
		private static void Select(SelectableComponent selection) =>
			EventBus.Publish(new SelectionChangedEvent { Selection = selection });

		/// <summary>
		/// Invokes a UI lifecycle hook explicitly for inactive Edit Mode objects.
		/// </summary>
		/// <param name="target">The panel component.</param>
		/// <param name="method">The hook to invoke.</param>
		private static void Invoke(object target, string method) =>
			target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
	}
}
