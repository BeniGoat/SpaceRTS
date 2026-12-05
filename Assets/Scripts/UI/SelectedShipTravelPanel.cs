using System.Globalization;
using SpaceRTS.Events;
using SpaceRTS.Models;
using SpaceRTS.Services;
using SpaceRTS.Simulation;
using SpaceRTS.Simulation.Enums;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceRTS.UI
{
	/// <summary>
	/// Creates a compact selected-ship HUD under the existing Canvas without authoritative simulation updates.
	/// </summary>
	[RequireComponent(typeof(Canvas))]
	public class SelectedShipTravelPanel : MonoBehaviour
	{
		private GameObject panel;
		private TextMeshProUGUI label;
		private Image fill;
		private Ship selectedShip;
		private ISimulationClock simulationClock;
		private bool selectionSynchronized;
		private TravelPanelDisplayState? lastRenderedState;

		/// <summary>
		/// Captures the presentation inputs used to detect changes before rendering.
		/// </summary>
		private readonly struct TravelPanelDisplayState
		{
			private Ship Ship { get; }
			private string Name { get; }
			private ShipRoutePhase Phase { get; }
			private bool InOrbit { get; }
			private float? Progress { get; }
			private double? RemainingMinutes { get; }
			private ISimulationClock Clock { get; }
			private long? ElapsedMinutes { get; }
			private bool Paused { get; }

			/// <summary>
			/// Captures the selected ship and clock values for the current frame.
			/// </summary>
			/// <param name="ship">The selected ship supplying route presentation values.</param>
			/// <param name="clock">The simulation clock, or null before it becomes available.</param>
			public TravelPanelDisplayState(Ship ship, ISimulationClock clock)
			{
				this.Ship = ship;
				this.Name = ship.name;
				this.Phase = ship.RoutePhase;
				this.InOrbit = ship.CurrentSystemBody != null;
				this.Progress = ship.TravelProgress;
				this.RemainingMinutes = ship.EstimatedTravelMinutes;
				this.Clock = clock;
				this.ElapsedMinutes = clock?.Calendar.ElapsedMinutes;
				this.Paused = clock?.IsPaused == true;
			}

			/// <summary>
			/// Determines whether all captured presentation inputs match another snapshot.
			/// </summary>
			/// <param name="other">The snapshot to compare.</param>
			/// <returns>True when rendering inputs are unchanged; otherwise, false.</returns>
			public bool Matches(TravelPanelDisplayState other) =>
				this.Ship == other.Ship &&
				this.Name == other.Name &&
				this.Phase == other.Phase &&
				this.InOrbit == other.InOrbit &&
				this.Progress == other.Progress &&
				this.RemainingMinutes == other.RemainingMinutes &&
				this.Clock == other.Clock &&
				this.ElapsedMinutes == other.ElapsedMinutes &&
				this.Paused == other.Paused;
		}

		/// <summary>
		/// Creates the presentation hierarchy at runtime.
		/// </summary>
		private void Awake()
		{
			RectTransform root = CreateRect("Selected Ship Travel", this.transform, new Vector2(380f, 180f));
			root.anchorMin = root.anchorMax = root.pivot = Vector2.zero;
			root.anchoredPosition = new Vector2(20f, 20f);
			this.panel = root.gameObject;
			Image background = root.gameObject.AddComponent<Image>();
			background.color = new Color(0.02f, 0.04f, 0.08f, 0.9f);
			background.raycastTarget = false;
			this.CreateLabel(root);
			this.CreateProgressBar(root);
			this.panel.SetActive(false);
		}

		/// <summary>
		/// Subscribes to the existing selection event.
		/// </summary>
		private void OnEnable()
		{
			this.selectionSynchronized = false;
			this.lastRenderedState = null;
			this.simulationClock = null;
			EventBus.Subscribe<SelectionChangedEvent>(this.HandleSelection);
			this.SynchronizeSelection();
		}

		/// <summary>
		/// Removes selection subscriptions when the HUD is disabled.
		/// </summary>
		private void OnDisable()
		{
			EventBus.Unsubscribe<SelectionChangedEvent>(this.HandleSelection);
			this.selectedShip = null;
			// The child may already have been destroyed during scene teardown.
			if (this.panel != null)
				this.panel.SetActive(false);
		}

		/// <summary>
		/// Removes the generated hierarchy when this component is removed.
		/// </summary>
		private void OnDestroy()
		{
			// Scene destruction may already have removed the generated child.
			if (this.panel == null)
				return;
			// Edit Mode tests require immediate cleanup; runtime destruction remains deferred.
			if (Application.isPlaying)
				Destroy(this.panel);
			else
				DestroyImmediate(this.panel);
		}

		/// <summary>
		/// Resolves ship selections without changing the gameplay selection service.
		/// </summary>
		/// <param name="evt">The selected object, or null when selection is cleared.</param>
		private void HandleSelection(SelectionChangedEvent evt)
		{
			Transform selected = evt.Selection?.GetTransform();
			this.selectedShip = selected != null ? selected.GetComponent<Ship>() : null;
			this.selectionSynchronized = true;
			this.lastRenderedState = null;
		}

		/// <summary>
		/// Resolves initial selection once without replacing later selection events.
		/// </summary>
		private void SynchronizeSelection()
		{
			// A received event already supplies the current selection, even during startup.
			if (this.selectionSynchronized)
				return;
			// Retry on subsequent frames when the selection service has not awakened yet.
			if (ServiceLocator.TryGet<ISelectionService>(out var selection))
				this.HandleSelection(new SelectionChangedEvent { Selection = selection.CurrentSelection });
		}

		/// <summary>
		/// Renders the final post-simulation state and hides destroyed or non-ship selections.
		/// </summary>
		private void LateUpdate()
		{
			this.SynchronizeSelection();
			bool visible = this.selectedShip != null;
			// Avoid repeated hierarchy activation when visibility has not changed.
			if (this.panel.activeSelf != visible)
				this.panel.SetActive(visible);
			// Only selected ships have travel information to render.
			if (!visible)
				return;
			// Cache the immutable clock dependency after startup resolution succeeds.
			if (this.simulationClock == null)
				ServiceLocator.TryGet(out this.simulationClock);
			var state = new TravelPanelDisplayState(this.selectedShip, this.simulationClock);
			// Skip formatting and UI writes when all inputs to the summary remain unchanged.
			if (this.lastRenderedState.HasValue && this.lastRenderedState.Value.Matches(state))
				return;
			this.lastRenderedState = state;
			this.fill.rectTransform.anchorMax = new Vector2(this.selectedShip.TravelProgress ?? 0f, 1f);
			this.fill.transform.parent.gameObject.SetActive(this.selectedShip.HasActiveRoute);
			this.label.text = this.BuildLabel(this.simulationClock);
		}

		/// <summary>
		/// Builds lifecycle-aware text that distinguishes travel estimates from successful insertion.
		/// </summary>
		/// <param name="clock">The current simulation clock, if available.</param>
		/// <returns>The selected ship's travel summary.</returns>
		private string BuildLabel(ISimulationClock clock)
		{
			string name = this.selectedShip.name;
			// Idle ships have no active-route metrics or ETA.
			if (!this.selectedShip.HasActiveRoute)
				return name + (this.selectedShip.CurrentSystemBody != null ? "\nIn orbit" : "\nNo active route");
			// Radius completion does not predict when blockers will allow insertion.
			if (this.selectedShip.RoutePhase == ShipRoutePhase.AwaitingOrbitalInsertion)
				return name + "\n100% — Awaiting insertion\nTravel remaining: 0m\nInsertion time: unknown";
			double? minutes = this.selectedShip.EstimatedTravelMinutes;
			string progress = (this.selectedShip.TravelProgress ?? 0f).ToString("P0", CultureInfo.InvariantCulture);
			return name + "\nTravelling — " + progress + (clock?.IsPaused == true ? " (paused)" : "") +
				"\nEst. remaining: " + ShipTravelDisplayText.FormatDuration(minutes) +
				"\nEst. arrival: " + ShipTravelDisplayText.FormatArrival(minutes, clock) +
				"\nCurrent target position; excludes insertion delays";
		}

		/// <summary>
		/// Adds a readable, non-interactive text block.
		/// </summary>
		/// <param name="root">The panel root.</param>
		private void CreateLabel(RectTransform root)
		{
			RectTransform rect = CreateRect("Travel Summary", root, new Vector2(356f, 140f));
			rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
			rect.anchoredPosition = new Vector2(12f, -10f);
			this.label = rect.gameObject.AddComponent<TextMeshProUGUI>();
			this.label.fontSize = 17f;
			this.label.color = Color.white;
			this.label.richText = false;
			this.label.raycastTarget = false;
		}

		/// <summary>
		/// Adds a simple filled progress bar below the summary.
		/// </summary>
		/// <param name="root">The panel root.</param>
		private void CreateProgressBar(RectTransform root)
		{
			RectTransform track = CreateRect("Progress", root, new Vector2(356f, 10f));
			track.anchorMin = track.anchorMax = track.pivot = Vector2.zero;
			track.anchoredPosition = new Vector2(12f, 12f);
			Image background = track.gameObject.AddComponent<Image>();
			background.color = new Color(0.15f, 0.2f, 0.25f);
			background.raycastTarget = false;
			RectTransform bar = CreateRect("Fill", track, Vector2.zero);
			bar.anchorMin = Vector2.zero;
			bar.anchorMax = Vector2.one;
			this.fill = bar.gameObject.AddComponent<Image>();
			this.fill.color = new Color(0.15f, 0.8f, 0.9f);
			this.fill.raycastTarget = false;
		}

		/// <summary>
		/// Creates a centered UI rectangle parented without inherited world positioning.
		/// </summary>
		/// <param name="name">The child object's name.</param>
		/// <param name="parent">The parent UI transform.</param>
		/// <param name="size">The rectangle size in Canvas units.</param>
		/// <returns>The new rectangle.</returns>
		private static RectTransform CreateRect(string name, Transform parent, Vector2 size)
		{
			RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
			rect.SetParent(parent, false);
			rect.sizeDelta = size;
			return rect;
		}
	}
}
