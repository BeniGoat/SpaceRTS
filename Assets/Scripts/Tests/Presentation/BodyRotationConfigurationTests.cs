using NUnit.Framework;
using SpaceRTS.Factories;
using SpaceRTS.Models;
using SpaceRTS.Models.Components;
using UnityEditor;
using UnityEngine;

namespace SpaceRTS.Tests.Presentation
{
	/// <summary>
	/// Verifies orbital wrappers do not rotate independently while bodies retain axial rotation.
	/// </summary>
	public class BodyRotationConfigurationTests
	{
		private const string BodyPrefabPath = "Assets/Prefabs/System_Body.prefab";

		/// <summary>
		/// Requires wrappers to omit legacy rotation and retain their shared body prefab reference.
		/// </summary>
		/// <param name="prefabPath">The factory wrapper prefab to inspect.</param>
		[TestCase("Assets/Prefabs/Planet.prefab")]
		[TestCase("Assets/Prefabs/Moon.prefab")]
		public void FactoryWrapper_HasNoRotatorAndRetainsBodyPrefab(string prefabPath)
		{
			GameObject prefab = LoadPrefab(prefabPath);
			Assert.IsNull(prefab.GetComponent<Rotator>(), "Orbital wrappers must not have an independent Rotator.");
			SystemBodyFactory factory = prefab.GetComponent<SystemBodyFactory>();
			Assert.IsNotNull(factory, "The wrapper must retain its body factory.");
			SerializedObject serializedFactory = new(factory);
			SerializedProperty childBody = serializedFactory.FindProperty("childBodyPrefab");
			Assert.IsNotNull(childBody, "The body factory must retain its child prefab field.");
			Assert.AreEqual(LoadPrefab(BodyPrefabPath).GetComponent<SystemBody>(), childBody.objectReferenceValue);
		}

		/// <summary>
		/// Preserves enabled axial rotation on the actual bodies rather than their factory wrappers.
		/// </summary>
		/// <param name="prefabPath">The body prefab to inspect.</param>
		[TestCase(BodyPrefabPath)]
		[TestCase("Assets/Prefabs/Sun.prefab")]
		public void BodyPrefab_RetainsEnabledAxialRotator(string prefabPath)
		{
			SystemBody body = LoadPrefab(prefabPath).GetComponentInChildren<SystemBody>(includeInactive: true);
			Assert.IsNotNull(body, "The prefab must contain a system body.");
			Rotator rotator = body.GetComponent<Rotator>();
			Assert.IsNotNull(rotator, "The body must retain its axial Rotator.");
			Assert.IsTrue(rotator.enabled, "Body axial rotation must remain enabled.");
		}

		/// <summary>
		/// Loads the actual prefab asset without creating scene objects or invoking lifecycle hooks.
		/// </summary>
		/// <param name="prefabPath">The project-relative prefab path.</param>
		/// <returns>The loaded prefab asset.</returns>
		private static GameObject LoadPrefab(string prefabPath)
		{
			GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
			Assert.IsNotNull(prefab, "The prefab must exist: " + prefabPath);
			return prefab;
		}
	}
}
