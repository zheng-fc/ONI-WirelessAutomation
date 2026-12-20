using System.Collections.Generic;
using TUNING;
using UnityEngine;

namespace PairedWirelessSignal
{
    public sealed class WirelessReceiverConfig : IBuildingConfig
    {
        public const string ID = "PairedWirelessReceiver";
        public static readonly HashedString OUTPUT_PORT_ID = new HashedString("PairedWirelessOutput");

        public override BuildingDef CreateBuildingDef()
        {
            BuildingDef def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 1,
                height: 1,
                anim: WirelessSignalAnimBuilder.GetResolvedReceiverAnimName(),
                hitpoints: 30,
                construction_time: 10f,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER0,
                construction_materials: MATERIALS.REFINED_METALS,
                melting_point: 1600f,
                build_location_rule: BuildLocationRule.Anywhere,
                decor: BUILDINGS.DECOR.NONE,
                noise: NOISE_POLLUTION.NONE);

            def.ObjectLayer = ObjectLayer.LogicGate;
            def.SceneLayer = Grid.SceneLayer.LogicGates;
            def.ViewMode = OverlayModes.Logic.ID;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.Floodable = false;
            def.Overheatable = false;
            def.Entombable = false;
            def.AlwaysOperational = true;
            def.PermittedRotations = PermittedRotations.Unrotatable;
            def.BaseTimeUntilRepair = -1f;

            def.LogicOutputPorts = new List<LogicPorts.Port>
            {
                LogicPorts.Port.OutputPort(
                    OUTPUT_PORT_ID,
                    new CellOffset(0, 0),
                    STRINGS.BUILDINGS.PREFABS.PAIREDWIRELESSRECEIVER.LOGIC_PORT,
                    STRINGS.BUILDINGS.PREFABS.PAIREDWIRELESSRECEIVER.LOGIC_PORT_ACTIVE,
                    STRINGS.BUILDINGS.PREFABS.PAIREDWIRELESSRECEIVER.LOGIC_PORT_INACTIVE,
                    show_wire_missing_icon: true,
                    display_custom_name: false)
            };

            GeneratedBuildings.RegisterWithOverlay(OverlayModes.Logic.HighlightItemIDs, ID);
            def.AddSearchTerms(global::STRINGS.SEARCH_TERMS.AUTOMATION);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            base.ConfigureBuildingTemplate(go, prefab_tag);
            go.AddOrGet<UserNameable>();

            KPrefabID prefabId = go.GetComponent<KPrefabID>();
            if (prefabId != null)
            {
                prefabId.AddTag(GameTags.NotRocketInteriorBuilding, false);
            }
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            WirelessSignalNode node = go.AddOrGet<WirelessSignalNode>();
            node.isSender = false;

            KPrefabID prefabId = go.GetComponent<KPrefabID>();
            if (prefabId != null)
            {
                prefabId.AddTag(GameTags.OverlayInFrontOfConduits, false);
            }
        }
    }
}
