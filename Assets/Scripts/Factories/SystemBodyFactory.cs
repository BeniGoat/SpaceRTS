using System;
using SpaceRTS.Models;
using SpaceRTS.Models.Components;
using SpaceRTS.Services;
using SpaceRTS.Simulation;
using SpaceRTS.Simulation.State;
using UnityEngine;

namespace SpaceRTS.Factories
{
    /// <summary>
    /// Factory responsible for spawning system bodies (planets and moons) in the star system.
    /// </summary>
    [RequireComponent(typeof(OrbitLine))]
	public class SystemBodyFactory : MonoBehaviour
    {
		[SerializeField] private SystemBody childBodyPrefab;

        /// <summary>
        /// Represents a band of orbital speed multipliers based on distance thresholds.
        /// </summary>
        [Serializable]
        private struct OrbitalSpeedBand
        {
            [Min(0f)]
            [SerializeField] private float minimumDistance;

            [Min(0f)]
            [SerializeField] private float speedMultiplier;

			public OrbitalSpeedBand(float minimumDistance, float speedMultiplier) : this() 
            {
                this.minimumDistance = minimumDistance;
                this.speedMultiplier = speedMultiplier; 
            }

			public readonly float MinimumDistance => this.minimumDistance;
            public readonly float SpeedMultiplier => this.speedMultiplier;
        }

        // Orbital speed multiplier for the default case when no bands are matched.
        [Header("Orbital Speed")]
        [Min(0f)]
        [SerializeField] private float orbitalSpeedMultiplier = 0.02f;

        // Array of orbital speed bands for stepped distance-based multipliers.
        [SerializeField]
        private OrbitalSpeedBand[] orbitalSpeedBands = Array.Empty<OrbitalSpeedBand>();

		/// <summary>
		/// Spawns a system body (planet or moon) at the specified orbital distance and with the specified diameter.
		/// </summary>
		/// <param name="orbitalDistance">The orbital distance of the system body from its parent.</param>
		/// <param name="bodyDiameter">The diameter of the system body.</param>
		/// <param name="parentBodyOrbitalState">The orbital state of the parent body around which the system body orbits.</param>
		/// <returns>The spawned system body.</returns>
		public SystemBody SpawnSystemBody(float orbitalDistance, float bodyDiameter, OrbitalBodyState parentBodyOrbitalState)
        {
            // Validate arguments and state.
			if (parentBodyOrbitalState == null)
				throw new ArgumentNullException(nameof(parentBodyOrbitalState));

			ISimulationClock simulationClock =
				ServiceLocator.Get<ISimulationClock>();

			OrbitalBodySimulationSystem orbitalBodySystem =
				ServiceLocator.Get<OrbitalBodySimulationSystem>();

			// Calculate a random position in the orbit for the system body
			int positionInOrbit = UnityEngine.Random.Range(0, 360);

            // Get the orbital speed based on the orbital distance
            float orbitalSpeed = this.CalculateOrbitalSpeed(orbitalDistance);

			// Create an orbital state for the system body based on its position and speed, relative to the parent body's orbital state.
			OrbitalBodyState orbitalState = new(
                parentBodyOrbitalState, 
                orbitalDistance, 
                -positionInOrbit,                                           // Negative because Unity's coordinate system is left-handed, and we want clockwise rotation
				orbitalSpeed / simulationClock.BaseSimMinutesPerRealSecond, // temporary bridge until we have a proper simulation time step
				simulationClock.Calendar.ElapsedMinutes);

			// Disable only the legacy orbital Rotator on this factory wrapper.
			// Do not disable the body's axial Rotator.
			if (this.TryGetComponent<Rotator>(out var legacyOrbitRotator))
				legacyOrbitRotator.enabled = false;

			// Create a pivot object to serve as the orbit anchor for the system body
			GameObject pivotObject = new("SimulationOrbitAnchor");
			pivotObject.transform.SetParent(this.transform, worldPositionStays: false);
			SimulationOrbitAnchor presentationAnchor = pivotObject.AddComponent<SimulationOrbitAnchor>();

			// Instantiate the system body prefab as a child of the pivot object
			SystemBody systemBody = Instantiate(
				this.childBodyPrefab,
				pivotObject.transform);
			systemBody.SetBodySize(bodyDiameter);
			systemBody.InitialiseOrbitalState(orbitalState);

			// Initialize the orbit anchor with the orbital state, system body transform, and simulation clock
			presentationAnchor.Initialise(
				orbitalState,
				systemBody.transform,
				simulationClock);

			// Transfer visual position ownership to the orbit anchor for proper rendering
			systemBody.UseAnchoredPresentation(presentationAnchor);

			// Register the orbital state with the simulation system for proper updates and management
			orbitalBodySystem.Register(orbitalState);

			// Create the orbit path line
			OrbitLine orbitLine = this.GetComponent<OrbitLine>();
			orbitLine.CreateOrbitalPathLine(
				orbitalDistance,
				bodyDiameter * 0.1f,
				pivotObject.transform);

			return systemBody;
        }

        /// <summary>
        /// Calculates orbital speed using Kepler's third law and a stepped distance-based multiplier.
        /// </summary>
        /// <param name="orbitalDistance">The orbital distance of the body.</param>
        /// <returns>The orbital speed in degrees per second.</returns>	
        private float CalculateOrbitalSpeed(float orbitalDistance)
        {
            float safeDistance = Mathf.Max(orbitalDistance, 0.001f);
            float orbitalPeriod = Mathf.Pow(safeDistance, 1.5f);
            float multiplier = this.GetOrbitalSpeedMultiplier(safeDistance);

            return (360f / orbitalPeriod) * multiplier;
        }

        /// <summary>
        /// Gets the multiplier belonging to the highest distance threshold reached by the orbital distance.
        /// </summary>
        /// <param name="orbitalDistance">The orbital distance of the body.</param>
        /// <returns>The orbital speed multiplier.</returns>
        private float GetOrbitalSpeedMultiplier(float orbitalDistance)
        {
            float selectedMultiplier = this.orbitalSpeedMultiplier;
            float selectedThreshold = 0f;

            if (this.orbitalSpeedBands == null || this.orbitalSpeedBands.Length == 0)
            {
                this.orbitalSpeedBands = GetDefaultSpeedBands();
			}

			foreach (OrbitalSpeedBand band in this.orbitalSpeedBands)
            {
                if (orbitalDistance >= band.MinimumDistance &&
                    band.MinimumDistance >= selectedThreshold)
                {
                    selectedThreshold = band.MinimumDistance;
                    selectedMultiplier = band.SpeedMultiplier;
                }
            }

            return selectedMultiplier;
        }

        /// <summary>
        /// Gets the default orbital speed bands used to scale movement speed by minimum distance thresholds.
        /// </summary>
        /// <returns>An array of <c>OrbitalSpeedBand</c> values ordered by increasing minimum distance,
        /// each paired with its default speed multiplier.</returns>
		private OrbitalSpeedBand[] GetDefaultSpeedBands()
		{
			// Minimum Distance: 0.5 - Speed Multiplier: 0.005
			// Minimum Distance: 2.0 - Speed Multiplier: 0.015
			// Minimum Distance: 5.0 - Speed Multiplier: 0.05
			// Minimum Distance: 15.0 - Speed Multiplier: 0.1
			return new OrbitalSpeedBand[]
			{
				new(0.5f, 0.005f),
				new(2.0f, 0.015f),
				new(5.0f, 0.05f),
				new(15.0f, 0.1f)
			};
		}
	}
}
