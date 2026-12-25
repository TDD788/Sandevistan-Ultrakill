using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Best-effort access to ULTRAKILL's pause flag and input while the config menu
/// is open. Everything changed here is restored when the menu closes.
/// </summary>
internal static class SandevistanGameBridge
{
	private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic |
		BindingFlags.Static | BindingFlags.Instance | BindingFlags.FlattenHierarchy;

	private static Assembly _gameAssembly;
	private static Type _optionsManagerType;
	private static PropertyInfo _optionsManagerInstanceProp;
	private static FieldInfo _optionsManagerPausedField;

	private static Assembly GetGameAssembly()
	{
		if (_gameAssembly != null)
		{
			return _gameAssembly;
		}
		foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
		{
			if (assembly.GetName().Name == "Assembly-CSharp")
			{
				_gameAssembly = assembly;
				return assembly;
			}
		}
		return null;
	}

	private static Type FindType(string name)
	{
		return GetGameAssembly()?.GetType(name);
	}

	private static void EnsureOptionsManagerCache()
	{
		if (_optionsManagerType != null)
		{
			return;
		}
		_optionsManagerType = FindType("OptionsManager");
		if (_optionsManagerType != null)
		{
			_optionsManagerInstanceProp = _optionsManagerType.GetProperty("Instance", Members);
			_optionsManagerPausedField = _optionsManagerType.GetField("paused", Members);
		}
	}

	private static object OptionsManagerInstance()
	{
		EnsureOptionsManagerCache();
		return _optionsManagerInstanceProp?.GetValue(null, null);
	}

	/// <summary>True while the game's own pause menu is open.</summary>
	internal static bool GamePaused()
	{
		try
		{
			object manager = OptionsManagerInstance();
			return manager != null && _optionsManagerPausedField?.GetValue(manager) is bool paused && paused;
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
			object manager = OptionsManagerInstance();
			if (manager != null)
			{
				_optionsManagerPausedField?.SetValue(manager, paused);
			}
		}
		catch (Exception)
		{
		}
	}

	private static bool _playerInputLocked;
	private static readonly HashSet<object> _disabledActions = new HashSet<object>();
	private static readonly Dictionary<Behaviour, bool> _disabledBehaviours = new Dictionary<Behaviour, bool>();
	private static MethodInfo _listEnabledActions;

	/// <summary>
	/// Blocks every player action (move, look, fire, use, pause) by disabling the
	/// enabled Input System actions. Call every frame while locked: it also catches
	/// actions the game re-enables. The menu reads legacy Input and IMGUI, so it
	/// keeps working.
	/// </summary>
	internal static void SetPlayerInputLocked(bool locked)
	{
		if (!locked)
		{
			ReleaseInput();
			return;
		}
		if (!DisableEnabledActions() && !_playerInputLocked)
		{
			// Fallback without the Input System: switch off the weapon scripts.
			TryDisable("GunControl");
			TryDisable("FistControl");
			TryDisable("HookArm");
		}
		_playerInputLocked = true;
	}

	/// <summary>Gives back exactly what was switched off.</summary>
	internal static void ClearLockedInputState()
	{
		ReleaseInput();
	}

	private static bool DisableEnabledActions()
	{
		try
		{
			_listEnabledActions ??= Type.GetType("UnityEngine.InputSystem.InputSystem, Unity.InputSystem")
				?.GetMethod("ListEnabledActions", Type.EmptyTypes);
			if (!(_listEnabledActions?.Invoke(null, null) is IEnumerable actions))
			{
				return false;
			}
			foreach (object action in actions)
			{
				action.GetType().GetMethod("Disable", Type.EmptyTypes)?.Invoke(action, null);
				_disabledActions.Add(action);
			}
			return true;
		}
		catch (Exception exception)
		{
			SandevistanPlugin.LogDebug("Input lock failed: " + exception.Message);
			return false;
		}
	}

	private static void ReleaseInput()
	{
		foreach (object action in _disabledActions)
		{
			try
			{
				action.GetType().GetMethod("Enable", Type.EmptyTypes)?.Invoke(action, null);
			}
			catch (Exception)
			{
				// The action was disposed with its scene.
			}
		}
		_disabledActions.Clear();
		foreach (KeyValuePair<Behaviour, bool> pair in _disabledBehaviours)
		{
			if (pair.Key != null)
			{
				pair.Key.enabled = pair.Value;
			}
		}
		_disabledBehaviours.Clear();
		_playerInputLocked = false;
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
