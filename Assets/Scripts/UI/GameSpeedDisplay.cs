using SpaceRTS.Events;
using SpaceRTS.Managers.Enums;
using SpaceRTS.Services;
using SpaceRTS.Simulation;
using TMPro;
using UnityEngine;

namespace SpaceRTS.UI
{
    /// <summary>
    /// Displays the current game speed on the UI.
	/// It listens for SpeedChangedEvent events and updates the text accordingly.
    /// </summary>
    [RequireComponent(typeof(TextMeshProUGUI))]
	public class GameSpeedDisplay : MonoBehaviour
	{
		private TextMeshProUGUI speedText;
		private bool synchronized;

		/// <summary>
		/// Caches the TextMeshProUGUI component reference for later speed display updates.
		/// </summary>
		/// <remarks>Called by Unity during initialization before the first frame update.</remarks>
        private void Awake()
		{
            this.speedText = this.GetComponent<TextMeshProUGUI>();
		}

		/// <summary>
		/// Synchronizes speed when the component starts.
		/// </summary>
		/// <remarks>Called by Unity before the first frame update.</remarks>
		private void Start() => this.SynchronizeSpeed();

		/// <summary>
		/// Retries startup synchronization only until the clock or an authoritative event is available.
		/// </summary>
		private void Update() => this.SynchronizeSpeed();

		/// <summary>
		/// Resets synchronization state, subscribes to speed change events, and synchronizes the displayed speed when the
		/// component is enabled.
		/// </summary>
		/// <remarks>Unity calls this callback when the component becomes enabled and active.</remarks>
		private void OnEnable()
		{
			this.synchronized = false;
            EventBus.Subscribe<SpeedChangedEvent>(this.UpdateDisplay);
			this.SynchronizeSpeed();
		}

		/// <summary>
		/// Initializes the display from the authoritative clock rather than an assumed speed.
		/// </summary>
		private void SynchronizeSpeed()
		{
			// A snapshot or event has already supplied the current state for this enable cycle.
			if (this.synchronized)
				return;
			// Resolve only until the clock is available during startup.
			if (ServiceLocator.TryGet<ISimulationClock>(out var clock))
				this.UpdateDisplay(new SpeedChangedEvent { Speed = clock.EffectiveSpeed });
		}

		private void OnDisable()
		{
            EventBus.Unsubscribe<SpeedChangedEvent>(this.UpdateDisplay);
		}

		/// <summary>
		/// Updates the display text based on the current game speed. If the game is paused, it shows "PAUSED".
		/// If the speed is x1, it shows an empty string. For other speeds, it displays the speed as a string.
		/// </summary>
		/// <param name="evt">The speed changed event.</param>
		private void UpdateDisplay(SpeedChangedEvent evt)
		{
			this.synchronized = true;
			this.speedText.text = evt.Speed switch
			{
				GameSpeed.Paused => "PAUSED",
				GameSpeed.x1 => string.Empty,
				_ => evt.Speed.ToString()
			};
		}
	}
}