using System;
using UnityEngine;

namespace SpaceRTS.Simulation.State
{
	/// <summary>
	/// Represents the state of an orbital body, which can either be stationary or in a circular orbit around a parent body.
	/// </summary>
	public sealed class OrbitalBodyState : StateBase
	{
		private readonly OrbitalBodyState parentOrbitalState;
		private readonly Vector3 fixedPosition;
		private readonly float orbitRadius;
		private readonly double initialAngleDegrees;
		private readonly double degreesPerSimulationMinute;
		private readonly long epochElapsedMinutes;

		public Vector3 Position { get; private set; }
		public OrbitalBodyState ParentOrbitalState => this.parentOrbitalState;
		public float OrbitRadius => this.orbitRadius;

		/// <summary>
		/// Creates a stationary root body.
		/// </summary>
		/// <param name="position">The fixed world position of the body.</param>
		public OrbitalBodyState(Vector3 position) : base(position)
		{
			this.fixedPosition = position;
			this.Position = position;
		}

		/// <summary>
		/// Creates a body in a circular orbit around a parent body.
		/// </summary>
		/// <param name="parentOrbitalState">The parent orbital state to orbit around.</param>
		/// <param name="orbitRadius">The radius of the circular orbit.</param>
		/// <param name="initialAngleDegrees">The initial angle of the orbit in degrees.</param>
		/// <param name="degreesPerSimulationMinute">The angular speed of the orbit in degrees per simulation minute.</param>
		/// <param name="epochElapsedMinutes">The simulation time at the epoch in minutes.</param>
		public OrbitalBodyState(
			OrbitalBodyState parentOrbitalState,
			float orbitRadius,
			double initialAngleDegrees,
			double degreesPerSimulationMinute,
			long epochElapsedMinutes)
		{
			this.parentOrbitalState = parentOrbitalState ??
				throw new ArgumentNullException(nameof(parentOrbitalState));

			if (!IsFinite(orbitRadius) || orbitRadius < 0f)
				throw new ArgumentOutOfRangeException(nameof(orbitRadius));
			
			if (!IsFinite(initialAngleDegrees))
				throw new ArgumentOutOfRangeException(nameof(initialAngleDegrees));

			if (!IsFinite(degreesPerSimulationMinute))
				throw new ArgumentOutOfRangeException(nameof(degreesPerSimulationMinute));

			this.orbitRadius = orbitRadius;
			this.initialAngleDegrees = initialAngleDegrees;
			this.degreesPerSimulationMinute = degreesPerSimulationMinute;
			this.epochElapsedMinutes = epochElapsedMinutes;

			this.UpdateAt(epochElapsedMinutes);
		}

		/// <summary>
		/// Gets the orbital angle at the specified simulation time in radians.
		/// </summary>
		/// <remarks>Calculates the intermediate angle in degrees using modulo 360 before converting to radians.</remarks>
		/// <param name="elapsedMinutes">The total elapsed simulation time, in minutes.</param>
		/// <returns>The orbital angle in radians, computed from the initial angle and angular speed relative to the epoch.</returns>
		public double AngleRadiansAt(long elapsedMinutes)
		{
			// Calculate the elapsed time since the epoch for this orbital body
			long minutesSinceEpoch = checked(elapsedMinutes - this.epochElapsedMinutes);

			// Calculate the current angle in degrees based on the initial angle and the angular speed
			double angleDegrees = (this.initialAngleDegrees + this.degreesPerSimulationMinute * minutesSinceEpoch) % 360d;

			// Convert the angle to radians for trigonometric calculations and return it
			return angleDegrees * Math.PI / 180d;
		}

		/// <summary>
		/// Calculates the orbital position at the specified simulation time, relative to its parent orbital state when present.
		/// </summary>
		/// <param name="elapsedMinutes">Elapsed simulation time, in minutes, used to evaluate the orbital angle and position.</param>
		/// <returns>The world-space position at the specified elapsed time;
		/// returns the fixed position when no parent orbital state is set.</returns>
		public Vector3 PositionAt(long elapsedMinutes)
		{
			if (this.parentOrbitalState == null)
				return this.fixedPosition;

			// Calculate the angle in radians for the current simulation time
			double angleRadians = this.AngleRadiansAt(elapsedMinutes);

			// Calculate the offset from the parent body's position based on the orbit radius and angle
			Vector3 offset = new(
				(float)(this.orbitRadius * Math.Cos(angleRadians)),
				0f,
				(float)(-this.orbitRadius * Math.Sin(angleRadians)));

			return this.parentOrbitalState.PositionAt(elapsedMinutes) + offset;
		}

		/// <summary>
		/// Updates the current position for the specified elapsed time.
		/// </summary>
		/// <param name="elapsedMinutes">The elapsed time, in minutes, used to calculate the current position.</param>
		public void UpdateAt(long elapsedMinutes) => this.Position = this.PositionAt(elapsedMinutes);
	}
}