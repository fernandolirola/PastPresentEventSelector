using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using EFT;
using EFT.HealthSystem;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Patching;

namespace PPES.Client;

/// <summary>
/// Client fixes for the event content. Each patch is a no-op unless the problem it fixes is present.
/// </summary>
[BepInPlugin(PpesIds.Guid, "zezinho-PastPresentEventSelector", PpesVersion.Value)]
[BepInDependency("com.sptushonka.core")]
[BepInDependency("com.acidphantasm.botplacementsystem", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("me.sol.sain", BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BasePlugin
{
    internal static ManualLogSource LogSource;

    public override void Load()
    {
        LogSource = Log;
        // the faction roles come first: everything after them looks roles up in the game's enum
        Try("Custom faction support", () =>
        {
            CustomFactions.AddRoles();
            CustomFactions.AddSettings();
            new CustomFactionGroupsPatch().Enable();
        });
        Try("Faction bot settings", () =>
        {
            new FactionBotSettingsPatch().Enable();
            // another plugin may have made the game load its bot settings already
            if (BotInternalSettingsController._isLoaded) FactionBotSettingsPatch.Postfix();
        });
        Try("Ritual group fix", () =>
        {
            new RitualGroupPatch().Enable();
            new RitualSupportsPatch().Enable();
        });
        Try("Faction wave headroom", () =>
        {
            if (!IL2CPPChainloader.Instance.Plugins.ContainsKey("com.acidphantasm.botplacementsystem")) return;
            new BotCapPatch().Enable();
            new BotCreatedPatch().Enable();
        });
        Try("Faction spawn point fix", () => new FactionSpawnPointsPatch().Enable());
        Try("Infected melee fix", () => new InfectedMeleePatch().Enable());
        Try("Boss misfire setting", () =>
        {
            new KollontayJamPatch().Enable();
            new VengefulJamPatch().Enable();
        });
    }

    // each fix is independent, so one that no longer matches the game must not block the others
    private void Try(string name, Action enable)
    {
        try { enable(); }
        catch (Exception ex) { Log.LogWarning($"{name} not applied: {ex.Message}"); }
    }
}

/// <summary>ABPS caps the bots on a map, and faction groups past the cap would never arrive, so the cap grows with them.</summary>
internal static class WaveHeadroom
{
    internal static int BaseCap;
    internal static int Extra;

    internal static bool IsFaction(BotOwner owner) => owner != null && PpesIds.IsFaction((int)owner.Profile.Info.Settings.Role);
}

public class BotCapPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BotsController), nameof(BotsController.SetSettings));

    [PatchPostfix, HarmonyPriority(Priority.Last), HarmonyAfter("com.acidphantasm.botplacementsystem")]
    public static void Postfix(BotsController __instance)
    {
        WaveHeadroom.BaseCap = __instance._maxCount;
        WaveHeadroom.Extra = 0;
    }
}

public class BotCreatedPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BotOwner), nameof(BotOwner.Create));

    [PatchPostfix, HarmonyPriority(Priority.Last)]
    public static void Postfix(Player player)
    {
        if (player == null || !player.IsAI || !PpesIds.IsFaction((int)player.Profile.Info.Settings.Role)) return;
        var controller = BotsController.FindBotControllerEditorOnly();
        if (controller is null || WaveHeadroom.BaseCap <= 0) return;

        var profiles = new HashSet<string>(StringComparer.Ordinal) { player.ProfileId };
        foreach (var owner in controller.Bots.BotOwners)
            if (WaveHeadroom.IsFaction(owner)) profiles.Add(owner.ProfileId);
        if (profiles.Count <= WaveHeadroom.Extra) return;
        WaveHeadroom.Extra = profiles.Count;
        controller._maxCount = WaveHeadroom.BaseCap + WaveHeadroom.Extra;
        controller.BotSpawner?.SetMaxBots(controller._maxCount);
        controller.ZonesLeaveController?.SetMaxBots(controller._maxCount);
        Plugin.LogSource.LogInfo($"Faction headroom {WaveHeadroom.Extra}; effective bot cap {controller._maxCount}");
    }
}

