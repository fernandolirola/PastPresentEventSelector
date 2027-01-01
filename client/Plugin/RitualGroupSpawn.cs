using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using EFT;
using EFT.Game.Spawning;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace PPES.Client;

public class RitualGroupPatch : ModulePatch
{
    internal static readonly RitualSpawnGate<BotCreationData> Gate = new();

    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BotBossSpawn), nameof(BotBossSpawn.SpawnBossAndFollowers));

    [PatchPrefix]
    public static bool Prefix(BotBossSpawn __instance, BotCreationData creationData, BossLocationSpawn wave, BotSpawnParams spawnParams,
        int followersCount, BotZone botZone, Il2CppSystem.Collections.Generic.List<ISpawnPoint> openedPositions, ref Il2CppSystem.Threading.Tasks.Task __result)
    {
        if (wave.BossType != WildSpawnType.sectactPriestEvent || wave.EscortType != WildSpawnType.sectactPriestEvent ||
            followersCount <= 0 || wave.GetEscors() != null || creationData is null || Gate.IsReleased(creationData.Pointer)) return true;
        __result = Gate.Run(creationData.Pointer, creationData, async () =>
        {
            // The native group method assigns this before creating escort profiles; preserve that order.
            spawnParams.ShallBeGroup = new ShallBeGroupParams(true, true, followersCount + 1);
            var profile = new GetProfileDataParams(EPlayerSide.Savage, wave.EscortType, wave.EscortDif, wave.Time, spawnParams);
            var data = await BotCreationData.Create(profile.Cast<IGetProfileData>(), __instance._botCreator, followersCount,
                __instance._spawner.Cast<ITokenGetter>()).AsManaged();
            if (data is null || data.SpawnStopped || data.Count != followersCount || data.Profiles.ToManagedList().Any(p => p is null))
            {
                data?.StopSpawn();
                throw new InvalidOperationException("Escort preparation did not return the complete ritual group");
            }
            Plugin.LogSource.LogInfo($"[RitualGroupFix] escorts ready={data.Count}; releasing leader");
            return data;
        }, () => creationData.SpawnStopped,
        () => __instance.SpawnBossAndFollowers(creationData, wave, spawnParams, followersCount, botZone, openedPositions).AsManaged(),
        ex => Plugin.LogSource.LogWarning($"[RitualGroupFix] escort preparation failed; using native spawning: {ex.Message}"),
        data => data.StopSpawn()).ToIl2Cpp();
        return false;
    }
}

public class RitualSupportsPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BotBossSpawn), nameof(BotBossSpawn.SpawnBossSupports));

    [PatchPrefix]
    public static bool Prefix(BotBossSpawn __instance, BotCreationData bossCreationData, BotZone zone,
        Il2CppSystem.Collections.Generic.List<ISpawnPoint> pointsToSpawn, bool forceSpawn, ref Il2CppSystem.Threading.Tasks.Task __result)
    {
        if (bossCreationData is null || !RitualGroupPatch.Gate.TryTake(bossCreationData.Pointer, out var prepared) || prepared is null) return true;
        __result = Il2CppSystem.Threading.Tasks.Task.CompletedTask;
        if (bossCreationData.SpawnStopped || prepared.SpawnStopped)
        {
            prepared.StopSpawn();
            return false;
        }
        // Keep the native activation callback, group assignment, spawn positions and cap/delay checks.
        __instance._spawner.TryToSpawnInZoneAndDelay(zone, prepared, false, true, pointsToSpawn, forceSpawn);
        Plugin.LogSource.LogInfo($"[RitualGroupFix] released prepared escorts={prepared.Count}");
        return false;
    }
}
