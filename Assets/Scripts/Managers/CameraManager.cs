using SpaceRTS.Events;
using SpaceRTS.Inputs.Zoom;
using SpaceRTS.Managers.Enums;
using SpaceRTS.Services;
using UnityEngine;

namespace SpaceRTS.Managers
{
    /// <summary>
    /// Manages the scene camera's movement, rotation, zoom, and optional target following; resolves or creates the
    /// Camera component and delegates zoom behavior to an IZoomStrategy.
    /// </summary>
    /// <remarks>Subscribes to input events that accumulate per-frame movement, rotation, and zoom values
    /// processed in LateUpdate. Supports perspective and orthographic modes via SetCamera, bounds the plane focus to
    /// the system circle, and smoothly follows a projected target using damping. Movement and zoom scale with camera distance for
    /// consistent control.</remarks>
    public class CameraManager : MonoBehaviour
    {
        private Camera cam;
        private bool cameraResolved = false;

        [Header("Camera Settings")]
        [SerializeField] private float cameraOffsetY;					// Vertical offset of the camera from the target position.
        [SerializeField] private float cameraOffsetZ;					// Depth offset of the camera from the target position.

        [Header("Move Controls")]
		[SerializeField] private float moveSpeed = 100f;				// Speed at which the camera moves in the scene.
        [SerializeField] private float rotateSpeed = 100f;				// Speed at which the camera rotates around its axes.
        [SerializeField] private float smoothTime = 0.1f;				// Time it takes for the camera to smoothly reach its target position when following a target.

        [Header("Zoom Controls")]
		[SerializeField] private float zoomSpeed = 100f;				// Speed at which the camera zooms in and out.
        [SerializeField] private float zoomMultiplier = 10f;			// Multiplier to adjust the zoom speed for finer control.
        [SerializeField] private float currentZoomLevel;                // Current zoom level of the camera, used to determine the distance from the target.

        [Header("Perspective Zoom Settings")]
        [SerializeField] private float perspectiveNearZoom = 5f;		// Minimum distance for perspective camera zoom.
        [SerializeField] private float perspectiveFarZoom = 80f;		// Maximum distance for perspective camera zoom.
        [SerializeField] private float perspectiveStartingZoom = 40f;	// Starting distance for perspective camera zoom.

        [Header("Orthographic Zoom Settings")]
        [SerializeField] private float orthoNearZoom = 2f;				// Minimum orthographic size for orthographic camera zoom.
        [SerializeField] private float orthoFarZoom = 16f;				// Maximum orthographic size for orthographic camera zoom.
        [SerializeField] private float orthoStartingZoom = 8f;			// Starting orthographic size for orthographic camera zoom.

        [Header("Move Bounds")]
		[SerializeField] private Vector2 minBounds;						// Minimum bounds for camera movement in the scene (x, z).
        [SerializeField] private Vector2 maxBounds;						// Maximum bounds for camera movement in the scene (x, z).
        [SerializeField] private float minVerticalAngle = -80f;			// Minimum signed elevation above the orbital plane (in degrees).
        [SerializeField] private float maxVerticalAngle = 80f;			// Maximum vertical angle for camera rotation (in degrees).

        private const float DistanceScaleFactor = 0.005f;				// Constant factor to scale movement and zoom speed based on camera distance.

        private IZoomStrategy zoomStrategy;
        private Vector3 frameMove;
        private float frameLateralRotate, frameVerticalRotate, frameZoom;
        private Transform target;
        private Vector3 movementVelocity = Vector3.zero;

        private void Awake()
        {
            ServiceLocator.Register(this);
            this.ResolveCamera();
        }

        private void OnEnable()
        {
			// Subscribe to input events
			EventBus.Subscribe<MoveInputEvent>(this.HandleMoveInput);
			EventBus.Subscribe<RotateLateralInputEvent>(this.HandleRotateLateralInput);
			EventBus.Subscribe<RotateVerticalInputEvent>(this.HandleRotateVerticalInput);
			EventBus.Subscribe<ZoomInputEvent>(this.HandleZoomInput);
		}

        private void OnDisable()
        {
			// Unsubscribe from input events
			EventBus.Unsubscribe<MoveInputEvent>(this.HandleMoveInput);
			EventBus.Unsubscribe<RotateLateralInputEvent>(this.HandleRotateLateralInput);
			EventBus.Unsubscribe<RotateVerticalInputEvent>(this.HandleRotateVerticalInput);
			EventBus.Unsubscribe<ZoomInputEvent>(this.HandleZoomInput);
		}