internal static class CustomFactions
{
    internal static bool GroupsAdded;

    /// <summary>The server names these roles in waves and bot profiles, so the game has to know them by name.</summary>
    public static void AddRoles() =>
        EnumInjector.InjectEnumValues<WildSpawnType>(PpesIds.Factions.ToDictionary(f => f.Role, f => (object)f.Id));

    public static void AddSettings()
    {
        var settings = WildSpawnTypeExtension._spawnTypeSettings
            ?? throw new InvalidOperationException("WildSpawnType settings are unavailable");
        var difficulties = BotInternalSettingsController.ExcludedDifficulties
            ?? throw new InvalidOperationException("Bot difficulty exclusions are unavailable");
        foreach (var custom in PpesIds.Factions)
        {
            var role = (WildSpawnType)custom.Id;
            if (!settings.ContainsKey(role))
                settings.Add(role, new WildSpawnTypeSettings(true, true, true, "ScavRole/" + custom.ScavRole)
                {
                    CountAsBossForStatistics = new Il2CppSystem.Nullable<bool>(false),
                });
            if (difficulties.ContainsKey(role)) continue;
            var excluded = new Il2CppSystem.Collections.Generic.List<BotDifficulty>();
            excluded.Add(BotDifficulty.easy);
            excluded.Add(BotDifficulty.hard);
            excluded.Add(BotDifficulty.impossible);
            difficulties.Add(role, excluded);
        }
    }
}

public class CustomFactionGroupsPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(WildSpawnTypeExtension), nameof(WildSpawnTypeExtension.Init));

    [PatchPostfix]
    public static void Postfix()
    {
        if (CustomFactions.GroupsAdded) return;
        foreach (var custom in PpesIds.Factions)
        {
            var group = new Il2CppSystem.Collections.Generic.List<WildSpawnType>();
            group.Add((WildSpawnType)custom.Id);
            WildSpawnTypeExtension.SubInitList(group);
        }
        CustomFactions.GroupsAdded = true;
    }
}

/// <summary>
/// The game builds settings for every role in its enum when a raid starts, and a role without loaded settings stops the
/// raid. Fika replaces this loader and goes through the .NET copy of the enum, which does not have the injected roles.
/// </summary>
public class FactionBotSettingsPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(BotInternalSettingsController), nameof(BotInternalSettingsController.LoadInternal));

    [PatchPostfix, HarmonyPriority(Priority.Last)]
    public static void Postfix()
    {
        foreach (var custom in PpesIds.Factions)
        {
            try { AddMissing(custom); }
            catch (Exception ex) { Plugin.LogSource.LogError($"Bot settings for {custom.Role} could not be added: {ex.Message}"); }
        }
    }

    private static void AddMissing(FactionRole custom)
    {
        var role = (WildSpawnType)custom.Id;
        BotSettingsComponents settings = null;
        foreach (var table in new[] { BotInternalSettingsController.AllSettingsPvp, BotInternalSettingsController.AllSettingsPve })
            foreach (var difficulty in Enum.GetValues<BotDifficulty>())
            {
                if (table.ContainsKey(difficulty, role)) continue;
                settings ??= Load(role, custom.Role);
                if (settings is null) return;
                table.Add(difficulty, role, settings);
            }
    }

    private static BotSettingsComponents Load(WildSpawnType role, string name)
    {
        var settings = BotInternalSettingsController.LoadByDifficulty(BotDifficulty.normal, role, false, false);
        if (settings is not null) return settings;
        // a server without PPES, or one where the faction failed to load, never spawns it, but the raid still needs an entry
        Plugin.LogSource.LogWarning($"The server sent no bot settings for {name}; using the PMC ones");
        return BotInternalSettingsController.LoadByDifficulty(BotDifficulty.normal, WildSpawnType.pmcBot, false, false);
    }
}

