using NetSystem = System;   // Alias to avoid conflicts with UnityEngine.System
using UnityEngine;

namespace SpaceRTS.Models.Components
{
	/// <summary>
	/// Represents a Unity component that creates and configures a rendered orbital path
	/// around a pivot using a <see cref="LineRenderer"/>.
	/// </summary>
	/// <remarks>Requires a LineRenderer on the same GameObject and creates a separate child LineRenderer under the
	/// specified orbit pivot to draw the orbit path geometry and styling.</remarks>
	[RequireComponent(typeof(LineRenderer))]
    public class OrbitLine : MonoBehaviour
    {
        public Color orbitLineColour = new(1, 1, 1, 0.5f);

        private LineRenderer orbitalPath;

		/// <summary>
		/// Creates a child <see cref="LineRenderer"/> under the specified orbit pivot and populates it with points
		/// that form an orbital path at the given radius.
		/// </summary>
		/// <remarks>Copies rendering settings from the existing <see cref="LineRenderer"/> on this object, disables that renderer,
		/// and configures the generated path renderer in local space with a closed set of precomputed points.</remarks>
		/// <param name="orbitalDistance">Radius of the orbital path in local space units.</param>
		/// <param name="lineWidth">Width of the orbital path at its end; the start width is half of this value.</param>
		/// <param name="orbitPivot">Transform that becomes the parent of the generated orbital path object.</param>
		/// <exception cref="NetSystem.ArgumentNullException">Thrown when orbitPivot is null.</exception>
		/// <exception cref="NetSystem.InvalidOperationException">Thrown when an orbital path has already been created.</exception>
		public void CreateOrbitalPathLine(float orbitalDistance, float lineWidth, Transform orbitPivot)
        {
			// Validate the input parameters
			if (orbitPivot == null)
				throw new NetSystem.ArgumentNullException(nameof(orbitPivot));

			if (this.orbitalPath != null)
			{
				throw new NetSystem.InvalidOperationException(
					"An orbital path has already been created.");
			}

			// Preserve the prefab renderer's materials, but do not render
			// the path from the stationary factory wrapper.
			LineRenderer lineRenderer = this.GetComponent<LineRenderer>();

			// Create a new GameObject to hold the orbital path line and set its parent to the orbit pivot
			GameObject pathObject = new("OrbitalPath")
			{
				layer = this.gameObject.layer
			};
			pathObject.transform.SetParent(
				orbitPivot,
				worldPositionStays: false);

			// Create a LineRenderer component on the new GameObject and configure its properties
			this.orbitalPath = pathObject.AddComponent<LineRenderer>();
            this.orbitalPath.sharedMaterials = lineRenderer.sharedMaterials;
            this.orbitalPath.alignment = lineRenderer.alignment;
            this.orbitalPath.textureMode = lineRenderer.textureMode;
			this.orbitalPath.sortingLayerID = lineRenderer.sortingLayerID;
			this.orbitalPath.sortingOrder = lineRenderer.sortingOrder;

			// Disable the original LineRenderer to prevent it from rendering the path
			lineRenderer.enabled = false;

			// Configure the new LineRenderer to render the orbital path in local space, with specified width and color
			this.orbitalPath.useWorldSpace = false;
			this.orbitalPath.loop = false;
            this.orbitalPath.endWidth = lineWidth;
			this.orbitalPath.startWidth = lineWidth * 0.5f;
            this.orbitalPath.endColor = this.orbitLineColour;
            this.orbitalPath.startColor = new Color(
                    this.orbitLineColour.r,
                    this.orbitLineColour.g,
                    this.orbitLineColour.b,
                    this.orbitLineColour.a * 0.1f);

			// Generate points for the orbital path line based on the specified orbital distance and number of segments
			// Generate counterclockwise points viewed from above (+Y).
			// The bright endpoint coincides with the body's local +X position.
			const int segments = 360;
			Vector3[] points = new Vector3[segments + 1];

			for (int i = 0; i < segments; i++)
			{
				float angle = i * (2f * Mathf.PI / segments);
				points[i] = new Vector3(
					orbitalDistance * Mathf.Cos(angle),
					0f,
					orbitalDistance * Mathf.Sin(angle));
			}

			// Duplicate the starting position to close the geometry exactly,
			// while retaining distinct start/end width and colour.
			points[segments] = points[0];

			// Set the positions of the LineRenderer to create the orbital path
			this.orbitalPath.positionCount = points.Length;
			this.orbitalPath.SetPositions(points);
		}
    }
}
