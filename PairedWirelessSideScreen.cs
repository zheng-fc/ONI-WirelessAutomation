using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace PairedWirelessSignal
{
    /// <summary>
    /// 克隆原版 LogicBroadcastChannelSideScreen 构建的原生风格「一对一无线配对」侧边栏：
    /// - 顶部状态栏显示当前配对对象与绿/红信号状态，已配对时显示原生 KButton「定位对方」与「解除配对」；
    /// - 下方列表按「当前已配对 → 空闲可配对 → 已被其他节点占用（锁定灰显）」排序；
    /// - 所有克隆 LocText 在 SetText 前强制清空 key，彻底避免原版 LocString 键覆写译文。
    /// </summary>
    public sealed class PairedWirelessSideScreen : SideScreenContent
    {
        [SerializeField]
        private GameObject rowPrefab;

        [SerializeField]
        private GameObject listContainer;

        [SerializeField]
        private LocText headerLabel;

        [SerializeField]
        private GameObject noChannelRow;

        [SerializeField]
        private LocText statusSummaryLabel;

        [SerializeField]
        private GameObject actionBarContainer;

        [SerializeField]
        private KButton locateButton;

        [SerializeField]
        private LocText locateButtonLabel;

        [SerializeField]
        private KButton unpairButton;

        [SerializeField]
        private LocText unpairButtonLabel;

        private readonly List<GameObject> spawnedRows = new List<GameObject>();
        private WirelessSignalNode targetNode;
        private bool subscribedToRegistry;

        private static readonly FieldInfo FieldRowPrefab =
            AccessTools.Field(typeof(LogicBroadcastChannelSideScreen), "rowPrefab");
        private static readonly FieldInfo FieldListContainer =
            AccessTools.Field(typeof(LogicBroadcastChannelSideScreen), "listContainer");
        private static readonly FieldInfo FieldHeaderLabel =
            AccessTools.Field(typeof(LogicBroadcastChannelSideScreen), "headerLabel");
        private static readonly FieldInfo FieldNoChannelRow =
            AccessTools.Field(typeof(LogicBroadcastChannelSideScreen), "noChannelRow");

        public static void RegisterWithDetailsScreen(
            DetailsScreen detailsScreen,
            List<DetailsScreen.SideScreenRef> sideScreens)
        {
            if (detailsScreen == null || sideScreens == null)
            {
                return;
            }

            for (int i = 0; i < sideScreens.Count; i++)
            {
                if (sideScreens[i]?.screenPrefab is PairedWirelessSideScreen)
                {
                    return;
                }
            }

            LogicBroadcastChannelSideScreen template = null;
            for (int i = 0; i < sideScreens.Count; i++)
            {
                if (sideScreens[i]?.screenPrefab is LogicBroadcastChannelSideScreen candidate)
                {
                    template = candidate;
                    break;
                }
            }

            if (template == null)
            {
                Debug.LogWarning("[PairedWirelessSignal] Could not find LogicBroadcastChannelSideScreen prefab in DetailsScreen.sideScreens.");
                return;
            }

            KButton buttonTemplate = FindVanillaButtonTemplate(sideScreens);

            GameObject clone = UnityEngine.Object.Instantiate(template.gameObject, detailsScreen.transform, false);
            clone.name = "PairedWirelessSideScreenPrefab";
            clone.SetActive(false);

            LogicBroadcastChannelSideScreen origScreen = clone.GetComponent<LogicBroadcastChannelSideScreen>();
            GameObject clonedRowPrefab = FieldRowPrefab?.GetValue(origScreen) as GameObject;
            GameObject clonedListContainer = FieldListContainer?.GetValue(origScreen) as GameObject;
            LocText clonedHeaderLabel = FieldHeaderLabel?.GetValue(origScreen) as LocText;
            GameObject clonedNoChannelRow = FieldNoChannelRow?.GetValue(origScreen) as GameObject;
            GameObject clonedContentContainer = origScreen != null ? origScreen.ContentContainer : clone;

            if (origScreen != null)
            {
                UnityEngine.Object.DestroyImmediate(origScreen);
            }

            PairedWirelessSideScreen customScreen = clone.AddComponent<PairedWirelessSideScreen>();
            customScreen.ContentContainer = clonedContentContainer;
            customScreen.rowPrefab = clonedRowPrefab;
            customScreen.listContainer = clonedListContainer;
            customScreen.headerLabel = clonedHeaderLabel;
            customScreen.noChannelRow = clonedNoChannelRow;

            ClearAllLocKeys(clonedHeaderLabel);
            ClearAllLocKeysInHierarchy(clonedNoChannelRow);
            ClearAllLocKeysInHierarchy(clonedRowPrefab);

            customScreen.BuildTopActionBarOnPrefab(buttonTemplate);

            DetailsScreen.SideScreenRef screenRef = new DetailsScreen.SideScreenRef
            {
                name = "PairedWirelessSideScreen",
                screenPrefab = customScreen,
                offset = Vector2.zero,
                tab = DetailsScreen.SidescreenTabTypes.Config
            };

            sideScreens.Add(screenRef);
            Debug.Log("[PairedWirelessSignal] Registered PairedWirelessSideScreen with DetailsScreen.");
        }

        private static KButton FindVanillaButtonTemplate(List<DetailsScreen.SideScreenRef> sideScreens)
        {
            string[] candidateTypesAndFields =
            {
                "TimerSideScreen:resetButton",
                "CounterSideScreen:resetButton",
                "SelfDestructButtonSideScreen:button",
                "TelepadSideScreen:viewImmigrantsBtn"
            };

            for (int c = 0; c < candidateTypesAndFields.Length; c++)
            {
                string[] parts = candidateTypesAndFields[c].Split(':');
                string typeName = parts[0];
                string fieldName = parts[1];

                for (int i = 0; i < sideScreens.Count; i++)
                {
                    SideScreenContent prefab = sideScreens[i]?.screenPrefab;
                    if (prefab == null || prefab.GetType().Name != typeName)
                    {
                        continue;
                    }

                    FieldInfo fi = AccessTools.Field(prefab.GetType(), fieldName);
                    if (fi?.GetValue(prefab) is KButton btn && btn != null)
                    {
                        return btn;
                    }
                }
            }

            return null;
        }

        private void BuildTopActionBarOnPrefab(KButton buttonTemplate)
        {
            Transform parentTransform = headerLabel != null && headerLabel.transform.parent != null
                ? headerLabel.transform.parent
                : (ContentContainer != null ? ContentContainer.transform : transform);

            int insertIndex = headerLabel != null ? headerLabel.transform.GetSiblingIndex() + 1 : 0;

            // 1. 当前配对状态文字行（克隆 headerLabel 继承 Klei 原生字体与排版样式）
            if (headerLabel != null)
            {
                GameObject statusGo = UnityEngine.Object.Instantiate(headerLabel.gameObject, parentTransform, false);
                statusGo.name = "PairedWirelessStatusSummary";
                statusGo.transform.SetSiblingIndex(insertIndex++);
                statusSummaryLabel = statusGo.GetComponent<LocText>();
                ClearAllLocKeys(statusSummaryLabel);
                if (statusSummaryLabel != null)
                {
                    statusSummaryLabel.SetText(string.Empty);
                }
            }

            // 2. 操作按钮容器（「定位对方」 + 「解除配对」）
            GameObject barGo = new GameObject(
                "PairedWirelessActionBar",
                typeof(RectTransform),
                typeof(HorizontalLayoutGroup),
                typeof(LayoutElement));
            barGo.transform.SetParent(parentTransform, false);
            barGo.transform.SetSiblingIndex(insertIndex);

            HorizontalLayoutGroup hlg = barGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.padding = new RectOffset(8, 8, 2, 6);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            LayoutElement barLayout = barGo.GetComponent<LayoutElement>();
            barLayout.minHeight = 34f;
            barLayout.preferredHeight = 34f;
            barLayout.flexibleWidth = 1f;

            actionBarContainer = barGo;

            if (buttonTemplate != null)
            {
                locateButton = CloneActionButton(buttonTemplate, barGo.transform, "LocatePartnerButton", out locateButtonLabel);
                unpairButton = CloneActionButton(buttonTemplate, barGo.transform, "UnpairButton", out unpairButtonLabel);
            }
        }

        private static KButton CloneActionButton(
            KButton template,
            Transform parent,
            string objectName,
            out LocText label)
        {
            GameObject btnGo = UnityEngine.Object.Instantiate(template.gameObject, parent, false);
            btnGo.name = objectName;
            btnGo.SetActive(true);

            LayoutElement le = btnGo.GetComponent<LayoutElement>() ?? btnGo.AddComponent<LayoutElement>();
            le.minHeight = 30f;
            le.preferredHeight = 30f;
            le.minWidth = 80f;
            le.flexibleWidth = 1f;

            ToolTip tt = btnGo.GetComponent<ToolTip>();
            if (tt != null)
            {
                tt.ClearMultiStringTooltip();
            }

            KButton btn = btnGo.GetComponent<KButton>();
            if (btn != null)
            {
                btn.ClearOnClick();
            }

            ClearAllLocKeysInHierarchy(btnGo);
            label = btnGo.GetComponentInChildren<LocText>(true);
            if (label != null)
            {
                label.key = string.Empty;
                label.SetText(string.Empty);
            }

            return btn;
        }

        public override bool IsValidForTarget(GameObject target)
        {
            return target != null && target.GetComponent<WirelessSignalNode>() != null;
        }

        public override string GetTitle()
        {
            return STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.TITLE.text;
        }

        public override int GetSideScreenSortOrder()
        {
            return 50;
        }

        public override void SetTarget(GameObject target)
        {
            base.SetTarget(target);
            targetNode = target != null ? target.GetComponent<WirelessSignalNode>() : null;

            BindActionButtons();
            SubscribeRegistry();
            RebuildAndRefresh();
        }

        public override void ClearTarget()
        {
            UnsubscribeRegistry();
            targetNode = null;
            ClearRows();
            base.ClearTarget();
        }

        protected override void OnDisable()
        {
            UnsubscribeRegistry();
            base.OnDisable();
        }

        protected override void OnCleanUp()
        {
            UnsubscribeRegistry();
            ClearRows();
            base.OnCleanUp();
        }

        private void SubscribeRegistry()
        {
            if (!subscribedToRegistry)
            {
                WirelessSignalRegistry.OnChanged += OnRegistryChanged;
                subscribedToRegistry = true;
            }
        }

        private void UnsubscribeRegistry()
        {
            if (subscribedToRegistry)
            {
                WirelessSignalRegistry.OnChanged -= OnRegistryChanged;
                subscribedToRegistry = false;
            }
        }

        private void OnRegistryChanged()
        {
            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            RebuildAndRefresh();
        }

        private void BindActionButtons()
        {
            if (locateButton != null)
            {
                locateButton.ClearOnClick();
                locateButton.onClick += OnLocateButtonClicked;
            }

            if (unpairButton != null)
            {
                unpairButton.ClearOnClick();
                unpairButton.onClick += OnUnpairButtonClicked;
            }
        }

        private void OnLocateButtonClicked()
        {
            if (targetNode != null && !targetNode.IsNullOrDestroyed() && targetNode.IsPaired)
            {
                targetNode.FocusCameraOnPartner();
            }
        }

        private void OnUnpairButtonClicked()
        {
            if (targetNode != null && !targetNode.IsNullOrDestroyed() && targetNode.IsPaired)
            {
                WirelessSignalRegistry.Unpair(targetNode);
            }
        }

        private void ClearRows()
        {
            for (int i = 0; i < spawnedRows.Count; i++)
            {
                if (spawnedRows[i] != null)
                {
                    Util.KDestroyGameObject(spawnedRows[i]);
                }
            }

            spawnedRows.Clear();
        }

        private void RebuildAndRefresh()
        {
            ClearRows();

            if (targetNode == null || targetNode.IsNullOrDestroyed())
            {
                return;
            }

            SetLocText(
                headerLabel,
                targetNode.isSender
                    ? STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.HEADER_SENDER.text
                    : STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.HEADER_RECEIVER.text);

            UpdateTopStatusAndButtons();

            List<WirelessSignalNode> candidates = WirelessSignalRegistry.GetOppositeNodes(targetNode.isSender);
            SortCandidates(candidates);

            if (noChannelRow != null)
            {
                bool isEmpty = candidates.Count == 0;
                noChannelRow.SetActive(isEmpty);
                if (isEmpty)
                {
                    LocText noRowText = noChannelRow.GetComponentInChildren<LocText>(true);
                    SetLocText(
                        noRowText,
                        targetNode.isSender
                            ? STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.NO_TARGETS_SENDER.text
                            : STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.NO_TARGETS_RECEIVER.text);
                }
            }

            if (rowPrefab == null || listContainer == null)
            {
                return;
            }

            bool showWorldTag = ClusterManager.Instance != null && ClusterManager.Instance.worldCount > 1;

            for (int i = 0; i < candidates.Count; i++)
            {
                WirelessSignalNode candidate = candidates[i];
                if (candidate == null || candidate.IsNullOrDestroyed())
                {
                    continue;
                }

                GameObject row = Util.KInstantiateUI(rowPrefab, listContainer, false);
                row.name = candidate.GetDisplayName();
                row.SetActive(true);
                spawnedRows.Add(row);

                PopulateRow(row, candidate, showWorldTag);
            }
        }

        private void UpdateTopStatusAndButtons()
        {
            bool isPaired = targetNode.IsPaired;

            if (isPaired)
            {
                string signalText = targetNode.IsSignalActive
                    ? STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.SIGNAL_GREEN.text
                    : STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.SIGNAL_RED.text;

                SetLocText(
                    statusSummaryLabel,
                    string.Format(
                        STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.STATUS_PAIRED.text,
                        targetNode.PairedNode.GetDisplayName(),
                        signalText));
            }
            else
            {
                SetLocText(statusSummaryLabel, STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.STATUS_UNPAIRED.text);
            }

            SetLocText(locateButtonLabel, STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.BUTTON_LOCATE.text);
            SetLocText(unpairButtonLabel, STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.BUTTON_UNPAIR.text);

            if (actionBarContainer != null)
            {
                actionBarContainer.SetActive(isPaired);
            }
        }

        private void SortCandidates(List<WirelessSignalNode> candidates)
        {
            int myWorldId = targetNode.GetMyWorldId();

            candidates.Sort((a, b) =>
            {
                int bucketA = GetSortBucket(a);
                int bucketB = GetSortBucket(b);
                if (bucketA != bucketB)
                {
                    return bucketA.CompareTo(bucketB);
                }

                int sameWorldA = a.GetMyWorldId() == myWorldId ? 0 : 1;
                int sameWorldB = b.GetMyWorldId() == myWorldId ? 0 : 1;
                if (sameWorldA != sameWorldB)
                {
                    return sameWorldA.CompareTo(sameWorldB);
                }

                if (a.SerialNumber != b.SerialNumber)
                {
                    return a.SerialNumber.CompareTo(b.SerialNumber);
                }

                return string.Compare(a.GetDisplayName(), b.GetDisplayName(), StringComparison.OrdinalIgnoreCase);
            });
        }

        private int GetSortBucket(WirelessSignalNode candidate)
        {
            if (targetNode.PairedNode == candidate)
            {
                return 0; // 当前已配对对象置顶
            }

            if (!candidate.IsPaired)
            {
                return 1; // 空闲可配对
            }

            return 2; // 已被其他节点占用
        }

        private void PopulateRow(GameObject row, WirelessSignalNode candidate, bool showWorldTag)
        {
            HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
            if (refs == null)
            {
                return;
            }

            bool isOurPartner = targetNode.PairedNode == candidate;
            bool isCandidateOccupiedByOther = candidate.IsPaired && !isOurPartner;
            bool canPairNow = !targetNode.IsPaired && !candidate.IsPaired;

            LocText nameLabel = refs.GetReference<LocText>("Label");
            string displayName = candidate.GetDisplayName();
            if (showWorldTag)
            {
                string worldName = candidate.GetWorldDisplayName();
                if (!string.IsNullOrEmpty(worldName))
                {
                    displayName = $"{displayName} ({worldName})";
                }
            }
            SetLocText(nameLabel, displayName);

            LocText statusLabel = refs.GetReference<LocText>("DistanceLabel");
            string statusText;
            if (isOurPartner)
            {
                string signalText = targetNode.IsSignalActive
                    ? STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.SIGNAL_GREEN.text
                    : STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.SIGNAL_RED.text;
                statusText = string.Format(STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.ROW_PAIRED.text, signalText);
            }
            else if (canPairNow)
            {
                statusText = STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.ROW_AVAILABLE.text;
            }
            else if (!candidate.IsPaired)
            {
                statusText = STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.ROW_UNPAIR_FIRST.text;
            }
            else
            {
                statusText = string.Format(
                    STRINGS.UI.UISIDESCREENS.PAIRED_WIRELESS.ROW_OCCUPIED.text,
                    candidate.PairedNode.GetDisplayName());
            }
            SetLocText(statusLabel, statusText);

            Image buildingIcon = refs.GetReference<Image>("Icon");
            if (buildingIcon != null)
            {
                Tuple<Sprite, Color> uiSprite = Def.GetUISprite(candidate.gameObject, "ui", false);
                if (uiSprite != null)
                {
                    buildingIcon.sprite = uiSprite.first;
                    buildingIcon.color = uiSprite.second;
                }
            }

            Image worldIcon = refs.GetReference<Image>("WorldIcon");
            if (worldIcon != null)
            {
                WorldContainer world = candidate.GetMyWorld();
                if (world != null)
                {
                    worldIcon.gameObject.SetActive(true);
                    if (world.IsModuleInterior)
                    {
                        worldIcon.sprite = Assets.GetSprite("icon_category_rocketry");
                        worldIcon.color = Color.white;
                    }
                    else
                    {
                        Tuple<Sprite, Color> worldSprite = Def.GetUISprite(world.gameObject, "ui", false);
                        if (worldSprite != null)
                        {
                            worldIcon.sprite = worldSprite.first;
                            worldIcon.color = worldSprite.second;
                        }
                    }
                }
                else
                {
                    worldIcon.gameObject.SetActive(false);
                }
            }

            // 已占用或锁定不可直接点击的行做柔和灰显，一眼区分空闲与锁定
            CanvasGroup cg = row.GetComponent<CanvasGroup>() ?? row.AddComponent<CanvasGroup>();
            cg.alpha = isCandidateOccupiedByOther ? 0.55f : (isOurPartner || canPairNow ? 1f : 0.78f);

            MultiToggle toggle = refs.GetReference<MultiToggle>("Toggle");
            if (toggle != null)
            {
                toggle.ChangeState(isOurPartner ? 1 : 0);

                WirelessSignalNode capturedCandidate = candidate;
                toggle.onClick = () =>
                {
                    if (targetNode == null || targetNode.IsNullOrDestroyed()
                        || capturedCandidate == null || capturedCandidate.IsNullOrDestroyed())
                    {
                        return;
                    }

                    // 严格 1-to-1：仅当双方都处于空闲状态时才允许点击配对；已配对/已占用节点绝不静默抢占
                    if (!targetNode.IsPaired && !capturedCandidate.IsPaired)
                    {
                        WirelessSignalRegistry.TryPair(targetNode, capturedCandidate);
                    }
                };
            }
        }

        private static void SetLocText(LocText locText, string text)
        {
            if (locText == null)
            {
                return;
            }

            locText.key = string.Empty;
            locText.SetText(text ?? string.Empty);
        }

        private static void ClearAllLocKeys(LocText locText)
        {
            if (locText != null)
            {
                locText.key = string.Empty;
            }
        }

        private static void ClearAllLocKeysInHierarchy(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            LocText[] texts = root.GetComponentsInChildren<LocText>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null)
                {
                    texts[i].key = string.Empty;
                }
            }
        }
    }
}
