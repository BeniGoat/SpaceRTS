using System.Reflection;
using NUnit.Framework;
using SpaceRTS.Inputs.Zoom;
using SpaceRTS.Managers;
using SpaceRTS.Managers.Enums;
using SpaceRTS.Tests.Simulation;
using UnityEngine;

namespace SpaceRTS.Tests.Presentation
{
	/// <summary>
	/// Verifies camera orbit geometry independently of input timing and simulation progression.
	/// </summary>
	public class CameraOrbitTests
	{
		private SimulationIntegrationWorld world;
		private GameObject root;
		private CameraManager manager;
		private Camera camera;
		private const float Extent = 12.5f;

		/// <summary>
		/// Creates an inactive camera rig with isolated service registrations.
		/// </summary>
		[SetUp]
		public void SetUp()
		{
			try
			{
				this.world = new SimulationIntegrationWorld();
				this.root = new GameObject("TestCameraRig");
				this.root.SetActive(false);
				GameObject child = new("TestCamera");
				child.transform.SetParent(this.root.transform, false);
				this.camera = child.AddComponent<Camera>();
				this.camera.transform.localRotation = Quaternion.Euler(60f, 0f, 0f);
				this.manager = this.root.AddComponent<CameraManager>();
				Write(this.manager, "cameraOffsetY", 10f);
				Write(this.manager, "cameraOffsetZ", -5f);
				Invoke(this.manager, "Awake");
			}
			catch
			{
				// Release partially constructed objects before propagating setup failure.
				this.TearDown();
				throw;
			}
		}

		/// <summary>
		/// Removes the camera rig before restoring the fixture's global state.
		/// </summary>
		[TearDown]
		public void TearDown()
		{
			try
			{
				// Setup may fail before the root is created.
				if (this.root != null)
					Object.DestroyImmediate(this.root);
			}
			finally
			{
				this.world?.Dispose();
				this.world = null;
			}
		}

		/// <summary>
		/// Orbits through horizontal and clamps both elevation limits without moving the focus.
		/// </summary>
		/// <param name="mode">The projection mode to exercise.</param>
		[TestCase(CameraMode.Perspective)]
		[TestCase(CameraMode.Orthographic)]
		public void Pitch_PreservesFocusAndDistanceAcrossPlane(CameraMode mode)
		{
			this.manager.SetCamera(mode, Extent);
			Vector3 focus = this.root.transform.position;
			float distance = this.camera.transform.localPosition.magnitude;
			foreach (float requested in new[] { 80f, 0f, -80f, -100f, 100f })
			{
				float current = Mathf.DeltaAngle(0f, this.camera.transform.localEulerAngles.x);
				Invoke(this.manager, "ApplyOrbitPitch", requested - current);
				Assert.AreEqual(Mathf.Clamp(requested, -80f, 80f),
					Mathf.DeltaAngle(0f, this.camera.transform.localEulerAngles.x), 0.001f);
				Assert.AreEqual(focus, this.root.transform.position);
				Assert.AreEqual(distance, this.camera.transform.localPosition.magnitude, 0.001f);
				this.AssertFocusCentered();
			}
		}

		/// <summary>
		/// Keeps the bounded focus centered during zoom below the plane and projection switching.
		/// </summary>
		/// <param name="mode">The initial projection mode.</param>
		[TestCase(CameraMode.Perspective)]
		[TestCase(CameraMode.Orthographic)]
		public void ZoomAndModeSwitch_PreserveFocusBelowPlane(CameraMode mode)
		{
			this.manager.SetCamera(mode, Extent);
			Invoke(this.manager, "ApplyOrbitPitch", -100f);
			Vector3 focus = this.root.transform.position;
			IZoomStrategy zoom = (IZoomStrategy)typeof(CameraManager)
				.GetField("zoomStrategy", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(this.manager);
			zoom.ZoomIn(this.camera, 1000f);
			this.AssertFocusCentered();
			zoom.ZoomOut(this.camera, 1000f);
			this.AssertFocusCentered();
			CameraMode next = mode == CameraMode.Perspective ? CameraMode.Orthographic : CameraMode.Perspective;
			this.manager.SetCamera(next, Extent);
			Assert.AreEqual(next == CameraMode.Orthographic, this.camera.orthographic);
			Assert.AreEqual(focus, this.root.transform.position);
			Assert.Less(this.camera.transform.position.y, 0f);
			this.AssertFocusCentered();
		}

		/// <summary>
		/// Clamps focus to a circle rather than admitting points inside only the old square bounds.
		/// </summary>
		[Test]
		public void FocusBounds_ProjectToPlaneAndClampExactCircularExtent()
		{
			this.manager.SetCamera(CameraMode.Perspective, Extent);
			this.root.transform.position = new Vector3(Extent, 50f, Extent);
			Invoke(this.manager, "LockPositionInBounds");
			Assert.AreEqual(0f, this.root.transform.position.y);
			Assert.AreEqual(Extent, this.root.transform.position.magnitude, 0.001f);
			this.AssertFocusCentered();
		}

		/// <summary>
		/// Requires the plane focus to remain in the center of the view and in front of the camera.
		/// </summary>
		private void AssertFocusCentered()
		{
			Vector3 viewport = this.camera.WorldToViewportPoint(this.root.transform.position);
			Assert.AreEqual(0.5f, viewport.x, 0.001f);
			Assert.AreEqual(0.5f, viewport.y, 0.001f);
			Assert.Greater(viewport.z, 0f);
			Assert.LessOrEqual(this.root.transform.position.magnitude, Extent + 0.001f);
		}

		/// <summary>
		/// Invokes private camera operations without relying on Edit Mode frame delta time.
		/// </summary>
		/// <param name="target">The camera manager.</param>
		/// <param name="method">The operation name.</param>
		/// <param name="arguments">The operation arguments.</param>
		private static void Invoke(object target, string method, params object[] arguments) => target.GetType()
			.GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, arguments);

		/// <summary>
		/// Configures the inactive rig's serialized offset before initialization.
		/// </summary>
		/// <param name="target">The manager to configure.</param>
		/// <param name="field">The serialized field name.</param>
		/// <param name="value">The configured value.</param>
		private static void Write(object target, string field, object value) => target.GetType()
			.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
	}
}
