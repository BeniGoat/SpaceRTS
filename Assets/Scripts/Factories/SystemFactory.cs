using SpaceRTS.Models;
using SpaceRTS.Services;
using SpaceRTS.Simulation;
using SpaceRTS.Simulation.State;
using UnityEngine;

namespace SpaceRTS.Factories
{
	/// <summary>
	/// Orchestrates the creation of an entire star system including the sun, planets, and moons.
	/// </summary>
	public class SystemFactory : MonoBehaviour
	{
		[Header("Prefabs")]
		[SerializeField] private GameObject sunPrefab;
		[SerializeField] private Planet planetPrefab;

		[Header("System Generation Settings")]
		[Min(1f)]
		[SerializeField] private float minOrbitalClearance = 2f;

		[Min(1f)]
		[SerializeField] private float maxOrbitalClearance = 5f;

		[Min(1)]
		[SerializeField] private int minPlanets = 3;

		[Min(1)]
		[SerializeField] private int maxPlanets = 8;

		[Min(0.1f)]
		[SerializeField] private float minPlanetDiameter = 0.2f;

		[Min(0.1f)]
		[SerializeField] private float maxPlanetDiameter = 1f;

		private void OnValidate()
		{
			if (this.sunPrefab == null)
				Debug.LogError("Sun prefab is not assigned in the SystemFactory.", this);
			if (this.planetPrefab == null)
				Debug.LogError("Planet prefab is not assigned in the SystemFactory.", this);

			this.maxOrbitalClearance = Mathf.Max(this.maxOrbitalClearance, this.minOrbitalClearance);
			this.maxPlanets = Mathf.Max(this.maxPlanets, this.minPlanets);
			this.maxPlanetDiameter = Mathf.Max(this.maxPlanetDiameter, this.minPlanetDiameter);
		}

		/// <summary>
		/// Spawns a complete star system with randomly sized and spaced planets.
		/// Planet spacing accounts for the radii of adjacent bodies.
		/// </summary>
		/// <returns>The extent of the star system, defined as the distance from the center of the sun to the farthest point of the outermost planet.</returns>
		public float Initialise()
		{
			// Spawn the sun
			SystemBody sunBody = this.CreateSun();
			float sunRadius = sunBody.WorldRadius;

			// Initialize variables to track the previous planet's orbital distance and radius, as well as the overall system extent.
			float previousOrbitalDistance = sunRadius;
			float previousPlanetRadius = 0f;
			float systemExtent = sunRadius;

			// Spawn planetary bodies with random sizes and orbital distances, ensuring proper clearance between them.
			int numPlanets = Random.Range(this.minPlanets, this.maxPlanets + 1);
			for (int i = 0; i < numPlanets; i++)
			{
				// Determine a random size for the planet within the specified range
				float planetDiameter = Random.Range(this.minPlanetDiameter, this.maxPlanetDiameter);
				float planetRadius = planetDiameter * 0.5f;

				// Calculate a random clearance distance between the previous planet and the current planet
				float clearance = Random.Range(this.minOrbitalClearance, this.maxOrbitalClearance);
				float orbitalDistance = previousOrbitalDistance
									  + previousPlanetRadius
									  + planetRadius
									  + clearance;

				// Instantiate the planet prefab and set its properties
				Planet planet = Instantiate(this.planetPrefab);
				planet.Initialise(i + 1, orbitalDistance, planetDiameter, sunBody.OrbitalState);

				// Update the previous orbital distance and planet radius for the next iteration
				previousOrbitalDistance = orbitalDistance;
				previousPlanetRadius = planetRadius;

				// Update the system extent to ensure it encompasses the farthest planet
				systemExtent = Mathf.Max(systemExtent, orbitalDistance + planetRadius);
			}

			return systemExtent;
		}

		/// <summary>
		/// Instantiates the sun prefab, initializes its orbital state from its current position, and registers that state
		/// with the orbital body simulation system.
		/// </summary>
		/// <remarks>Creates a fixed initial orbital state for the sun before registration.</remarks>
		/// <returns>The <see cref="SystemBody"/> component found in the instantiated sun object's hierarchy.</returns>
		/// <exception cref="System.InvalidOperationException">Thrown when the instantiated sun prefab does not contain a <see cref="SystemBody"/> component in its hierarchy.</exception>
		private SystemBody CreateSun()
		{
			GameObject sun = Instantiate(this.sunPrefab);
			sun.name = "Sun_1";

			// Initialize the sun's fixed orbital state and register it with the orbital body simulation system.
			SystemBody sunBody = sun.GetComponentInChildren<SystemBody>(includeInactive: true);
			if (sunBody == null)
				throw new System.InvalidOperationException("The sun prefab must contain a SystemBody component in its hierarchy.");

			// Create a fixed orbital state for the sun at its current position
			OrbitalBodyState sunState = new(sunBody.transform.position);
			sunBody.InitialiseOrbitalState(sunState);

			// Register the sun's orbital state with the orbital body simulation system for deterministic simulation.
			OrbitalBodySimulationSystem orbitalBodySystem = ServiceLocator.Get<OrbitalBodySimulationSystem>();
			orbitalBodySystem.Register(sunState);

			return sunBody;
		}
	}
}