		// Event handlers for input events that update the corresponding frame variables for movement, rotation, and zoom.
		private void HandleMoveInput(MoveInputEvent evt) => this.UpdateFrameMove(evt.Direction);
		private void HandleRotateLateralInput(RotateLateralInputEvent evt) => this.UpdateFrameLateralRotate(evt.Amount);
		private void HandleRotateVerticalInput(RotateVerticalInputEvent evt) => this.UpdateFrameVerticalRotate(evt.Amount);
		private void HandleZoomInput(ZoomInputEvent evt) => this.UpdateFrameZoom(evt.Amount);

		private void LateUpdate()
        {
            this.HandleTargetFollow();
            this.HandleMovement();
            this.HandleLateralRotation();
            this.HandleVerticalRotation();
            this.HandleZoom();
        }

		/// <summary>
		/// Sets the camera mode (Perspective or Orthographic) and the movement bounds based on the provided range.
		/// </summary>
		public void SetCamera(CameraMode cameraMode, int range) => this.SetCamera(cameraMode, (float)range);

		/// <summary>
		/// Sets the camera mode and constrains its plane focus to the exact system extent.
		/// </summary>
		/// <param name="cameraMode">The camera projection mode.</param>
		/// <param name="range">The positive radius of the system around world origin.</param>
		public void SetCamera(CameraMode cameraMode, float range)
        {
            // Reject invalid bounds instead of creating an unconstrained or inverted focus region.
            if (range <= 0f || float.IsNaN(range) || float.IsInfinity(range))
                throw new System.ArgumentOutOfRangeException(nameof(range));
            this.ResolveCamera();
            bool alreadyConfigured = this.zoomStrategy != null;
            Vector3 previousFocus = this.transform.position;

            switch (cameraMode)
            {
                case CameraMode.Perspective:
                    this.cam.orthographic = false;
                    this.currentZoomLevel = this.perspectiveStartingZoom;
                    this.zoomStrategy = new PerspectiveZoomStrategy(
                        this.cam,
                        this.cameraOffsetY,
                        this.cameraOffsetZ,
                        this.perspectiveNearZoom,
                        this.perspectiveFarZoom,
                        this.perspectiveStartingZoom);
                    break;
                case CameraMode.Orthographic:
                    this.cam.orthographic = true;
                    this.currentZoomLevel = this.orthoStartingZoom;
                    this.zoomStrategy = new OrthographicZoomStrategy(
                        this.cam,
                        this.cameraOffsetY,
                        this.cameraOffsetZ,
                        this.orthoNearZoom,
                        this.orthoFarZoom,
                        this.orthoStartingZoom);
                    break;
                default:
                    Debug.LogError($"Unsupported camera mode: {cameraMode}");
                    return;
            }

            this.maxBounds = new Vector2(range, range);
            this.minBounds = new Vector2(-range, -range);

			// Reinitialize the orbit to ensure the camera is correctly positioned and oriented based on the new mode and bounds.
			this.InitializeOrbit(alreadyConfigured, previousFocus);
        }

