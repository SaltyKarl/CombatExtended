using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace CombatExtended.HarmonyCE.Compatibility;

// Rimsenal's modular equipment reconfiguration builds a brand new weapon via
// ThingMaker.MakeThing and destroys the old one. Carry over the CE magazine
// state so reconfiguring a gun does not silently empty or change its ammo.
[HarmonyPatch]
internal static class Harmony_RimsenalModularReconfigure
{
    private sealed class AmmoState
    {
        public ThingWithComps Original;
        public AmmoDef CurrentAmmo;
        public AmmoDef SelectedAmmo;
        public int MagCount;
    }

    private static bool Prepare() =>
        ModLister.GetActiveModWithIdentifier("rimsenal.core") != null
        && AccessTools.TypeByName("Rimsenal.Core.ModularWeaponUtility") != null;

    private static MethodBase TargetMethod() =>
        AccessTools.Method("Rimsenal.Core.ModularWeaponUtility:TryReplace");

    private static void Prefix(ThingWithComps original, ref AmmoState __state)
    {
        var ammo = original?.GetComp<CompAmmoUser>();
        if (ammo == null)
        {
            return;
        }

        __state = new AmmoState
        {
            Original = original,
            CurrentAmmo = ammo.CurrentAmmo,
            SelectedAmmo = ammo.SelectedAmmo,
            MagCount = ammo.CurMagCount
        };
    }

    private static void Postfix(Pawn pawn, bool __result, AmmoState __state)
    {
        if (!__result || __state == null)
        {
            return;
        }

        var replacement = pawn?.equipment?.Primary;
        if (replacement == null || replacement == __state.Original)
        {
            return;
        }

        var ammo = replacement.GetComp<CompAmmoUser>();
        if (ammo == null || !ammo.UseAmmo)
        {
            return;
        }

        var ammoSet = ammo.CurAmmoSet;
        if (ammoSet?.ammoTypes == null || ammoSet.ammoTypes.Count == 0)
        {
            return;
        }

        bool InSet(AmmoDef def) => def != null && ammoSet.ammoTypes.Any(type => type.ammo == def);

        var selected = InSet(__state.SelectedAmmo)
            ? __state.SelectedAmmo
            : (InSet(__state.CurrentAmmo) ? __state.CurrentAmmo : ammo.SelectedAmmo);
        var current = InSet(__state.CurrentAmmo) ? __state.CurrentAmmo : selected;

        if (selected != null)
        {
            ammo.SelectedAmmo = selected;
        }
        if (current != null)
        {
            ammo.CurrentAmmo = current;
        }
        ammo.CurMagCount = Mathf.Clamp(__state.MagCount, 0, ammo.MagSize);
    }
}
