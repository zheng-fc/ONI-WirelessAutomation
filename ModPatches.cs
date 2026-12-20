using System.Collections.Generic;
using HarmonyLib;
using KMod;

namespace PairedWirelessSignal
{
    public sealed class Mod : UserMod2
    {
        public static string ModDir { get; private set; }

        public override void OnLoad(Harmony harmony)
        {
            ModDir = path;
            base.OnLoad(harmony);
            STRINGS.RegisterAndLoadTranslations(ModDir);
        }
    }

    [HarmonyPatch(typeof(Localization), nameof(Localization.Initialize))]
    internal static class Patch_Localization_Initialize
    {
        private static void Postfix()
        {
            STRINGS.RegisterAndLoadTranslations(Mod.ModDir);
        }
    }

    /// <summary>
    /// 在动画表加载完毕后注册琥珀黑金（发送端）与天青黑金（接收端）专属 1x1 KAnim。
    /// </summary>
    [HarmonyPatch(typeof(KAnimGroupFile), nameof(KAnimGroupFile.MapNamesToAnimFiles))]
    internal static class Patch_KAnimGroupFile_MapNamesToAnimFiles
    {
        private static void Postfix(Dictionary<HashedString, KAnimFile> animTable)
        {
            WirelessSignalAnimBuilder.RegisterCustomKAnims(animTable);
        }
    }

    /// <summary>
    /// 注册双端建筑到「自动化」建造栏（兼容本体与全 DLC）。
    /// </summary>
    [HarmonyPatch(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings))]
    internal static class Patch_GeneratedBuildings_LoadGeneratedBuildings
    {
        private static void Prefix()
        {
            STRINGS.RegisterAndLoadTranslations(Mod.ModDir);

            string anchorId = HasBuildingInPlanCategory("Automation", LogicInterasteroidReceiverConfig.ID)
                ? LogicInterasteroidReceiverConfig.ID
                : LogicSwitchConfig.ID;

            string subcat = FindPlanSubcategory("Automation", anchorId, "switches");

            ModUtil.AddBuildingToPlanScreen(
                "Automation",
                WirelessSenderConfig.ID,
                subcat,
                anchorId,
                ModUtil.BuildingOrdering.After);

            ModUtil.AddBuildingToPlanScreen(
                "Automation",
                WirelessReceiverConfig.ID,
                subcat,
                WirelessSenderConfig.ID,
                ModUtil.BuildingOrdering.After);
        }

        private static bool HasBuildingInPlanCategory(HashedString category, string buildingId)
        {
            if (TUNING.BUILDINGS.PLANORDER == null)
            {
                return false;
            }

            for (int i = 0; i < TUNING.BUILDINGS.PLANORDER.Count; i++)
            {
                PlanScreen.PlanInfo planInfo = TUNING.BUILDINGS.PLANORDER[i];
                if (planInfo.category != category || planInfo.buildingAndSubcategoryData == null)
                {
                    continue;
                }

                for (int j = 0; j < planInfo.buildingAndSubcategoryData.Count; j++)
                {
                    if (planInfo.buildingAndSubcategoryData[j].Key == buildingId)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static string FindPlanSubcategory(HashedString category, string buildingId, string fallback)
        {
            if (TUNING.BUILDINGS.PLANORDER != null)
            {
                for (int i = 0; i < TUNING.BUILDINGS.PLANORDER.Count; i++)
                {
                    PlanScreen.PlanInfo planInfo = TUNING.BUILDINGS.PLANORDER[i];
                    if (planInfo.category != category || planInfo.buildingAndSubcategoryData == null)
                    {
                        continue;
                    }

                    for (int j = 0; j < planInfo.buildingAndSubcategoryData.Count; j++)
                    {
                        if (planInfo.buildingAndSubcategoryData[j].Key == buildingId)
                        {
                            return planInfo.buildingAndSubcategoryData[j].Value;
                        }
                    }
                }
            }

            return fallback;
        }
    }

    /// <summary>
    /// 将两栋建筑挂载到「自动化电路（LogicCircuits）」科技节点（本体与 DLC 通用）。
    /// </summary>
    [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
    internal static class Patch_Db_Initialize
    {
        private static void Postfix()
        {
            Tech tech = Db.Get().Techs.TryGet("LogicCircuits") ?? Db.Get().Techs.Get("LogicCircuits");
            if (tech == null)
            {
                return;
            }

            if (!tech.unlockedItemIDs.Contains(WirelessSenderConfig.ID))
            {
                tech.unlockedItemIDs.Add(WirelessSenderConfig.ID);
            }

            if (!tech.unlockedItemIDs.Contains(WirelessReceiverConfig.ID))
            {
                tech.unlockedItemIDs.Add(WirelessReceiverConfig.ID);
            }
        }
    }

    /// <summary>
    /// 注册原生风格「一对一无线配对」侧边栏到 DetailsScreen。
    /// </summary>
    [HarmonyPatch(typeof(DetailsScreen), "OnPrefabInit")]
    internal static class Patch_DetailsScreen_OnPrefabInit
    {
        private static void Postfix(DetailsScreen __instance, List<DetailsScreen.SideScreenRef> ___sideScreens)
        {
            PairedWirelessSideScreen.RegisterWithDetailsScreen(__instance, ___sideScreens);
        }
    }

    /// <summary>
    /// 双重兜底禁止在火箭舱室内放置无线发送端/接收端（防止通过复制快捷键 B 或蓝图绕过建造栏限制）。
    /// </summary>
    [HarmonyPatch(
        typeof(BuildingDef),
        nameof(BuildingDef.IsValidPlaceLocation),
        new[]
        {
            typeof(UnityEngine.GameObject),
            typeof(int),
            typeof(Orientation),
            typeof(bool),
            typeof(string),
            typeof(bool)
        },
        new[]
        {
            ArgumentType.Normal,
            ArgumentType.Normal,
            ArgumentType.Normal,
            ArgumentType.Normal,
            ArgumentType.Out,
            ArgumentType.Normal
        })]
    internal static class Patch_BuildingDef_IsValidPlaceLocation
    {
        private static void Postfix(
            BuildingDef __instance,
            int cell,
            ref string fail_reason,
            ref bool __result)
        {
            if (!__result || __instance == null)
            {
                return;
            }

            if (__instance.PrefabID != WirelessSenderConfig.ID && __instance.PrefabID != WirelessReceiverConfig.ID)
            {
                return;
            }

            if (!Grid.IsValidCell(cell))
            {
                return;
            }

            byte worldIdx = Grid.WorldIdx[cell];
            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.GetWorld(worldIdx) : null;
            if (worldIdx == ClusterManager.INVALID_WORLD_IDX || world == null || world.IsModuleInterior)
            {
                __result = false;
                fail_reason = STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.CANNOT_BUILD_IN_ROCKET.text;
            }
        }
    }

    /// <summary>
    /// 场景退出/读新档时彻底清空全局配对注册表，避免跨存档残留引用。
    /// </summary>
    [HarmonyPatch(typeof(Game), "OnDestroy")]
    internal static class Patch_Game_OnDestroy
    {
        private static void Postfix()
        {
            WirelessSignalRegistry.ClearAll();
        }
    }
}
