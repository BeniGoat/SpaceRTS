using System;
using UnityEngine;

namespace SpaceRTS.Simulation.State
{
	/// <summary>
	/// Represents the base class for simulation states, providing validation for 
	/// position values and utility methods for checking finiteness of numeric values.
	/// </summary>
	public class StateBase
	{
		/// <summary>
		/// Initializes a new instance of the state with a set of positions to validate.
		/// </summary>
		/// <param name="positions">The positions to validate for this state.</param>
		public StateBase(params Vector3[] positions)
		{
			foreach (var position in positions)
			{
				ValidatePosition(position);
			}
		}

		/// <summary>
		/// Determines whether a double-precision floating-point value is neither NaN nor infinity.
		/// </summary>
		/// <param name="value">The double-precision floating-point value to evaluate.</param>
		/// <returns><see langword="true"/> if <paramref name="value"/> is finite; otherwise, <see langword="false"/>.</returns>
		protected static bool IsFinite(double value) =>
			!double.IsNaN(value) && !double.IsInfinity(value);

		/// <summary>
		/// Determines whether a single-precision floating-point value is neither NaN nor infinite.
		/// </summary>
		/// <param name="value">The single-precision floating-point value to evaluate.</param>
		/// <returns><see langword="true"/> if <paramref name="value"/> is a finite number; otherwise, <see langword="false"/>.</returns>
		protected static bool IsFinite(float value) =>
			!float.IsNaN(value) && !float.IsInfinity(value);

		/// <summary>
		/// Determines whether all components of a <see cref="Vector3"/> are finite values.
		/// </summary>
		/// <param name="vector">The vector to evaluate.</param>
		/// <returns><see langword="true"/> if <paramref name="vector"/> has finite <c>x</c>, <c>y</c>, and <c>z</c> components;
		/// otherwise, <see langword="false"/>.</returns>
		protected static bool IsFinite(Vector3 vector) =>
			IsFinite(vector.x) && IsFinite(vector.y) && IsFinite(vector.z);

		/// <summary>
		/// Validates that all components of a position vector are finite values.
		/// </summary>
		/// <param name="position">The position vector to validate.</param>
		/// <exception cref="ArgumentException">Thrown when any component of position is NaN or infinity.</exception>
		protected static void ValidatePosition(Vector3 position)
		{
			if (!IsFinite(position))			
				throw new ArgumentException(
					"Position components must be finite.",
					nameof(position));			
		}
	}
}