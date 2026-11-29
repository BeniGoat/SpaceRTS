using SpaceRTS.Factories;
using SpaceRTS.Simulation.State;
using UnityEngine;

namespace SpaceRTS.Models
{
    /// <summary>
    /// Represents a moon in the star system. Holds its body reference and configuration.
    /// Body creation is handled by <see cref="SystemBodyFactory"/> and ship spawning is handled by the <see cref="ShipFactory"/>.
    /// </summary>
    [RequireComponent(typeof(SystemBodyFactory))]
    [RequireComponent(typeof(ShipFactory))]
    public class Moon : MonoBehaviour
    {
		public SystemBody Body { get; private set; }

		private SystemBodyFactory bodyFactory;

		private void Awake()
		{
			this.bodyFactory = this.GetComponent<SystemBodyFactory>();
		}

		/// <summary>
		/// Initialises the moon body with the specified orbital, size, and parent body state parameters.
		/// </summary>
		/// <param name="index">The index of the moon.</param>
		/// <param name="orbitalDistance">The orbital distance of the moon from its parent body.</param>
		/// <param name="size">The size of the moon.</param>
		/// <param name="parentBodyState">The orbital state of the parent body around which the moon orbits.</param>
		public void Initialise(int index, float orbitalDistance, float size, OrbitalBodyState parentBodyState)
		{
			this.name = $"Moon_{index}";
			this.Body = this.bodyFactory.SpawnSystemBody(orbitalDistance, size, parentBodyState);
			this.Body.ConfigureTidalLock();
		}
    }
}