        /// <summary>
        /// Establishes a bounded focus from the center view, retaining it when switching projection modes.
        /// </summary>
        /// <param name="alreadyConfigured">Whether the rig already owns a plane focus.</param>
        /// <param name="previousFocus">The existing focus before zoom initialization.</param>
        private void InitializeOrbit(bool alreadyConfigured, Vector3 previousFocus)
        {
			// The camera's forward vector is used to determine the intersection with the orbital plane,
            // which is then clamped to the system bounds.
			Vector3 forward = this.cam.transform.forward;
            Vector3 focus = previousFocus;
            float distance = this.cam.transform.localPosition.magnitude;
            Plane orbitalPlane = new(Vector3.up, Vector3.zero);
            Ray centerRay = new(this.cam.transform.position, forward);

            // First setup adopts the existing center-view intersection rather than the rig's old origin.
            if (!alreadyConfigured && orbitalPlane.Raycast(centerRay, out float intersectionDistance))
            {
                focus = centerRay.GetPoint(intersectionDistance);
            }
            // An invalid initial view is repaired explicitly using the projected rig position.
            else if (!alreadyConfigured)
            {
                Debug.LogWarning("Camera center view does not intersect the orbital plane; initializing focus from the rig position.", this);
            }

			// Clamp the focus to the orbital plane and system bounds, then reorient the rig to look at it.
			this.transform.SetPositionAndRotation(
                this.ClampFocus(focus), 
                Quaternion.Euler(0f, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, 0f));
			float elevation = Mathf.Asin(Mathf.Clamp(-forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            this.SetOrbitElevation(Mathf.Clamp(elevation, this.minVerticalAngle, this.maxVerticalAngle), distance);
        }

        /// <summary>
        /// Positions and aims the child camera at the rig focus with a fixed orbit distance.
        /// </summary>
        /// <param name="elevation">The signed elevation in degrees.</param>
        /// <param name="distance">The camera's distance from the focus.</param>
        private void SetOrbitElevation(float elevation, float distance)
        {
            Quaternion rotation = Quaternion.Euler(elevation, 0f, 0f);
            this.cam.transform.SetLocalPositionAndRotation(
                -(rotation * Vector3.forward) * distance, 
                rotation);
		}

        /// <summary>
        /// Resolves the camera reference. If the camera is not assigned, it attempts to
        /// find a Camera component in the children of this GameObject or the main camera in the scene.
        /// If no camera is found, it creates a new camera GameObject and attaches a Camera component to it.
        /// </summary>
        private void ResolveCamera()
        {
            if (this.cameraResolved)
            {
                return;
            }

            // Attempt to find the camera in the children of this GameObject
            if (this.cam == null)
            {
                this.cam = this.GetComponentInChildren<Camera>(true);
            }

            // If no camera is found, try to find the main camera in the scene
            if (this.cam == null)
            {
                this.cam = Camera.main;
            }

            // If still no camera is found, create a new camera GameObject and attach a Camera component to it
            if (this.cam == null)
            {
                GameObject cameraObject = new("MainCamera");
                cameraObject.transform.SetParent(this.transform, false);
                this.cam = cameraObject.AddComponent<Camera>();
                cameraObject.tag = "MainCamera";
            }

            // Ensure the camera is a child of this GameObject and reset its local position and rotation
            if (this.cam.transform.parent != this.transform)
            {
                this.cam.transform.SetParent(this.transform, false);
                this.cam.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }

            this.cameraResolved = true;
        }

        /// <summary>
        /// Sets the target Transform for the camera to follow. If a target is set,
        /// the camera will smoothly move towards the target's position each frame.
        /// </summary>
        public void SetTarget(Transform newTarget)
        {
            this.target = newTarget;
        }

        /// <summary>
        /// Sends a ray from the camera through the specified screen position.
        /// </summary>
        public Ray SendRay(Vector3 position) => this.cam.ScreenPointToRay(position);

        /// <summary>
        /// Handles the camera's movement towards the target if a target is set.
        /// It smoothly moves the camera to the target's position using a damping function.
        /// </summary>
        private void HandleTargetFollow()
        {
            if (this.target != null)
            {
                this.MoveToPosition(this.target.position);
            }
        }

        /// <summary>
        /// Handles the camera's movement based on the accumulated frameMove vector.
        /// It scales the movement by the moveSpeed and the camera's distance factor,
        /// applies the movement in the camera's local space, and ensures the camera stays within defined bounds.
        /// </summary>
        private void HandleMovement()
        {
            if (this.frameMove == Vector3.zero) return;

            // Prevent faster diagonal movement if multiple inputs are combined
            Vector3 input = this.frameMove;
            if (input.sqrMagnitude > 1f) input.Normalize();

            // Scale the movement by moveSpeed and the camera's distance factor
            float speed = this.moveSpeed * this.GetCameraDistanceFactor();
            Vector3 scaledMove = new Vector3(input.x * speed, 0f, input.z * speed);

            this.transform.position += this.transform.TransformDirection(scaledMove) * Time.unscaledDeltaTime;
            this.LockPositionInBounds();
            this.frameMove = Vector3.zero;

            if (this.target != null)
            {
                this.SetTarget(null);
            }
        }

        /// <summary>
        /// Handles the camera's lateral rotation based on the accumulated frameLateralRotate value.
        /// It rotates the camera around its up axis by the specified amount, scaled by rotateSpeed and deltaTime.
        /// </summary>
        private void HandleLateralRotation()
        {
            if (this.frameLateralRotate == 0f) return;

            // Compute desired yaw delta and apply smoothly
            float yawDelta = this.frameLateralRotate * this.rotateSpeed * Time.unscaledDeltaTime;
            Quaternion targetRotation = Quaternion.AngleAxis(yawDelta, Vector3.up) * this.transform.rotation;

            // Smooth fraction can be tuned; using Slerp yields smoother feel
            this.transform.rotation = Quaternion.Slerp(this.transform.rotation, targetRotation, 0.6f);

            this.frameLateralRotate = 0f;
        }

        /// <summary>
        /// Orbits the camera vertically around its plane focus within the signed elevation limits.
        /// </summary>
        private void HandleVerticalRotation()
        {
            if (this.frameVerticalRotate == 0f) return;

            float rotationAmount = this.frameVerticalRotate * this.rotateSpeed * Time.unscaledDeltaTime;
            this.ApplyOrbitPitch(rotationAmount);

            // Reset the frameVerticalRotate for the next frame
            this.frameVerticalRotate = 0f;
        }

        /// <summary>
        /// Applies a bounded pitch delta while preserving the plane focus and orbit distance.
        /// </summary>
        /// <param name="degrees">The signed elevation change in degrees.</param>
        private void ApplyOrbitPitch(float degrees)
        {
            float currentAngle = Mathf.DeltaAngle(0f, this.cam.transform.localEulerAngles.x);
            float elevation = Mathf.Clamp(currentAngle + degrees, this.minVerticalAngle, this.maxVerticalAngle);
            this.SetOrbitElevation(elevation, this.cam.transform.localPosition.magnitude);
        }

        /// <summary>
        /// Handles the camera's zoom based on the accumulated frameZoom value.
        /// It calculates the zoom delta, applies it using the current zoom strategy (Perspective or Orthographic),
        /// and resets the frameZoom value for the next frame.
        /// </summary>
        private void HandleZoom()
        {
            if (this.frameZoom == 0f || this.zoomStrategy == null) return;

            float speed = this.zoomSpeed * this.GetCameraDistanceFactor() * this.zoomMultiplier;
            float delta = Mathf.Abs(this.frameZoom) * speed * Time.unscaledDeltaTime;

            if (this.frameZoom > 0f)
                this.zoomStrategy.ZoomIn(this.cam, delta);
            else
                this.zoomStrategy.ZoomOut(this.cam, delta);

            this.frameZoom = 0f;

            // Update inspector-visible zoom level
            if (this.cam != null)
            {
                this.currentZoomLevel = this.cam.orthographic
                    ? this.cam.orthographicSize
                    : this.cam.transform.localPosition.magnitude;
            }
        }

        /// <summary>
        /// Calculates a scaling factor for camera movement and zoom based on the distance between the camera and its target.
        /// This factor is used to ensure consistent movement speed and zoom behavior regardless of the camera's distance from the target.
        /// </summary>
        /// <returns>The scaling factor based on the camera's distance from its target.</returns>
        private float GetCameraDistanceFactor() => (this.cam.transform.position - this.transform.position).magnitude * DistanceScaleFactor;

        /// <summary>
        /// Locks the rig focus to the orbital plane within the circular system extent.
        /// </summary>
        private void LockPositionInBounds()
        {
            this.transform.position = this.ClampFocus(this.transform.position);
        }

        /// <summary>
        /// Projects a focus onto the orbital plane and clamps it to the circular system extent.
        /// </summary>
        /// <param name="position">The requested world-space focus.</param>
        /// <returns>The bounded focus on the X-Z plane.</returns>
        private Vector3 ClampFocus(Vector3 position)
        {
            position.y = 0f;
            return Vector3.ClampMagnitude(position, this.maxBounds.x);
        }

        /// <summary>
        /// Moves the camera smoothly to the specified new position using a damping function.
        /// This creates a smooth transition effect when the camera moves to a new location.
        /// </summary>
        /// <param name="newPosition">The target position to move the camera to.</param>
        private void MoveToPosition(Vector3 newPosition)
        {
            this.transform.position = Vector3.SmoothDamp(
                this.transform.position,
                this.ClampFocus(newPosition),
                ref this.movementVelocity,
                this.smoothTime,
                Mathf.Infinity,
                Time.unscaledDeltaTime);
            this.LockPositionInBounds();
        }

        /// <summary>
        /// Updates the frameMove vector based on user input. This method is called when movement input is received,
        /// and it accumulates the movement vector for processing in the LateUpdate method.
        /// </summary>
        /// <param name="moveVector">The movement vector to add to the frameMove.</param>
        private void UpdateFrameMove(Vector3 moveVector) => this.frameMove += moveVector;

        /// <summary>
        /// Updates the frameLateralRotate value based on user input. This method is called when lateral rotation input is received,
        /// and it accumulates the rotation amount for processing in the LateUpdate method.
        /// </summary>
        /// <param name="amount">The rotation amount to add to the frameLateralRotate.</param>
        private void UpdateFrameLateralRotate(float amount) => this.frameLateralRotate += amount;

        /// <summary>
        /// Updates the frameVerticalRotate value based on user input. This method is called when vertical rotation input is received,
        /// and it accumulates the rotation amount for processing in the LateUpdate method.
        /// </summary>
        /// <param name="amount">The rotation amount to add to the frameVerticalRotate.</param>
        private void UpdateFrameVerticalRotate(float amount) => this.frameVerticalRotate += amount;

        /// <summary>
        /// Updates the frameZoom value based on user input. This method is called when zoom input is received,
        /// and it accumulates the zoom amount for processing in the LateUpdate method.
        /// </summary>
        /// <param name="amount">The zoom amount to add to the frameZoom.</param>
        private void UpdateFrameZoom(float amount) => this.frameZoom += amount;
    }
}