/// <summary>
/// The server lists every bot role as a faction enemy so they fight everyone, but the spawn system reuses that list
/// and rejects any spawn point with an "enemy" inside its 70-120 m sphere, holding faction waves until nearby Scavs
/// leave. Factions only keep clear of human players when picking a point, as they did before 1.7.0.
/// </summary>
public class FactionSpawnPointsPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(EFT.Game.Spawning.SpawnSystem), nameof(EFT.Game.Spawning.SpawnSystem.AllAlivePotentialEnemiesPlayers),
            [typeof(BotDifficulty), typeof(WildSpawnType), typeof(string)]);

    [PatchPostfix, HarmonyPriority(Priority.Last)]
    public static void Postfix(WildSpawnType role, ref Il2CppSystem.Collections.Generic.List<IPlayer> __result)
    {
        if (PpesIds.IsFaction((int)role)) __result = new Il2CppSystem.Collections.Generic.List<IPlayer>();
    }
}

/// <summary>
/// Kollontay and Vengeful Zryachiy jam the player's weapon through the game's misfire effect. The page sets how many
/// seconds it lasts; the server hands the values out at /ppes/mechanics and they are re-read every half minute.
/// </summary>
public class KollontayJamPatch : ModulePatch
{
    // Kollontay applies 5 s; other callers (map triggers) pass their own time and are left alone
    private const float Stock = 5f;
    private static bool _applying;

    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(ActiveHealthController), nameof(ActiveHealthController.AddMisfireEffect));

    [PatchPrefix]
    public static bool Prefix(ActiveHealthController __instance, Il2CppSystem.Nullable<float> workTime, bool reapply)
    {
        if (_applying || workTime is null || !workTime.HasValue || workTime.Value != Stock) return true;
        var seconds = ClientMechanics.Number("kollontayJam", Stock);
        if (seconds == Stock) return true;
        if (seconds <= 0f) return false;
        _applying = true;
        try { __instance.AddMisfireEffect(new Il2CppSystem.Nullable<float>(seconds), reapply); }
        finally { _applying = false; }
        return false;
    }

    /// <summary>Adds a jam of exactly this length, even when it happens to match Kollontay's.</summary>
    internal static void Jam(ActiveHealthController health, float seconds)
    {
        _applying = true;
        try { health.AddMisfireEffect(new Il2CppSystem.Nullable<float>(seconds)); }
        finally { _applying = false; }
    }
}

public class VengefulJamPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(ActiveHealthController), nameof(ActiveHealthController.DoEventEffect));

    [PatchPrefix]
    public static bool Prefix(ActiveHealthController __instance)
    {
        var seconds = ClientMechanics.Number("vengefulJam", -1f);
        if (seconds < 0f) return true;
        // keep the panic, replace the jam that never ends
        __instance.AddEffect<ActiveHealthController.PanicEffect>(EBodyPart.Head, new Il2CppSystem.Nullable<float>(0f));
        if (seconds > 0f) KollontayJamPatch.Jam(__instance, seconds);
        return false;
    }
}

/// <summary>
/// SAIN's RunToEnemyUpdate prefix (Solarint/SAIN#278, fix proposed in Solarint/SAIN#328) skips the game's melee run
/// for every bot, so infected chase players but never swing. This prefix runs after SAIN's and lets the game's code run
/// again for bots on the zombie animator. HarmonyX runs every prefix, and __runOriginal is the final say.
/// </summary>
public class InfectedMeleePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BotMeleeWeaponData), nameof(BotMeleeWeaponData.RunToEnemyUpdate));

    [PatchPrefix, HarmonyPriority(Priority.Last), HarmonyAfter("me.sol.sain")]
    public static void Prefix(BotMeleeWeaponData __instance, ref bool __runOriginal)
    {
        if (!__runOriginal && __instance._owner?.AIData?.UseZombieSimpleAnimator == true) __runOriginal = true;
    }
}
