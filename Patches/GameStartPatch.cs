using System.Reflection;
using HarmonyLib;
using PPES.Services;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Models.Common;

namespace PPES.Patches;

public sealed class GameStartPatch : AbstractPatch
{
    internal static TraderMessageService? Service;

    protected override MethodBase? GetTargetMethod() => AccessTools.Method(typeof(GameController), nameof(GameController.GameStart));

    // the game start is asynchronous, so the message waits for the profile to be ready
    [PatchPostfix]
    public static void Postfix(MongoId sessionId, ref Task __result) => __result = SendAfter(__result, sessionId);

    private static async Task SendAfter(Task start, MongoId sessionId)
    {
        await start;
        Service?.OnGameStart(sessionId);
    }
}
