using System.Reflection;
using NUnit.Framework;
using SpaceRTS.Events;
using SpaceRTS.Models;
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
		/// <summary>
		/// Shows selected ships, updates progress, and hides non-ship, cleared, or destroyed selections.
		/// </summary>
		[Test]
		public void Selection_TracksRouteAndHidesNonShipOrDestroyedSelection()
		{
			using SimulationIntegrationWorld world = new();
			GameObject canvas = new("TestTravelCanvas", typeof(RectTransform), typeof(Canvas));
			canvas.SetActive(false);
			SelectedShipTravelPanel display = canvas.AddComponent<SelectedShipTravelPanel>();
			try
			{
				Invoke(display, "Awake");
				Invoke(display, "OnEnable");
				Transform panel = canvas.transform.Find("Selected Ship Travel");
				Assert.IsFalse(panel.gameObject.activeSelf);
				world.Depart();
				Select(world.Ship.GetComponent<SelectableComponent>());
				Invoke(display, "LateUpdate");
				Assert.IsTrue(panel.gameObject.activeSelf);
				Assert.IsTrue(panel.Find("Progress").gameObject.activeSelf);
				world.Clock.ApplySpeedRequest(SpaceRTS.Managers.Enums.GameSpeed.x1);
				world.Advance(1d / 60d);
				Invoke(display, "LateUpdate");
				RectTransform fill = (RectTransform)panel.Find("Progress/Fill");
				Assert.AreEqual(world.Ship.TravelProgress.Value, fill.anchorMax.x);
				world.Ship.CancelTravel();
				Invoke(display, "LateUpdate");
				Assert.IsNull(world.Ship.TravelProgress);
				Assert.IsNull(world.Ship.EstimatedTravelMinutes);
				Assert.IsFalse(panel.Find("Progress").gameObject.activeSelf);
				Select(world.Destination.GetComponent<SelectableComponent>());
				Invoke(display, "LateUpdate");
				Assert.IsFalse(panel.gameObject.activeSelf);
				Select(world.Ship.GetComponent<SelectableComponent>());
				world.DestroyShip();
				Invoke(display, "LateUpdate");
				Assert.IsFalse(panel.gameObject.activeSelf);
				Select(null);
				Invoke(display, "LateUpdate");
				Assert.IsFalse(panel.gameObject.activeSelf);
			}
			finally
			{
				Invoke(display, "OnDisable");
				Invoke(display, "OnDestroy");
				Object.DestroyImmediate(canvas);
			}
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
