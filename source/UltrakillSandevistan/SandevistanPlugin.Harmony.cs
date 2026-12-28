using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;


namespace UltrakillSandevistan;

public partial class SandevistanPlugin
{
	private void SetupHarmony()
	{
		_harmony = new Harmony(PluginGuid);
	}

	private void TryPatchPlayerClasses()
	{
		if (_playerPatched || _playerPatchAttempted || _harmony == null)
		{
			return;
		}

		Assembly gameAssembly = null;
		foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
		{
			if (assembly.GetName().Name == "Assembly-CSharp")
			{
				gameAssembly = assembly;
				break;
			}
		}

		if (gameAssembly == null)
		{
			if (!_playerPatchUnavailableLogged)
			{
				Logger.LogWarning("Assembly-CSharp is not loaded yet; player movement will use the safe world-time fallback until it becomes available.");
				_playerPatchUnavailableLogged = true;
			}
			return;
		}

		Type movementType = gameAssembly.GetType("NewMovement");
		if (movementType == null)
		{
			try
			{
				foreach (Type type in gameAssembly.GetTypes())
				{
					if (type.Name == "NewMovement")
					{
						movementType = type;
						break;
					}
				}
			}
			catch (ReflectionTypeLoadException exception)
			{
				foreach (Type type in exception.Types)
				{
					if (type != null && type.Name == "NewMovement")
					{
						movementType = type;
						break;
					}
				}
			}
		}

		if (movementType == null)
		{
			_playerPatchAttempted = true;
			Logger.LogWarning("NewMovement was not found; world slow motion is limited to 0.55x so player controls remain usable.");
			return;
		}

		TryPatchTimestopperTimeProvider();
		SlideAudioCleanupPatch.Install(_harmony, movementType);

		MethodInfo[] movementMethods = movementType.GetMethods(
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		foreach (MethodInfo method in movementMethods)
		{
			if (!method.IsAbstract && !method.IsSpecialName && method.GetMethodBody() != null)
			{
				PatchPlayerVelocityScope(method);
			}
		}

		int patchedMethodCount = 0;
		bool patchedFixedUpdate = false;
		Patches.RewrittenTimeCalls = 0;
		Patches.RewrittenForceCalls = 0;
		foreach (MethodInfo method in movementMethods)
		{
			if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
			{
				continue;
			}

			try
			{
				PatchPlayerRigidbodyCalls(method);
				HarmonyMethod transpiler = new HarmonyMethod(
					typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerTimeReads)));
				_harmony.Patch(method, transpiler: transpiler);
				_harmony.Patch(method, transpiler: new HarmonyMethod(
					typeof(Patches).GetMethod(nameof(Patches.ReplaceMovementInvokes))));
				patchedMethodCount++;
				if (method.Name == "FixedUpdate")
				{
					patchedFixedUpdate = true;
				}
			}
			catch (Exception exception)
			{
				Logger.LogError("Could not patch NewMovement." + method.Name + ": " + exception.Message);
			}
		}

