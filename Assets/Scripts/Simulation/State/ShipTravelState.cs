using System;
using UnityEngine;

namespace SpaceRTS.Simulation.State
{
	/// <summary>
	/// Authoritative movement data for a travel leg, independent of route lifecycle and slot ownership.
	/// </summary>
	/// <remarks>Reaching the arrival radius permits orbital insertion; it does not establish occupancy.</remarks>
	public sealed class ShipTravelState : StateBase
	{
		/// <summary>
		/// Gets authoritative position during this travel leg.
		/// </summary>
		public Vector3 Position { get; private set; }

		/// <summary>
		/// Gets the authoritative origin of this route, reset when a replacement travel state is created.
		/// </summary>
		public Vector3 OriginPosition { get; }

		/// <summary>
		/// Gets accumulated actual distance travelled along this route.
		/// </summary>
		public double TravelledDistance { get; private set; }

		/// <summary>
		/// Gets travelled distance divided by travelled plus current remaining distance; moving targets can reduce progress.
		/// </summary>
		public float Progress
		{
			get
			{
				// Arrival eligibility completes travel progress, not orbital occupancy.
				if (this.HasReachedArrivalRadius)
					return 1f;

				double totalDistance = this.TravelledDistance + this.RemainingDistance;
				return (float)(this.TravelledDistance / Math.Max(double.Epsilon, totalDistance));
			}
		}

		/// <summary>
		/// Gets estimated simulation minutes to the current target position, excluding target motion and insertion delays.
		/// Returns null when stationary outside the arrival radius.
		/// </summary>
		public double? EstimatedRemainingMinutes
		{
			get
			{
				// Arrival eligibility leaves no travel duration, even if insertion is blocked.
				if (this.HasReachedArrivalRadius)
					return 0d;

				// A stationary ship outside the radius has no finite arrival estimate.
				if (this.SpeedUnitsPerSimulationMinute <= 0f)
					return null;

				return (double)this.RemainingDistance / this.SpeedUnitsPerSimulationMinute;
			}
		}

		/// <summary>
		/// Gets the latest authoritative destination center supplied by the movement system.
		/// </summary>
		public Vector3 DestinationPosition { get; private set; }

		/// <summary>
		/// Gets the movement speed expressed in units per simulation minute.
		/// </summary>
		public float SpeedUnitsPerSimulationMinute { get; }

		/// <summary>
		/// Gets the radius where travel stops and orbital insertion becomes eligible.
		/// </summary>
		public float ArrivalRadius { get; }

		/// <summary>
		/// Gets a value indicating whether the arrival radius has been reached.
		/// </summary>
		public bool HasReachedArrivalRadius { get; private set; }

		/// <summary>
		/// Gets the distance remaining before entering the arrival radius.
		/// </summary>
		public float RemainingDistance =>
			Mathf.Max(
				0f,
				Vector3.Distance(this.Position, this.DestinationPosition) -	this.ArrivalRadius);

		/// <summary>
		/// Initializes a new travel state with a starting position, destination, travel speed, and arrival radius.
		/// </summary>
		/// <param name="startingPos">Initial world position of the ship.</param>
		/// <param name="destinationPos">Target world position for the ship.</param>
		/// <param name="speedUnitsPerSimulationMinute">Travel speed in world units per simulation minute.</param>
		/// <param name="arrivalRadius">Distance from the destination considered as arrived.</param>
		/// <exception cref="ArgumentException">Thrown when any position component is not finite,
		/// or when speed or arrival radius is not finite or is negative.</exception>
		public ShipTravelState(
			Vector3 startingPos,
			Vector3 destinationPos,
			float speedUnitsPerSimulationMinute,
			float arrivalRadius) : base(startingPos, destinationPos)
		{
			if (!IsFinite(speedUnitsPerSimulationMinute) || speedUnitsPerSimulationMinute < 0f)
				throw new ArgumentException($"Speed must be finite and non-negative.", nameof(speedUnitsPerSimulationMinute));
			if (!IsFinite(arrivalRadius) || arrivalRadius < 0f)
				throw new ArgumentException($"Arrival radius must be finite and non-negative.", nameof(arrivalRadius));

			this.Position = startingPos;
			this.OriginPosition = startingPos;
			this.DestinationPosition = destinationPos;
			this.SpeedUnitsPerSimulationMinute = speedUnitsPerSimulationMinute;
			this.ArrivalRadius = arrivalRadius;
			// Check if the ship is already within the arrival radius at initialization.
			this.HasReachedArrivalRadius = this.RemainingDistance <= 0f;
		}

		/// <summary>
		/// Refreshes the destination and reevaluates insertion eligibility without advancing time.
		/// </summary>
		public void UpdateDestination(Vector3 destinationPosition)
		{
			if (!IsFinite(destinationPosition))
				throw new ArgumentException("Destination must be finite.", nameof(destinationPosition));
			if (this.DestinationPosition.Equals(destinationPosition))
				return;

			this.DestinationPosition = destinationPosition;
			this.HasReachedArrivalRadius = this.RemainingDistance <= 0f;
		}

		/// <summary>
		/// Advances the object toward its destination based on its speed and the elapsed simulation time,
		/// without moving past the arrival radius.
		/// </summary>
		/// <remarks>No movement is applied when arrival has already occurred or speed is zero or negative. Movement
		/// distance is capped at the remaining distance, and arrival state is updated when the destination is reached within
		/// the tick.</remarks>
		/// <param name="tickMinutes">The number of simulation minutes to apply for this update; must be greater than zero.</param>
		/// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="tickMinutes"/> is less than or equal to zero.</exception>
		public void Advance(long tickMinutes)
		{
			if (tickMinutes <= 0)
				throw new ArgumentOutOfRangeException(nameof(tickMinutes), "Tick minutes must be positive.");

			if (this.HasReachedArrivalRadius || this.SpeedUnitsPerSimulationMinute <= 0f)
				return;

			// Calculate the distance to move based on speed and elapsed simulation time.
			float remainingDistance = this.RemainingDistance;
			double requestedDistance = (double)this.SpeedUnitsPerSimulationMinute * tickMinutes;

			// Determine if the ship will reach or overshoot the arrival radius in this tick.
			bool reachesArrivalRadius = requestedDistance >= remainingDistance;
			float distanceToMove = (float)Math.Min(requestedDistance, remainingDistance);

			// Move the ship towards the destination position, ensuring it does not overshoot the arrival radius.
			Vector3 previousPosition = this.Position;
			this.Position = Vector3.MoveTowards(
				this.Position,
				this.DestinationPosition,
				distanceToMove);
			this.TravelledDistance += Vector3.Distance(previousPosition, this.Position);

			this.HasReachedArrivalRadius = reachesArrivalRadius;
		}
	}
}
