using System;
using System.Collections.Generic;

namespace SpaceRTS.Simulation
{
	/// <summary>
	/// Advances active travel, attempts eligible orbital insertion, and removes missing or inactive routes.
	/// </summary>
	/// <remarks>Designed as a stateless helper for in-place updates of active travel collections, including safe
	/// removal during reverse iteration.</remarks>
	internal static class MovementExecuteCore
	{
		/// <summary>
		/// Advances travel and attempts orbital insertion at most once per ship per tick.
		/// </summary>
		/// <remarks>Insertion is attempted in the same tick that reaches the arrival radius. Reverse list order
		/// is retained for deterministic processing and safe removal.</remarks>
		/// <typeparam name="TShip">The reference type used to represent a ship in the active travel list.</typeparam>
		/// <param name="activeShips">The list of ships currently in transit, updated in place by removing null entries and ships that finish travel.</param>
		/// <param name="tickMinutes">The simulation time step, in minutes, passed to per-ship travel processing.</param>
		/// <param name="isMissingOrInactiveRoute">Determines whether a ship reference is considered missing or has an inactive route and should be removed from the active list.</param>
		/// <param name="isAwaitingOrbitalInsertion">Determines whether travel has stopped at the radius and insertion is eligible.</param>
		/// <param name="attemptOrbitalInsertion">Processes insertion, which may succeed, remain pending, or terminate the route.</param>
		/// <param name="processTravelTick">Advances travel for ships not yet awaiting insertion.</param>
		internal static void Execute<TShip>(
			List<TShip> activeShips,
			long tickMinutes,
			Func<TShip, bool> isMissingOrInactiveRoute,
			Func<TShip, bool> isAwaitingOrbitalInsertion,
			Action<TShip> attemptOrbitalInsertion,
			Action<TShip, long> processTravelTick)
			where TShip : class
		{
			// Iterate backwards through the list of active ships to
			// safely remove any that are null, have completed travel, or have an inactive route.
			for (int i = activeShips.Count - 1; i >= 0; i--)
			{
				TShip ship = activeShips[i];
				if (ship == null || isMissingOrInactiveRoute(ship))
				{
					activeShips.RemoveAt(i);
					continue;
				}

				if (!isAwaitingOrbitalInsertion(ship))
					processTravelTick(ship, tickMinutes);

				if (isMissingOrInactiveRoute(ship))
				{
					activeShips.RemoveAt(i);
					continue;
				}

				if (isAwaitingOrbitalInsertion(ship))
					attemptOrbitalInsertion(ship);

				if (isMissingOrInactiveRoute(ship))
					activeShips.RemoveAt(i);
			}
		}
	}
}
