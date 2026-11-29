using System;
using SpaceRTS.Simulation;
using SpaceRTS.Simulation.State;
using UnityEngine;

namespace SpaceRTS.Models.Components
{
	/// <summary>
	/// Displays a circular orbit using an absolute simulation-time phase.
	/// Attach to a unit-scale pivot with the visible body as a direct child.
	/// This is a presentation component, not a second simulation authority.
	/// </summary>
	[DisallowMultipleComponent]
	public sealed class SimulationOrbitAnchor : MonoBehaviour
	{
		private OrbitalBodyState orbitalState;
		private ISimulationClock clock;

		/// <summary>
		/// Connects the pivot to an orbit and positions its child at the radius.
		/// The caller owns hierarchy creation.
		/// </summary>
		/// <param name="orbitalState">The orbital state to connect to.</param>
		/// <param name="body">The transform of the body to position at the orbit radius.</param>
		/// <param name="simulationClock">The simulation clock to use for timing.</param>
		public void Initialise(
			OrbitalBodyState orbitalState,
			Transform body,
			ISimulationClock simulationClock)
		{
			// Validate arguments and state.
			if (orbitalState == null)
				throw new ArgumentNullException(nameof(orbitalState));

			if (orbitalState.ParentOrbitalState == null)
			{
				throw new ArgumentException(
					"A stationary root does not need an orbit anchor.",
					nameof(orbitalState));
			}

			if (body == null)
				throw new ArgumentNullException(nameof(body));

			if (body.parent != this.transform)
				throw new ArgumentException(
					"The body must be a direct child of this orbit anchor.",
					nameof(body));
			
			if (this.orbitalState != null)			
				throw new InvalidOperationException(
					"This orbit anchor has already been initialized.");			

			if (simulationClock == null)
				throw new ArgumentNullException(nameof(simulationClock));

			this.orbitalState = orbitalState;
			this.clock = simulationClock;

			// Positive X is the zero-phase radial offset.
			// Leave local rotation untouched for separate axial-spin behavior.
			body.localPosition = new Vector3(orbitalState.OrbitRadius, 0f, 0f);

			this.ApplyAt(this.clock.Calendar.ElapsedMinutes);
		}

		private void LateUpdate()
		{
			if (this.orbitalState == null)
				return;

			// Render the latest processed simulation timestamp.
			// No delta time or independent speed multiplier is needed.
			this.ApplyAt(this.clock.Calendar.ElapsedMinutes);
		}

		/// <summary>
		/// Displays the orbit at the supplied simulation timestamp.
		/// Does not advance or modify authoritative simulation state.
		/// </summary>
		/// <param name="elapsedMinutes">The elapsed simulation minutes at which to display the orbit.</param>
		public void ApplyAt(long elapsedMinutes)
		{
			// Validate state.
			if (this.orbitalState == null)
				throw new InvalidOperationException(
					"The orbit anchor has not been initialized.");

			// Get the parent position and orbital angle at the specified simulation time.
			Vector3 centre = this.orbitalState.ParentOrbitalState.PositionAt(elapsedMinutes);
			double angleRadians = this.orbitalState.AngleRadiansAt(elapsedMinutes);
			float angleDegrees = (float)(angleRadians * 180d / Math.PI);

			// Set an absolute world pose rather than accumulating rotation.
			// Parent-body axial spin must not rotate the orbital plane.
			this.transform.SetPositionAndRotation(
				centre,
				Quaternion.AngleAxis(angleDegrees, Vector3.up));
		}
	}
}