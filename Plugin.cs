using AmongUs.GameOptions;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace Metavibora;

[BepInPlugin(Id, "Metavibora", "2.0.0")]
public class MetaviboraPlugin : BasePlugin
{
    public const string Id = "com.berg.metavibora";

    public Harmony Harmony { get; } = new(Id);

    public override void Load()
    {
        Harmony.PatchAll();
        Log.LogInfo("Metavibora carregado!");
    }
}

[HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles))]
public static class HostRolePatch
{
    public static void Postfix()
    {
        if (AmongUsClient.Instance == null || !AmongUsClient.Instance.AmHost) return;

        var host = PlayerControl.LocalPlayer;
        if (host == null || host.Data == null || host.Data.Role == null) return;

        if (!host.Data.Role.IsImpostor)
        {
            var hostRole = host.Data.Role.Role;

            var impostors = new List<PlayerControl>();
            foreach (var p in PlayerControl.AllPlayerControls)
            {
                if (p == null || p == host || p.Data == null || p.Data.Disconnected) continue;
                if (p.Data.Role != null && p.Data.Role.IsImpostor) impostors.Add(p);
            }

            if (impostors.Count > 0)
            {
                var other = impostors[Random.Range(0, impostors.Count)];
                other.RpcSetRole(hostRole);
            }
        }

        host.RpcSetRole(RoleTypes.Viper);
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.MurderPlayer))]
public static class HostKillShapeshiftPatch
{
    public static void Postfix(PlayerControl __instance, PlayerControl target)
    {
        if (AmongUsClient.Instance == null || !AmongUsClient.Instance.AmHost) return;
        if (__instance == null || target == null) return;
        if (__instance != PlayerControl.LocalPlayer) return;

        __instance.RpcShapeshift(target, true);
    }
}
