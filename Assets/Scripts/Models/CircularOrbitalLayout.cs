using SpaceRTS.Models.Interfaces;
using UnityEngine;

namespace SpaceRTS.Models
{
	/// <summary>
	/// Computes circular slot placement and tangent-facing orientation.
	/// </summary>
	public sealed class CircularOrbitalLayout : IOrbitalLayoutStrategy
	{
		private readonly bool isClockwise;

		/// <summary>
		/// Initializes a new instance of the <see cref="CircularOrbitalLayout"/> class with the specified orbital direction.
		/// </summary>
		/// <remarks>Right-hand-rule orientation is the preferred convention for orbital motion and slot
		/// layout.</remarks>
		/// <param name="isClockwise">A value indicating whether orbital slots are arranged clockwise.
		/// Set to <see langword="false"/> to use right-hand-rule orientation.</param>
		public CircularOrbitalLayout(bool isClockwise = false)
		{
			this.isClockwise = isClockwise;
		}

		/// <inheritdoc/>
		public (Quaternion localRotation, Vector3 localPosition) CalculateLocalPose(
			int slotIndex,
			int slotCount,
			float orbitalRadius)
		{
			if (slotCount <= 0)
			{
				throw new global::System.ArgumentOutOfRangeException(nameof(slotCount));
			}

			if (slotIndex < 0 || slotIndex >= slotCount)
			{
				throw new global::System.ArgumentOutOfRangeException(nameof(slotIndex));
			}

			// Calculate the angle for the slot based on its index and the total number of slots.
			float positionAngle = this.isClockwise
				? slotIndex * 360f / slotCount
				: 360f - slotIndex * 360f / slotCount;

			float angle = positionAngle * Mathf.Deg2Rad;

			Vector3 localPosition = new(
				orbitalRadius * Mathf.Cos(angle),
				0f,
				-orbitalRadius * Mathf.Sin(angle));

			Quaternion localRotation = Quaternion.Euler(0f, positionAngle + 180f, 0f);
			return (localRotation, localPosition);
		}
	}
}
