using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Loads the V2 prefab from the game's Addressables catalogue when no level has it
/// in memory. The key is searched at run time rather than hard-coded, and
/// reflection avoids a build reference. The handle is kept, so the meshes stay loaded.
/// </summary>
internal sealed class SandevistanV2Loader
{
	private const BindingFlags Public = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;

	private Queue<object> _candidates;
	private object _handle;

	/// <summary>True once there is nothing left to try.</summary>
	internal bool Exhausted => _candidates != null && _candidates.Count == 0 && _handle == null;

	/// <summary>Call now and then; returns a prefab when a load has finished.</summary>
	internal GameObject Poll()
	{
		try
		{
			Type addressables = Type.GetType("UnityEngine.AddressableAssets.Addressables, Unity.Addressables");
			if (addressables == null)
			{
				return null;
			}
			if (_handle != null)
			{
				Type type = _handle.GetType();
				if (!(bool)type.GetProperty("IsDone", Public).GetValue(_handle, null))
				{
					return null;
				}
				GameObject result = type.GetProperty("Result", Public).GetValue(_handle, null) as GameObject;
				object finishedHandle = _handle;
				_handle = null;
				if (result != null)
				{
					return result;
				}
				TryReleaseHandle(addressables, finishedHandle);
			}
			if (_candidates == null)
			{
				_candidates = FindCandidates(addressables);
			}
			if (_candidates != null && _candidates.Count > 0)
			{
				object key = _candidates.Dequeue();
				SandevistanPlugin.LogDebug("Loading V2 prefab: " + key);
				foreach (MethodInfo method in addressables.GetMethods(Public))
				{
					ParameterInfo[] parameters = method.GetParameters();
					if (method.Name == "LoadAssetAsync" && method.IsGenericMethodDefinition &&
						parameters.Length == 1 && parameters[0].ParameterType == typeof(object))
					{
						_handle = method.MakeGenericMethod(typeof(GameObject)).Invoke(null, new[] { key });
						break;
					}
				}
			}
		}
		catch (Exception exception)
		{
			if (_handle != null)
			{
				Type addressables = Type.GetType("UnityEngine.AddressableAssets.Addressables, Unity.Addressables");
				if (addressables != null)
				{
					TryReleaseHandle(addressables, _handle);
				}
				_handle = null;
			}
			SandevistanPlugin.LogDebug("V2 Addressables load failed: " + exception.Message);
		}
		return null;
	}

	private static void TryReleaseHandle(Type addressables, object handle)
	{
		try
		{
			foreach (MethodInfo method in addressables.GetMethods(Public))
			{
				ParameterInfo[] parameters = method.GetParameters();
				if (method.Name == "Release" && !method.IsGenericMethodDefinition &&
					parameters.Length == 1 && parameters[0].ParameterType.IsAssignableFrom(handle.GetType()))
				{
					method.Invoke(null, new[] { handle });
					return;
				}
			}
		}
		catch (Exception)
		{
		}
	}

	private static string GetFileNameSafe(string path)
	{
		int slash = path.LastIndexOf('/');
		int backslash = path.LastIndexOf('\\');
		int sep = slash > backslash ? slash : backslash;
		return sep >= 0 ? path.Substring(sep + 1) : path;
	}

	// Null while the catalogue is not ready yet, so that a later call searches again.
	private static Queue<object> FindCandidates(Type addressables)
	{
		Type locatorType = Type.GetType("UnityEngine.AddressableAssets.ResourceLocators.IResourceLocator, Unity.Addressables");
		PropertyInfo keys = locatorType?.GetProperty("Keys");
		IEnumerable locators = addressables.GetProperty("ResourceLocators", Public)?.GetValue(null, null) as IEnumerable;
		if (keys == null || locators == null)
		{
			return null;
		}
		List<string> found = new List<string>();
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		bool any = false;
		foreach (object locator in locators)
		{
			if (locator == null)
			{
				continue;
			}
			if (!(keys.GetValue(locator, null) is IEnumerable keyEnumerable))
			{
				continue;
			}
			foreach (object key in keyEnumerable)
			{
				any = true;
				if (key is string path && path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) &&
					GetFileNameSafe(path).StartsWith("V2", StringComparison.OrdinalIgnoreCase) && seen.Add(path))
				{
					found.Add(path);
				}
			}
		}
		if (!any)
		{
			return null;
		}
		// Enemy folders first, then the plainest name ("V2" before "V2 Arm").
		found.Sort((a, b) => Score(a).CompareTo(Score(b)));
		SandevistanPlugin.LogDebug("V2 candidates in the catalogue: " + found.Count);
		return new Queue<object>(found);
	}

	private static int Score(string path)
	{
		bool enemy = path.IndexOf("Enem", StringComparison.OrdinalIgnoreCase) >= 0;
		string name = GetFileNameSafe(path);
		int dot = name.LastIndexOf('.');
		int nameLength = dot >= 0 ? dot : name.Length;
		return (enemy ? 0 : 1000) + nameLength;
	}
}
