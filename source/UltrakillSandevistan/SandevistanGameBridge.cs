using System;
using System.Reflection;
using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Best-effort reflection read of ULTRAKILL's pause flag. The mod never writes
/// the game's input state, so it cannot leave weapons locked.
/// </summary>
internal static class SandevistanGameBridge
{
	private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic |
		BindingFlags.Static | BindingFlags.Instance | BindingFlags.FlattenHierarchy;

	private static Type FindType(string name)
	{
		foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
		{
			if (assembly.GetName().Name == "Assembly-CSharp")
			{
				return assembly.GetType(name);
			}
		}
		return null;
	}

	private static object Instance(Type type)
	{
		return type?.GetProperty("Instance", Members)?.GetValue(null, null);
	}

	/// <summary>True while the game's own pause menu is open.</summary>
	internal static bool GamePaused()
	{
		try
		{
			Type type = FindType("OptionsManager");
			object manager = Instance(type);
			return manager != null && type.GetField("paused", Members)?.GetValue(manager) is bool paused && paused;
		}
		catch (Exception)
		{
			return false;
		}
	}

	/// <summary>Sets OptionsManager.paused via reflection. Used by the config menu
	/// to pause the game for real instead of only zeroing Time.timeScale.</summary>
	internal static void SetPaused(bool paused)
	{
		try
		{
			Type type = FindType("OptionsManager");
			object manager = Instance(type);
			if (manager != null)
			{
				type.GetField("paused", Members)?.SetValue(manager, paused);
			}
		}
		catch (Exception)
		{
		}
	}

	private static bool _playerInputLocked;
	private static readonly System.Collections.Generic.Dictionary<Behaviour, bool> _disabledBehaviours = new System.Collections.Generic.Dictionary<Behaviour, bool>();

	/// <summary>
	/// Best-effort lock of camera look and weapon/fire input while our menu is open.
	/// Disables common ULTRAKILL control components and restores their previous state.
	/// </summary>
	internal static void SetPlayerInputLocked(bool locked)
	{
		try
		{
			if (locked == _playerInputLocked) return;
			if (locked)
			{
				_disabledBehaviours.Clear();
				// Don't disable CameraController/NewMovement here: restoring them can leave camera frozen until pause/unpause.
				TryDisable("GunControl");
				TryDisable("FistControl");
				TryDisable("HookArm");
				TryDisable("PlatformerMovement");
				TryDisable("WeaponPos");
				_playerInputLocked = true;
			}
			else
			{
				foreach (var kv in _disabledBehaviours)
				{
					if (kv.Key != null) kv.Key.enabled = kv.Value;
				}
				_disabledBehaviours.Clear();
				_playerInputLocked = false;
			}
		}
		catch (Exception)
		{
			_playerInputLocked = locked;
		}
	}

	private static void TryDisable(string typeName)
	{
		try
		{
			Type type = FindType(typeName);
			if (type == null) return;
			UnityEngine.Object[] objects = UnityEngine.Object.FindObjectsOfType(type);
			foreach (UnityEngine.Object obj in objects)
			{
				Behaviour behaviour = obj as Behaviour;
				if (behaviour == null) continue;
				if (_disabledBehaviours.ContainsKey(behaviour)) continue;
				_disabledBehaviours[behaviour] = behaviour.enabled;
				behaviour.enabled = false;
			}
		}
		catch (Exception)
		{
		}
	}
}