		int patchedStateMachines = PatchPlayerStateMachineTypes(
			movementType,
			skipExternalTranspilers: false);
		PatchKnownPlayerPhysicsTypes(gameAssembly);
		TryPatchNewMovementValues();
		PatchPlayerWeaponClasses(gameAssembly, skipExternalTranspilers: false);
		PatchPlayerArmClasses(gameAssembly);
		try
		{
			int coinMethods = CoinInteractionPatch.Install(_harmony);
			if (coinMethods > 0)
			{
				Logger.LogInfo("Coin interaction timing installed on " + coinMethods +
					" methods; " + CoinInteractionPatch.RewrittenCallbacks +
					" delayed callbacks use the armament clock.");
			}
			else
			{
				Logger.LogWarning("Coin interaction callbacks were not found; ricochet delays remain on the world clock.");
			}
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not install coin interaction timing: " + exception.Message);
		}
		PatchPlatformerClasses(gameAssembly);
		PatchHookArm(gameAssembly);
		PatchPlayerFeedbackClasses(gameAssembly);
		PatchRiddenRocket(gameAssembly);
		PatchBoostedEnemyClasses(gameAssembly);
		PatchExternalCameraMod();
		_playerPatchAttempted = true;
		_playerPatched = patchedFixedUpdate && patchedMethodCount > 0;
		PatchBloodClasses(gameAssembly);
		TryPatchSpeedometer();
		TryPatchGroundState();
		if (_playerPatched)
		{
			Logger.LogInfo("Player/world speed separation enabled; rewrote " + Patches.RewrittenTimeCalls + " time reads and " + Patches.RewrittenForceCalls + " force calls across " + patchedMethodCount + " NewMovement methods, " + patchedStateMachines + " player coroutines, and player weapon timers.");
		}
		else
		{
			Logger.LogWarning("Player physics timing could not be patched completely; world slow motion is limited to 0.55x.");
		}
	}

	private void TryPatchNewMovementValues()
	{
		if (_newMovementPatched || _harmony == null)
		{
			return;
		}

		try
		{
			int installed = NewMovementPatch.Install(_harmony);
			_newMovementPatched = installed > 0;
			if (_newMovementPatched)
			{
				ApplyPhysicsSettings();
				Logger.LogInfo("NewMovement physics patches installed: " + installed + " hooks (jump, wall jump, gravity).");
			}
			else
			{
				Logger.LogWarning("NewMovement physics patches were not installed; jump, wall jump and gravity settings stay inactive.");
			}
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not install NewMovement physics patches: " + exception.Message);
		}
	}

	private void TryPatchSpeedometer()
	{
		if (_speedometerPatched || _harmony == null)
		{
			return;
		}

		try
		{
			_speedometerPatched = SpeedometerPatch.Install(_harmony) > 0;
			if (_speedometerPatched)
			{
				Logger.LogInfo("Speedometer normalized to the player clock.");
			}
			else
			{
				Logger.LogWarning("Speedometer was not found; the HUD speed readout may keep showing the physical clock.");
			}
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not install the speedometer patch: " + exception.Message);
		}
	}

	private void TryPatchGroundState()
	{
		if (_groundStatePatched || _harmony == null)
		{
			return;
		}

		try
		{
			_groundStatePatched = SandevistanGroundState.Install(_harmony) > 0;
			if (_groundStatePatched)
			{
				Logger.LogInfo("Ground state assist installed (probe overrides a lost ground flag while Sandevistan is active).");
				Logger.LogInfo("Patch status: movement=" + _playerPatched + " newMovement=" + _newMovementPatched + " speedometer=" + _speedometerPatched + " ground=" + _groundStatePatched);
			}
			else
			{
				Logger.LogWarning("GroundCheckGroup.onGround was not found; the ground probe stays diagnostic only.");
			}
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not install the ground state assist: " + exception.Message);
		}
	}

	private void PatchBloodClasses(Assembly gameAssembly)
	{
		if (_harmony == null)
		{
			return;
		}
		foreach (string typeName in new[] { "BloodAbsorber", "BloodFiller" })
		{
			Type type = gameAssembly.GetType(typeName) ?? FindTypeBySimpleName(gameAssembly, typeName);
			if (type == null)
			{
				Logger.LogWarning("Blood healing timing class not found: " + typeName);
				continue;
			}
			int patched = 0;
			foreach (MethodInfo method in type.GetMethods(
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
				{
					continue;
				}
				try
				{
					_harmony.Patch(method, transpiler: new HarmonyMethod(
						typeof(Patches).GetMethod(nameof(Patches.ReplaceBloodTimeReads))));
					patched++;
				}
				catch (Exception exception)
				{
					Logger.LogWarning("Could not patch blood healing timing " + typeName + "." + method.Name + ": " + exception.Message);
				}
			}
			Logger.LogInfo("Blood healing timing installed on " + patched + " " + typeName + " methods (real-time while Sandevistan is active).");
		}
	}

	private void ApplyPhysicsSettings()
	{
		NewMovementPatch.Configure(1f, 1f, 1f);
	}

	private void PatchKnownPlayerPhysicsTypes(Assembly gameAssembly)
	{
		(string TypeName, string MethodName)[] targets =
		{
			("GroundCheck", "UpdateState"),
			("ClimbStep", "FixedUpdate"),
			("CustomGravity", "FixedUpdate")
		};
		foreach ((string typeName, string methodName) in targets)
		{
			Type targetType = gameAssembly.GetType(typeName) ?? FindTypeBySimpleName(gameAssembly, typeName);
			MethodInfo target = targetType == null ? null : AccessTools.Method(targetType, methodName);
			if (target == null || target.IsAbstract || target.GetMethodBody() == null)
			{
				continue;
			}
			PatchPlayerVelocityScope(target);
			PatchPlayerRigidbodyCalls(target);
			if (GetExternalTranspilerOwner(target) != null)
			{
				continue;
			}
			try
			{
				_harmony.Patch(target, transpiler: new HarmonyMethod(
					typeof(Patches).GetMethod(typeName == "CustomGravity"
						// Shared with enemies and props: player clock only inside the player scope.
						? nameof(Patches.ReplacePlatformerTimeReads)
						: nameof(Patches.ReplacePlayerTimeReads))));
				Logger.LogInfo("Patched player physics timing: " + typeName + "." + methodName);
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not patch " + typeName + "." + methodName + ": " + exception.Message);
			}
		}

		// ULTRAKILL also uses an AddForce helper component. Patch its instance
		// methods, but the velocity scope only activates when that component belongs
		// to the player hierarchy; enemy instances remain untouched.
		Type forceType = gameAssembly.GetType("AddForce") ?? FindTypeBySimpleName(gameAssembly, "AddForce");
		if (forceType == null)
		{
			return;
		}

		foreach (MethodInfo method in forceType.GetMethods(
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
		{
			if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
			{
				continue;
			}
			PatchPlayerVelocityScope(method);
			PatchPlayerRigidbodyCalls(method);
			if (GetExternalTranspilerOwner(method) != null)
			{
				continue;
			}
			try
			{
				_harmony.Patch(method, transpiler: new HarmonyMethod(
					typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerTimeReads))));
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not patch player AddForce helper " + method.Name + ": " + exception.Message);
			}
		}
	}


	private void PatchPlayerRigidbodyCalls(MethodBase method)
	{
		try
		{
			_harmony.Patch(method, transpiler: new HarmonyMethod(
				typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerRigidbodyCalls))));
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not patch Rigidbody calls in " + method.DeclaringType?.Name + "." + method.Name + ": " + exception.Message);
		}
	}

	private void PatchPlayerVelocityScope(MethodBase method)
	{
		try
		{
			_harmony.Patch(
				method,
				prefix: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.EnterPlayerVelocityScope))),
				finalizer: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ExitPlayerVelocityScope))));
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not add player-velocity scope to " + method.DeclaringType?.Name + "." + method.Name + ": " + exception.Message);
		}
	}

	private bool TryPatchTimestopperTimeProvider()
	{
		if (_timestopperHooksInstalled)
		{
			return true;
		}
		if (_harmony == null)
		{
			return false;
		}

		Type timestopperType = null;
		foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
		{
			timestopperType = assembly.GetType("The_Timestopper.Timestopper", throwOnError: false);
			if (timestopperType != null)
			{
				break;
			}
		}

		if (timestopperType == null)
		{
			return false;
		}

		MethodInfo deltaTimeGetter = AccessTools.PropertyGetter(timestopperType, "playerDeltaTime");
		MethodInfo fixedDeltaTimeGetter = AccessTools.PropertyGetter(timestopperType, "playerFixedDeltaTime");
		MethodInfo timeScaleGetter = AccessTools.PropertyGetter(timestopperType, "playerTimeScale");
		if (deltaTimeGetter == null || fixedDeltaTimeGetter == null || timeScaleGetter == null)
		{
			return false;
		}

		try
		{
			MethodInfo stopTimeMethod = AccessTools.Method(timestopperType, "StopTime", new[] { typeof(float) });
			if (stopTimeMethod != null)
			{
				_harmony.Patch(stopTimeMethod, prefix: new HarmonyMethod(
					typeof(Patches).GetMethod(nameof(Patches.BeforeTimestopperStopTime))));
			}
			_harmony.Patch(deltaTimeGetter, postfix: new HarmonyMethod(
				typeof(Patches).GetMethod(nameof(Patches.OverrideTimestopperDeltaTime))));
			_harmony.Patch(fixedDeltaTimeGetter, postfix: new HarmonyMethod(
				typeof(Patches).GetMethod(nameof(Patches.OverrideTimestopperFixedDeltaTime))));
			_harmony.Patch(timeScaleGetter, postfix: new HarmonyMethod(
				typeof(Patches).GetMethod(nameof(Patches.OverrideTimestopperTimeScale))));
			_timestopperHooksInstalled = true;
			return true;
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not connect to The Timestopper's player-time hooks: " + exception.Message);
			return false;
		}
	}

	private void PatchPlatformerClasses(Assembly gameAssembly)
	{
		Type platformerType = gameAssembly.GetType("PlatformerMovement") ??
			FindTypeBySimpleName(gameAssembly, "PlatformerMovement");
		if (platformerType == null)
		{
			Logger.LogWarning("PlatformerMovement was not found; Clash remains unavailable.");
			return;
		}

		int patched = 0;
		foreach (MethodInfo method in platformerType.GetMethods(
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
		{
			if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null ||
				!MethodUsesEnemyClock(method))
			{
				continue;
			}
			try
			{
				PatchPlayerVelocityScope(method);
				PatchPlayerRigidbodyCalls(method);
				_harmony.Patch(method, transpiler: new HarmonyMethod(
					typeof(Patches).GetMethod(nameof(Patches.ReplacePlatformerTimeReads))));
				patched++;
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not patch PlatformerMovement." + method.Name + ": " + exception.Message);
			}
		}
		Logger.LogInfo("Clash local-player timing installed across " + patched +
			" PlatformerMovement methods; remote network rigs are not modified.");
	}

	private void PatchPlayerWeaponClasses(Assembly gameAssembly, bool skipExternalTranspilers)
	{
		foreach (string typeName in PlayerWeaponTypeNames)
		{
			Type weaponType = gameAssembly.GetType(typeName) ??
				FindTypeBySimpleName(gameAssembly, typeName);
			if (weaponType == null)
			{
				continue;
			}

			foreach (MethodInfo method in weaponType.GetMethods(
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
				{
					continue;
				}

				PatchPlayerVelocityScope(method);
				PatchPlayerRigidbodyCalls(method);
				if (skipExternalTranspilers && GetExternalTranspilerOwner(method) != null)
				{
					continue;
				}

				try
				{
					_harmony.Patch(method,
						transpiler: new HarmonyMethod(
							typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerArmamentTimeReads))));
					if (string.Equals(typeName, "WeaponCharges", StringComparison.Ordinal) && method.Name == "Update")
					{
						_harmony.Patch(method,
							prefix: new HarmonyMethod(typeof(Patches).GetMethod(
								nameof(Patches.CapturePunchStaminaBeforeUpdate))),
							postfix: new HarmonyMethod(typeof(Patches).GetMethod(
								nameof(Patches.ApplyPlayerPunchStaminaClock))));
					}
				}
				catch (Exception exception)
				{
					Logger.LogWarning("Could not patch player weapon timing " +
						weaponType.Name + "." + method.Name + ": " + exception.Message);
				}
			}

			PatchPlayerStateMachineTypes(weaponType, skipExternalTranspilers, useWeaponClock: true);
		}
	}

	private void PatchPlayerArmClasses(Assembly gameAssembly)
	{
		foreach (string typeName in PlayerArmTypeNames)
		{
			Type armType = gameAssembly.GetType(typeName) ??
				FindTypeBySimpleName(gameAssembly, typeName);
			if (armType == null)
			{
				continue;
			}

			foreach (MethodInfo method in armType.GetMethods(
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
				{
					continue;
				}

				PatchPlayerVelocityScope(method);
				PatchPlayerRigidbodyCalls(method);

				try
				{
					_harmony.Patch(method,
						transpiler: new HarmonyMethod(
							typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerWeaponTimeReads))));
				}
				catch (Exception exception)
				{
					Logger.LogWarning("Could not patch player arm timing " +
						armType.Name + "." + method.Name + ": " + exception.Message);
				}
			}

			PatchPlayerStateMachineTypes(armType, skipExternalTranspilers: false, useWeaponClock: false);
		}
		Logger.LogInfo("Punch arm timing follows the player clock (Feedbacker and Knuckleblaster).");
	}

	private void PatchHookArm(Assembly gameAssembly)
	{
		Type hookType = gameAssembly.GetType("HookArm") ?? FindTypeBySimpleName(gameAssembly, "HookArm");
		if (hookType == null)
		{
			Logger.LogWarning("HookArm was not found; Whiplash remains on the world clock.");
			return;
		}

		string[] methodNames = { "Update", "FixedUpdate", "SemiBlockCheck", "UpdateLineRendererPositions" };
		foreach (string methodName in methodNames)
		{
			MethodInfo method = hookType.GetMethod(methodName,
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (method == null || method.IsAbstract || method.GetMethodBody() == null)
			{
				continue;
			}
			try
			{
				PatchPlayerVelocityScope(method);
				PatchPlayerRigidbodyCalls(method);
				string transpilerName = methodName == "FixedUpdate"
					? nameof(Patches.ReplaceHookArmFixedUpdateTimeReads)
					: nameof(Patches.ReplacePlayerArmamentTimeReads);
				_harmony.Patch(method,
					transpiler: new HarmonyMethod(typeof(Patches).GetMethod(transpilerName)));
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not patch HookArm." + methodName + ": " + exception.Message);
			}
		}
		Logger.LogInfo("HookArm real-time 1.0 coverage installed; anti-HP time reads preserved=" +
			Patches.PreservedHookArmAntiHpReads + " (expected 2).");
	}

	private void PatchPlayerFeedbackClasses(Assembly gameAssembly)
	{
		foreach (string typeName in PlayerFeedbackTypeNames)
		{
			Type feedbackType = gameAssembly.GetType(typeName) ??
				FindTypeBySimpleName(gameAssembly, typeName);
			if (feedbackType == null)
			{
				continue;
			}

			int patchedMethods = 0;
			foreach (MethodInfo method in feedbackType.GetMethods(
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
				{
					continue;
				}

				try
				{
					_harmony.Patch(method,
						postfix: feedbackType.Name == "TimeController"
							? new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ReassertSandevistanTime)))
							: null,
						transpiler: new HarmonyMethod(
							typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerWeaponTimeReads))));
					patchedMethods++;
				}
				catch (Exception exception)
				{
					Logger.LogWarning("Could not patch player feedback timing " +
						feedbackType.Name + "." + method.Name + ": " + exception.Message);
				}
			}

			int patchedCoroutines = PatchPlayerStateMachineTypes(feedbackType, skipExternalTranspilers: false);
			if (DebugLogging)
			{
				LogDebug("Player feedback timing: " + feedbackType.Name +
					" methods=" + patchedMethods + " coroutines=" + patchedCoroutines);
			}
		}
	}

	private void PatchRiddenRocket(Assembly gameAssembly)
	{
		Type grenadeType = gameAssembly.GetType("Grenade") ?? FindTypeBySimpleName(gameAssembly, "Grenade");
		if (grenadeType == null)
		{
			return;
		}

		foreach (MethodInfo method in grenadeType.GetMethods(
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
		{
			if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
			{
				continue;
			}

			try
			{
				if (method.Name == "FixedUpdate")
				{
					_harmony.Patch(method,
						prefix: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.RiddenRocketSpeedPrefix))),
						finalizer: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.RiddenRocketSpeedPostfix))),
						transpiler: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ReplaceRiddenRocketTimeReads))));
				}
				else
				{
					_harmony.Patch(method,
						transpiler: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ReplaceRiddenRocketTimeReads))));
				}
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not patch ridden rocket timing " +
					method.Name + ": " + exception.Message);
			}
		}
	}

	private void PatchBoostedEnemyClasses(Assembly gameAssembly)
	{
		int patchedMethods = 0;
		int patchedCoroutines = 0;
		Type enemyIdentifierType = gameAssembly.GetType("EnemyIdentifier") ??
			FindTypeBySimpleName(gameAssembly, "EnemyIdentifier");
		MethodInfo identifierAwake = enemyIdentifierType?.GetMethod("Awake",
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		MethodInfo identifierStart = enemyIdentifierType?.GetMethod("Start",
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		if (identifierAwake != null && identifierStart != null)
		{
			HarmonyMethod designationPostfix = new HarmonyMethod(
				typeof(Patches).GetMethod(nameof(Patches.DesignateEnemyOnSpawn)));
			_harmony.Patch(identifierAwake, postfix: designationPostfix);
			// Start does not reroll: it only retries ApplyDesignatedBoost after the
			// enemy's health, animator and navigation references are initialized.
			_harmony.Patch(identifierStart, postfix: designationPostfix);
		}
		else
		{
			Logger.LogWarning("EnemyIdentifier.Awake/Start was not found; persistent enemy Sandevistan designations cannot be installed.");
		}

		foreach (string methodName in new[] { "ConfigureSpeed", "ApplySpeedModifiers" })
		{
			MethodInfo speedMethod = typeof(Enemy).GetMethod(methodName,
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (speedMethod != null)
			{
				_harmony.Patch(speedMethod,
					postfix: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.RecaptureEnemyBaseMotion))));
			}
		}

		Type enemyScriptType = gameAssembly.GetType("EnemyScript") ?? FindTypeBySimpleName(gameAssembly, "EnemyScript");
		Type[] allTypes;
		try
		{
			allTypes = gameAssembly.GetTypes();
		}
		catch (ReflectionTypeLoadException exception)
		{
			allTypes = exception.Types;
		}

		foreach (Type type in allTypes)
		{
			if (type == null)
			{
				continue;
			}
			bool isEnemyBase = type == typeof(Enemy) || type == enemyScriptType;
			bool isEnemy = isEnemyBase || typeof(Enemy).IsAssignableFrom(type) ||
				(enemyScriptType != null && enemyScriptType.IsAssignableFrom(type));
			if (!isEnemy && type.Name != "Projectile")
			{
				continue;
			}
			if (type.IsAbstract || type.IsInterface)
			{
				continue;
			}

			foreach (MethodInfo method in type.GetMethods(
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
				{
					continue;
				}
				bool isProjectileStart = type.Name == "Projectile" && method.Name == "Start";
				if (!isProjectileStart && !MethodUsesEnemyClock(method))
				{
					continue;
				}
				try
				{
					HarmonyMethod prefix = new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.EnterEnemyScope)));
					HarmonyMethod finalizer = new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ExitEnemyScope)));
					bool animatorFeedsRigidbody =
						(type.Name == "ZombieMelee" && method.Name == "Update") ||
						(type.Name == "Guttertank" && method.Name == "FixedUpdate") ||
						(type.Name == "Gutterman" && method.Name == "FixedUpdate") ||
						(type.Name == "Ferryman" && method.Name == "Update") ||
						(type.Name == "Mannequin" && method.Name == "FixedUpdate") ||
						(type.Name == "Mindflayer" && method.Name == "FixedUpdate") ||
						(type.Name == "Minotaur" &&
							(method.Name == "Update" || method.Name == "FixedUpdate")) ||
						(type.Name == "ZombieProjectiles" &&
							(method.Name == "FixedUpdate" || method.Name == "LateUpdate"));
					HarmonyMethod transpiler = new HarmonyMethod(typeof(Patches).GetMethod(animatorFeedsRigidbody
						? nameof(Patches.ReplaceBoostedEnemyAnimatorSpeedReads)
						: nameof(Patches.ReplaceBoostedEnemyTimeReads)));

					// One wrapper per method. A second speed prefix/postfix pair used a
					// different __state type and broke Harmony's IL wrapper. Velocity
					// conversion below already covers projectile movement.
					_harmony.Patch(method, prefix: prefix, finalizer: finalizer, transpiler: transpiler);

					if (type.Name == "Projectile" && method.Name == "Start")
					{
						_harmony.Patch(method,
							postfix: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.MarkEnemyProjectile))));
					}
					patchedMethods++;
				}
				catch (Exception exception)
				{
					Logger.LogWarning("Could not patch boosted enemy timing " +
						type.Name + "." + method.Name + ": " + exception.Message);
				}
			}
			foreach (Type nestedType in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
			{
				MethodInfo moveNext = nestedType.GetMethod(
					"MoveNext",
					BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (moveNext == null || moveNext.IsAbstract || moveNext.GetMethodBody() == null ||
					!MethodUsesEnemyClock(moveNext))
				{
					continue;
				}
				try
				{
					_harmony.Patch(moveNext,
						prefix: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.EnterEnemyScope))),
						finalizer: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ExitEnemyScope))),
						transpiler: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ReplaceBoostedEnemyTimeReads))));
					patchedCoroutines++;
				}
				catch (Exception exception)
				{
					Logger.LogWarning("Could not patch boosted enemy coroutine " +
						nestedType.Name + ": " + exception.Message);
				}
			}
		}
		Logger.LogInfo("Enemy Sandevistan clock coverage: " + patchedMethods +
			" methods and " + patchedCoroutines + " coroutines (IL filtered).");
	}

	private static HashSet<MethodBase> GetEnemyClockMemberSet()
	{
		if (_enemyClockMemberSet != null)
		{
			return _enemyClockMemberSet;
		}
		MethodBase[] clockMembers =
		{
			AccessTools.PropertyGetter(typeof(Time), nameof(Time.deltaTime)),
			AccessTools.PropertyGetter(typeof(Time), nameof(Time.fixedDeltaTime)),
			AccessTools.PropertyGetter(typeof(Time), nameof(Time.time)),
			AccessTools.PropertyGetter(typeof(Time), nameof(Time.fixedTime)),
			AccessTools.PropertyGetter(typeof(Time), nameof(Time.timeScale)),
			AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.Invoke), new[] { typeof(string), typeof(float) }),
			AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.CancelInvoke), new[] { typeof(string) }),
			AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.CancelInvoke), Type.EmptyTypes),
			AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.IsInvoking), new[] { typeof(string) }),
			AccessTools.Method(typeof(TimeSince), "op_Implicit", new[] { typeof(TimeSince) }),
			AccessTools.Method(typeof(TimeSince), "op_Implicit", new[] { typeof(float) }),
			AccessTools.PropertyGetter(typeof(Rigidbody), nameof(Rigidbody.velocity)),
			AccessTools.PropertySetter(typeof(Rigidbody), nameof(Rigidbody.velocity)),
			AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddForce), new[] { typeof(Vector3), typeof(ForceMode) }),
			AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddForce), new[] { typeof(Vector3) }),
			AccessTools.Constructor(typeof(WaitForSeconds), new[] { typeof(float) })
		};
		_enemyClockMemberSet = new HashSet<MethodBase>();
		foreach (MethodBase member in clockMembers)
		{
			if (member != null)
			{
				_enemyClockMemberSet.Add(member);
			}
		}
		return _enemyClockMemberSet;
	}

	private static bool MethodUsesEnemyClock(MethodBase method)
	{
		if (method == null || method.GetMethodBody() == null)
		{
			return false;
		}
		HashSet<MethodBase> clockMemberSet = GetEnemyClockMemberSet();
		try
		{
			foreach (KeyValuePair<System.Reflection.Emit.OpCode, object> instruction in PatchProcessor.ReadMethodBody(method))
			{
				if (instruction.Value is MethodBase calledMethod &&
					clockMemberSet.Contains(calledMethod))
				{
					return true;
				}
			}
		}
		catch (Exception)
		{
			return false;
		}
		return false;
	}

	// ImprovedCameraMovement (ukmod_improvedcamera) drives its springs, shake and
	// view-roll from CameraController.LateUpdate with the world clock, so its
	// recovery and animations stalled during Sandevistan. Move it to the player clock.
	private void PatchExternalCameraMod()
	{
		foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
		{
			if (assembly.GetName().Name != "ukmod_improvedcamera")
			{
				continue;
			}

			Type[] types;
			try
			{
				types = assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException exception)
			{
				types = exception.Types;
			}

			int patched = 0;
			foreach (Type type in types)
			{
				if (type == null || type.IsAbstract || type.IsInterface)
				{
					continue;
				}
				foreach (MethodInfo method in type.GetMethods(
					BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
				{
					if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
					{
						continue;
					}
					try
					{
						_harmony.Patch(method,
							transpiler: new HarmonyMethod(
								typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerWeaponTimeReads))));
						patched++;
					}
					catch (Exception exception)
					{
						Logger.LogWarning("Could not patch ImprovedCameraMovement " +
							type.Name + "." + method.Name + ": " + exception.Message);
					}
				}
			}
			Logger.LogInfo("ImprovedCameraMovement compatibility: " + patched + " methods moved to the player clock.");
			return;
		}
	}

	private static Type FindTypeBySimpleName(Assembly assembly, string typeName)
	{
		try
		{
			foreach (Type type in assembly.GetTypes())
			{
				if (type.Name == typeName)
				{
					return type;
				}
			}
		}
		catch (ReflectionTypeLoadException exception)
		{
			foreach (Type type in exception.Types)
			{
				if (type != null && type.Name == typeName)
				{
					return type;
				}
			}
		}

		return null;
	}

	private int PatchPlayerStateMachineTypes(
		Type parentType,
		bool skipExternalTranspilers = true,
		bool useWeaponClock = false)
	{
		int patchedCount = 0;
		foreach (Type nestedType in parentType.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
		{
			MethodInfo moveNext = nestedType.GetMethod(
				"MoveNext",
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (moveNext == null || moveNext.IsAbstract || moveNext.GetMethodBody() == null)
			{
				continue;
			}

			PatchPlayerVelocityScope(moveNext);
			PatchPlayerRigidbodyCalls(moveNext);
			if (skipExternalTranspilers && GetExternalTranspilerOwner(moveNext) != null)
			{
				continue;
			}

			try
			{
				string transpilerName = useWeaponClock
					? nameof(Patches.ReplacePlayerArmamentTimeReads)
					: nameof(Patches.ReplacePlayerTimeReads);
				_harmony.Patch(moveNext,
					transpiler: new HarmonyMethod(
						typeof(Patches).GetMethod(transpilerName)));
				patchedCount++;
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not patch player coroutine " +
					nestedType.Name + ": " + exception.Message);
			}
		}

		return patchedCount;
	}

	private string GetExternalTranspilerOwner(MethodInfo method)
	{
		HarmonyLib.Patches patches = Harmony.GetPatchInfo(method);
		if (patches?.Transpilers == null)
		{
			return null;
		}

		foreach (Patch transpiler in patches.Transpilers)
		{
			if (transpiler.owner != PluginGuid)
			{
				return transpiler.owner;
			}
		}

		return null;
	}

}
