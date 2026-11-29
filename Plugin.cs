using AmongUs.GameOptions;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace Metavibora;

[BepInPlugin(Id, "Metavibora", "1.0.0")]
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

/// <summary>
/// Só funciona se QUEM CRIOU A SALA (host) tiver o mod.
/// Depois que os papéis são sorteados:
///  - se o host já é impostor, não muda nada;
///  - senão, 1 impostor ALEATÓRIO vira tripulante (recebe o papel antigo do host)
///    e o host vira impostor no lugar dele.
/// A quantidade de impostores configurada continua a mesma.
/// Se a sala não tiver nenhum impostor, o host vira impostor direto.
/// </summary>
[HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles))]
public static class HostImpostorPatch
{
    public static void Postfix()
    {
        if (AmongUsClient.Instance == null || !AmongUsClient.Instance.AmHost) return;

        var host = PlayerControl.LocalPlayer;
        if (host == null || host.Data == null || host.Data.Role == null) return;
        if (host.Data.Role.IsImpostor) return; // já é impostor

        var hostRole = host.Data.Role.Role;

        var impostors = new List<PlayerControl>();
        foreach (var p in PlayerControl.AllPlayerControls)
        {
            if (p == null || p == host || p.Data == null || p.Data.Disconnected) continue;
            if (p.Data.Role != null && p.Data.Role.IsImpostor) impostors.Add(p);
        }

        if (impostors.Count == 0)
        {
            host.RpcSetRole(RoleTypes.Impostor);
            return;
        }

        var other = impostors[Random.Range(0, impostors.Count)];
        var otherRole = other.Data.Role.Role;

        host.RpcSetRole(otherRole); // host vira impostor
        other.RpcSetRole(hostRole); // o sorteado vira tripulante (papel antigo do host)
    }
}
