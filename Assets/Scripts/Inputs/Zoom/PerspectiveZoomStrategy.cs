using UnityEngine;

namespace SpaceRTS.Inputs.Zoom
{
    /// <summary>
    /// Implements a zoom strategy for a perspective camera, allowing for zooming in and out within
    /// specified limits while maintaining the camera's current orbit direction around its parent focus.
    /// </summary>
    /// <seealso cref="BaseZoomStrategy"/>
    public class PerspectiveZoomStrategy : BaseZoomStrategy
    {
        private float currentZoomLevel;

        /// <summary>
        /// Initializes a new instance of the <see cref="PerspectiveZoomStrategy"/> class.
        /// </summary>
        /// <param name="cam">The camera to initialize.</param>
        /// <param name="cameraOffsetY">The offset for the camera's Y position.</param>
        /// <param name="cameraOffsetZ">The offset for the camera's Z position.</param>
        /// <param name="nearZoomLimit">Minimum allowed zoom distance.</param>
        /// <param name="farZoomLimit">Maximum allowed zoom distance.</param>
        /// <param name="startingZoom">Starting zoom distance.</param>
        public PerspectiveZoomStrategy(
            Camera cam,
            float cameraOffsetY,
            float cameraOffsetZ,
            float nearZoomLimit = 5f,
            float farZoomLimit = 120f,
            float startingZoom = 50f)
            : base(nearZoomLimit, farZoomLimit, startingZoom)
        {
            // Direction from manager -> camera; keep normalized so distance = zoom level
            Vector3 baseDirection = new Vector3(0f, cameraOffsetY, cameraOffsetZ).normalized;
            this.currentZoomLevel = this.StartingZoom;

            // Position camera consistently along the base direction
            cam.transform.localPosition = baseDirection * this.currentZoomLevel;

            // Ensure reasonable clip planes
            cam.nearClipPlane = Mathf.Max(0.01f, cam.nearClipPlane);
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, this.FarZoomLimit * 2f);
        }

        /// <inheritdoc/>
        public override void ZoomIn(Camera cam, float delta)
        {
            this.currentZoomLevel = Mathf.Max(this.currentZoomLevel - delta, this.NearZoomLimit);
            this.PositionCamera(cam);
        }

        /// <inheritdoc/>
        public override void ZoomOut(Camera cam, float delta)
        {
            this.currentZoomLevel = Mathf.Min(this.currentZoomLevel + delta, this.FarZoomLimit);
            this.PositionCamera(cam);
        }

        /// <summary>
        /// Positions the camera at the current zoom distance opposite its local viewing direction.
        /// </summary>
        /// <param name="cam">The camera to position.</param>
        private void PositionCamera(Camera cam)
        {
            cam.transform.localPosition = -(cam.transform.localRotation * Vector3.forward) * this.currentZoomLevel;
        }
    }
}
