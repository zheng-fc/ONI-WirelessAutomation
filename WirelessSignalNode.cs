using System;
using KSerialization;
using UnityEngine;

namespace PairedWirelessSignal
{
    /// <summary>
    /// 无线信号发送端 / 接收端统一核心组件：
    /// - 持久化 nodeGuid / pairedGuid / serialNumber；
    /// - 发送端监听 GameHashes.LogicEvent，零延迟转发标准 1-bit（绿色 1 / 红色 0）信号给唯一配对接收端；
    /// - 接收端在未配对、解绑或对端拆除时立即输出红色信号（0）；
    /// - 原生支持自动编号 + UserNameable 自由改名、自定义 StatusItem、动画状态反馈及跨星体/火箭镜头跳转。
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class WirelessSignalNode : KMonoBehaviour
    {
        public bool isSender;

        [Serialize]
        private string nodeGuid;

        [Serialize]
        private string pairedGuid;

        [Serialize]
        private int serialNumber;

        [MyCmpReq]
        private LogicPorts logicPorts = null;

        [MyCmpGet]
        private KSelectable selectable = null;

        [MyCmpGet]
        private UserNameable userNameable = null;

        [MyCmpGet]
        private KBatchedAnimController animController = null;

        private WirelessSignalNode pairedNode;
        private bool currentSignalActive;
        private bool animInitialized;
        private bool lastAnimActive;
        private Guid statusItemGuid;

        private static StatusItem unpairedStatusItem;
        private static StatusItem pairedStatusItem;

        private static readonly Action<object, object> OnLogicValueChangedDelegate =
            (data, context) => ((WirelessSignalNode)context).OnLogicValueChanged(data);

        private static readonly Action<object, object> OnNameChangedDelegate =
            (data, context) => ((WirelessSignalNode)context).OnNameChanged(data);

        public string NodeGuid => nodeGuid;
        public string PairedGuid => pairedGuid;
        public int SerialNumber => serialNumber;
        public WirelessSignalNode PairedNode => pairedNode;
        public bool IsPaired => pairedNode != null && !pairedNode.IsNullOrDestroyed();
        public bool IsSignalActive => currentSignalActive;

        protected override void OnSpawn()
        {
            base.OnSpawn();

            EnsureStatusItems();

            if (string.IsNullOrEmpty(nodeGuid))
            {
                nodeGuid = Guid.NewGuid().ToString("N");
            }

            InitializeDefaultNameIfNeeded();

            if (isSender)
            {
                Subscribe((int)GameHashes.LogicEvent, OnLogicValueChangedDelegate, this);
            }

            Subscribe((int)GameHashes.NameChanged, OnNameChangedDelegate, this);

            WirelessSignalRegistry.Register(this);

            if (isSender)
            {
                SyncSenderInputAndForward();
            }
            else
            {
                if (IsPaired)
                {
                    ApplyReceiverSignal(pairedNode.IsSignalActive);
                }
                else
                {
                    ApplyReceiverSignal(false);
                }
            }

            RefreshPresentation();

            // 若读档时对端尚未 OnSpawn 或已不存在，下一模拟帧执行一次孤立断链校验
            if (!string.IsNullOrEmpty(pairedGuid) && !IsPaired && GameScheduler.Instance != null)
            {
                GameScheduler.Instance.ScheduleNextGameTick("PairedWirelessSignal.ValidateOrphan", _ =>
                {
                    WirelessSignalRegistry.ValidateOrphanLink(this);
                });
            }
        }

        protected override void OnCleanUp()
        {
            WirelessSignalRegistry.Unregister(this);
            base.OnCleanUp();
        }

        private void InitializeDefaultNameIfNeeded()
        {
            if (serialNumber <= 0)
            {
                serialNumber = WirelessSignalRegistry.AllocateSerial(isSender);
            }
            else
            {
                WirelessSignalRegistry.ObserveExistingSerial(isSender, serialNumber);
            }

            if (userNameable == null)
            {
                return;
            }

            string genericBuildingName = isSender
                ? StripLinks(STRINGS.BUILDINGS.PREFABS.PAIREDWIRELESSSENDER.NAME.text)
                : StripLinks(STRINGS.BUILDINGS.PREFABS.PAIREDWIRELESSRECEIVER.NAME.text);

            bool shouldAssignDefault = string.IsNullOrEmpty(userNameable.savedName)
                || string.Equals(userNameable.savedName, genericBuildingName, StringComparison.Ordinal)
                || string.Equals(userNameable.savedName, gameObject.GetProperName(), StringComparison.Ordinal);

            if (shouldAssignDefault)
            {
                string format = isSender
                    ? STRINGS.BUILDINGS.PREFABS.PAIREDWIRELESSSENDER.DEFAULT_NAME_FORMAT.text
                    : STRINGS.BUILDINGS.PREFABS.PAIREDWIRELESSRECEIVER.DEFAULT_NAME_FORMAT.text;

                userNameable.SetName(string.Format(format, serialNumber));
            }
        }

        private static string StripLinks(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            return global::STRINGS.UI.StripLinkFormatting(raw);
        }

        private void OnLogicValueChanged(object data)
        {
            if (!isSender)
            {
                return;
            }

            if (data is LogicValueChanged evt && evt.portID != WirelessSenderConfig.INPUT_PORT_ID)
            {
                return;
            }

            SyncSenderInputAndForward();
        }

        private void OnNameChanged(object _)
        {
            RefreshPresentation();
            if (IsPaired)
            {
                pairedNode.RefreshPresentation();
            }

            WirelessSignalRegistry.NotifyChanged();
        }

        public void SyncSenderInputAndForward()
        {
            if (!isSender || logicPorts == null)
            {
                return;
            }

            int rawValue = logicPorts.GetInputValue(WirelessSenderConfig.INPUT_PORT_ID);
            bool active = LogicCircuitNetwork.IsBitActive(0, rawValue);
            bool changed = currentSignalActive != active;
            currentSignalActive = active;

            if (IsPaired)
            {
                pairedNode.ApplyReceiverSignal(active);
            }

            RefreshPresentation();
            if (changed)
            {
                WirelessSignalRegistry.NotifyChanged();
            }
        }

        public void PushCurrentSignalToPartner()
        {
            if (!isSender)
            {
                return;
            }

            if (logicPorts != null)
            {
                int rawValue = logicPorts.GetInputValue(WirelessSenderConfig.INPUT_PORT_ID);
                currentSignalActive = LogicCircuitNetwork.IsBitActive(0, rawValue);
            }

            if (IsPaired)
            {
                pairedNode.ApplyReceiverSignal(currentSignalActive);
            }

            RefreshPresentation();
        }

        public void ApplyReceiverSignal(bool active)
        {
            if (isSender)
            {
                return;
            }

            bool effectiveActive = IsPaired && active;
            currentSignalActive = effectiveActive;

            if (logicPorts != null)
            {
                logicPorts.SendSignal(WirelessReceiverConfig.OUTPUT_PORT_ID, effectiveActive ? 1 : 0);
            }

            RefreshPresentation();
        }

        internal void BindPartnerInternal(WirelessSignalNode partner)
        {
            pairedNode = partner;
            pairedGuid = partner != null ? partner.NodeGuid : string.Empty;
        }

        internal void ClearPartnerInternal(bool clearSavedGuid)
        {
            pairedNode = null;
            if (clearSavedGuid)
            {
                pairedGuid = string.Empty;
            }
        }

        internal void OnPartnerUnpairedOrDestroyed()
        {
            if (!isSender)
            {
                ApplyReceiverSignal(false);
            }

            RefreshPresentation();
        }

        public string GetDisplayName()
        {
            if (userNameable != null && !string.IsNullOrEmpty(userNameable.savedName))
            {
                return userNameable.savedName;
            }

            if (selectable != null && !string.IsNullOrEmpty(selectable.GetName()))
            {
                return selectable.GetName();
            }

            return gameObject.GetProperName();
        }

        public string GetWorldDisplayName()
        {
            WorldContainer world = this.GetMyWorld();
            if (world == null)
            {
                return string.Empty;
            }

            if (world.IsModuleInterior)
            {
                string interiorName = world.GetProperName();
                if (!string.IsNullOrEmpty(interiorName))
                {
                    return interiorName;
                }

                return STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.WORLD_ROCKET.text;
            }

            return world.GetProperName() ?? string.Empty;
        }

        /// <summary>
        /// 镜头跳转至当前已配对的对端节点（支持同星体直接聚焦与跨星体/火箭内舱安全切屏，自带返回原镜头按钮）。
        /// </summary>
        public void FocusCameraOnPartner()
        {
            if (!IsPaired)
            {
                return;
            }

            WirelessSignalNode target = pairedNode;
            if (target == null || target.IsNullOrDestroyed())
            {
                return;
            }

            int targetWorldId = target.GetMyWorldId();
            int activeWorldId = ClusterManager.Instance != null ? ClusterManager.Instance.activeWorldId : targetWorldId;

            if (targetWorldId == activeWorldId || ClusterManager.Instance == null || ClusterManager.Instance.GetWorld(targetWorldId) == null)
            {
                GameUtil.FocusCamera(target.transform, select: true, show_back_button: true);
            }
            else
            {
                Vector3 targetPos = target.transform.GetPosition();
                GameUtil.FocusCameraOnWorld(
                    targetWorldId,
                    targetPos,
                    forceOrthgraphicSize: -1f,
                    callback: () =>
                    {
                        if (target != null && !target.IsNullOrDestroyed() && SelectTool.Instance != null)
                        {
                            KSelectable targetSelectable = target.GetComponent<KSelectable>();
                            if (targetSelectable != null)
                            {
                                SelectTool.Instance.Select(targetSelectable, true);
                            }
                        }
                    },
                    show_back_button: true);
            }
        }

        public void RefreshPresentation()
        {
            UpdateStatusItem();
            UpdateAnimation();
        }

        private void UpdateStatusItem()
        {
            if (selectable == null)
            {
                return;
            }

            EnsureStatusItems();

            StatusItem desired = IsPaired ? pairedStatusItem : unpairedStatusItem;
            if (statusItemGuid == Guid.Empty)
            {
                statusItemGuid = selectable.AddStatusItem(desired, this);
            }
            else
            {
                statusItemGuid = selectable.ReplaceStatusItem(statusItemGuid, desired, this);
            }
        }

        private void UpdateAnimation()
        {
            if (animController == null)
            {
                return;
            }

            bool activeVisual = IsPaired && currentSignalActive;
            if (animInitialized && activeVisual == lastAnimActive)
            {
                return;
            }

            animInitialized = true;
            lastAnimActive = activeVisual;

            if (activeVisual)
            {
                if (animController.HasAnimation("on_pre") && animController.HasAnimation("on"))
                {
                    animController.Play("on_pre", KAnim.PlayMode.Once);
                    animController.Queue("on", KAnim.PlayMode.Loop);
                }
                else if (animController.HasAnimation("on"))
                {
                    animController.Play("on", KAnim.PlayMode.Loop);
                }
            }
            else
            {
                if (animController.HasAnimation("on_pst") && animController.HasAnimation("off"))
                {
                    animController.Play("on_pst", KAnim.PlayMode.Once);
                    animController.Queue("off", KAnim.PlayMode.Loop);
                }
                else if (animController.HasAnimation("off"))
                {
                    animController.Play("off", KAnim.PlayMode.Loop);
                }
            }
        }

        private static void EnsureStatusItems()
        {
            if (unpairedStatusItem == null)
            {
                unpairedStatusItem = new StatusItem(
                    id: "PairedWirelessUnpaired",
                    name: STRINGS.BUILDING.STATUSITEMS.PAIREDWIRELESS_UNPAIRED.NAME.text,
                    tooltip: STRINGS.BUILDING.STATUSITEMS.PAIREDWIRELESS_UNPAIRED.TOOLTIP.text,
                    icon: string.Empty,
                    icon_type: StatusItem.IconType.Info,
                    notification_type: NotificationType.Neutral,
                    allow_multiples: false,
                    render_overlay: OverlayModes.Logic.ID,
                    status_overlays: StatusItem.ALL_OVERLAYS,
                    showWorldIcon: false,
                    resolve_string_callback: (_, __) => STRINGS.BUILDING.STATUSITEMS.PAIREDWIRELESS_UNPAIRED.NAME.text);

                unpairedStatusItem.resolveTooltipCallback = (_, __) =>
                    STRINGS.BUILDING.STATUSITEMS.PAIREDWIRELESS_UNPAIRED.TOOLTIP.text;
                unpairedStatusItem.resolveStringCallback_shouldStillCallIfDataIsNull = true;
                unpairedStatusItem.resolveTooltipCallback_shouldStillCallIfDataIsNull = true;
            }

            if (pairedStatusItem == null)
            {
                pairedStatusItem = new StatusItem(
                    id: "PairedWirelessPaired",
                    name: STRINGS.BUILDING.STATUSITEMS.PAIREDWIRELESS_PAIRED.NAME.text,
                    tooltip: STRINGS.BUILDING.STATUSITEMS.PAIREDWIRELESS_PAIRED.TOOLTIP.text,
                    icon: string.Empty,
                    icon_type: StatusItem.IconType.Info,
                    notification_type: NotificationType.Neutral,
                    allow_multiples: false,
                    render_overlay: OverlayModes.Logic.ID,
                    status_overlays: StatusItem.ALL_OVERLAYS,
                    showWorldIcon: false,
                    resolve_string_callback: ResolvePairedStatusName);

                pairedStatusItem.resolveTooltipCallback = ResolvePairedStatusTooltip;
                pairedStatusItem.resolveStringCallback_shouldStillCallIfDataIsNull = true;
                pairedStatusItem.resolveTooltipCallback_shouldStillCallIfDataIsNull = true;
            }
        }

        private static string ResolvePairedStatusName(string _, object data)
        {
            WirelessSignalNode node = data as WirelessSignalNode;
            if (node == null || !node.IsPaired)
            {
                return STRINGS.BUILDING.STATUSITEMS.PAIREDWIRELESS_UNPAIRED.NAME.text;
            }

            string signalText = node.IsSignalActive
                ? STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.SIGNAL_GREEN.text
                : STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.SIGNAL_RED.text;

            return STRINGS.BUILDING.STATUSITEMS.PAIREDWIRELESS_PAIRED.NAME.text
                .Replace("{Target}", node.PairedNode.GetDisplayName())
                .Replace("{Signal}", signalText);
        }

        private static string ResolvePairedStatusTooltip(string _, object data)
        {
            WirelessSignalNode node = data as WirelessSignalNode;
            if (node == null || !node.IsPaired)
            {
                return STRINGS.BUILDING.STATUSITEMS.PAIREDWIRELESS_UNPAIRED.TOOLTIP.text;
            }

            string signalText = node.IsSignalActive
                ? STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.SIGNAL_GREEN.text
                : STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.SIGNAL_RED.text;

            string worldName = node.PairedNode.GetWorldDisplayName();
            if (string.IsNullOrEmpty(worldName))
            {
                worldName = "-";
            }

            return STRINGS.BUILDING.STATUSITEMS.PAIREDWIRELESS_PAIRED.TOOLTIP.text
                .Replace("{Target}", node.PairedNode.GetDisplayName())
                .Replace("{World}", worldName)
                .Replace("{Signal}", signalText);
        }
    }
}
