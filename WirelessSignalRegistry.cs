using System;
using System.Collections.Generic;

namespace PairedWirelessSignal
{
    /// <summary>
    /// 无线自动化全局注册表与同星球严格 1-to-1 配对管理器：
    /// - 按持久化 nodeGuid 管理当前存档内全部发送端与接收端；
    /// - 严格限定仅允许同一星球内部节点配对与传输，严禁跨星球或火箭舱室内部节点参与配对/收发；
    /// - 严格维护双向 1-to-1 不变量：任意节点最多绑定 1 个对端，绝不允许第三方静默抢占覆盖；
    /// - 兼容读档任意先后 OnSpawn，老存档若含跨星体/火箭内记录则在读档时自动安全解除并归零接收端。
    /// </summary>
    internal static class WirelessSignalRegistry
    {
        private static readonly Dictionary<string, WirelessSignalNode> NodesByGuid =
            new Dictionary<string, WirelessSignalNode>(StringComparer.Ordinal);

        private static readonly List<WirelessSignalNode> OrderedNodes = new List<WirelessSignalNode>();

        private static int nextSenderSerial = 1;
        private static int nextReceiverSerial = 1;

        public static event System.Action OnChanged;

        public static void ClearAll()
        {
            NodesByGuid.Clear();
            OrderedNodes.Clear();
            nextSenderSerial = 1;
            nextReceiverSerial = 1;
        }

        /// <summary>
        /// 校验节点是否位于有效的普通星球世界中（非无效世界、非火箭舱室内部）。
        /// </summary>
        public static bool IsOnValidPlanetWorld(WirelessSignalNode node)
        {
            if (node == null || node.IsNullOrDestroyed())
            {
                return false;
            }

            int worldId = node.GetMyWorldId();
            if (worldId == ClusterManager.INVALID_WORLD_IDX || ClusterManager.Instance == null)
            {
                return false;
            }

            WorldContainer world = ClusterManager.Instance.GetWorld(worldId);
            return world != null && !world.IsModuleInterior;
        }

        /// <summary>
        /// 校验两个节点是否均位于有效星球且处于同一星球内部。
        /// </summary>
        public static bool AreOnSameValidPlanet(WirelessSignalNode a, WirelessSignalNode b)
        {
            return IsOnValidPlanetWorld(a)
                && IsOnValidPlanetWorld(b)
                && a.GetMyWorldId() == b.GetMyWorldId();
        }

        public static void ObserveExistingSerial(bool isSender, int serial)
        {
            if (serial <= 0)
            {
                return;
            }

            if (isSender)
            {
                if (serial >= nextSenderSerial)
                {
                    nextSenderSerial = serial + 1;
                }
            }
            else
            {
                if (serial >= nextReceiverSerial)
                {
                    nextReceiverSerial = serial + 1;
                }
            }
        }

        public static int AllocateSerial(bool isSender)
        {
            if (isSender)
            {
                int candidate = nextSenderSerial;
                while (IsSerialInUse(true, candidate))
                {
                    candidate++;
                }

                nextSenderSerial = candidate + 1;
                return candidate;
            }
            else
            {
                int candidate = nextReceiverSerial;
                while (IsSerialInUse(false, candidate))
                {
                    candidate++;
                }

                nextReceiverSerial = candidate + 1;
                return candidate;
            }
        }

        private static bool IsSerialInUse(bool isSender, int serial)
        {
            for (int i = 0; i < OrderedNodes.Count; i++)
            {
                WirelessSignalNode node = OrderedNodes[i];
                if (node != null && !node.IsNullOrDestroyed() && node.isSender == isSender && node.SerialNumber == serial)
                {
                    return true;
                }
            }

            return false;
        }

        public static void Register(WirelessSignalNode node)
        {
            if (node == null || string.IsNullOrEmpty(node.NodeGuid))
            {
                return;
            }

            NodesByGuid[node.NodeGuid] = node;
            if (!OrderedNodes.Contains(node))
            {
                OrderedNodes.Add(node);
            }

            ObserveExistingSerial(node.isSender, node.SerialNumber);

            // 若老存档/沙盒节点位于火箭舱室或无效世界，立即清理任何残留配对并归零接收端
            if (!IsOnValidPlanetWorld(node))
            {
                if (!string.IsNullOrEmpty(node.PairedGuid) || node.PairedNode != null)
                {
                    node.ClearPartnerInternal(clearSavedGuid: true);
                    node.OnPartnerUnpairedOrDestroyed();
                }

                NotifyChanged();
                return;
            }

            // 尝试按持久化 pairedGuid 恢复同星球双向 1-to-1 配对（兼容任意读档先后顺序）
            TryRestoreSavedPair(node);
            NotifyChanged();
        }

        public static void Unregister(WirelessSignalNode node)
        {
            if (node == null)
            {
                return;
            }

            bool isQuitting = Game.IsQuitting() || App.IsExiting;

            if (!isQuitting)
            {
                WirelessSignalNode partner = node.PairedNode;
                node.ClearPartnerInternal(clearSavedGuid: true);

                if (partner != null && !partner.IsNullOrDestroyed())
                {
                    partner.ClearPartnerInternal(clearSavedGuid: true);
                    partner.OnPartnerUnpairedOrDestroyed();
                }
            }
            else
            {
                node.ClearPartnerInternal(clearSavedGuid: false);
            }

            if (!string.IsNullOrEmpty(node.NodeGuid)
                && NodesByGuid.TryGetValue(node.NodeGuid, out WirelessSignalNode existing)
                && existing == node)
            {
                NodesByGuid.Remove(node.NodeGuid);
            }

            OrderedNodes.Remove(node);

            if (!isQuitting)
            {
                NotifyChanged();
            }
        }

        private static void TryRestoreSavedPair(WirelessSignalNode node)
        {
            if (node == null || node.PairedNode != null || string.IsNullOrEmpty(node.PairedGuid))
            {
                return;
            }

            if (!IsOnValidPlanetWorld(node))
            {
                node.ClearPartnerInternal(clearSavedGuid: true);
                node.OnPartnerUnpairedOrDestroyed();
                return;
            }

            if (!NodesByGuid.TryGetValue(node.PairedGuid, out WirelessSignalNode candidate)
                || candidate == null
                || candidate.IsNullOrDestroyed()
                || candidate == node
                || candidate.isSender == node.isSender)
            {
                return;
            }

            // 老存档若存在跨星体或火箭内配对记录，自动安全解除配对并将接收端归零
            if (!AreOnSameValidPlanet(node, candidate))
            {
                node.ClearPartnerInternal(clearSavedGuid: true);
                node.OnPartnerUnpairedOrDestroyed();

                if (string.Equals(candidate.PairedGuid, node.NodeGuid, StringComparison.Ordinal))
                {
                    candidate.ClearPartnerInternal(clearSavedGuid: true);
                    candidate.OnPartnerUnpairedOrDestroyed();
                }

                return;
            }

            // 必须互指且对端未被其他节点占用，严格维持 1-to-1 不变量
            if (candidate.PairedNode != null && candidate.PairedNode != node)
            {
                node.ClearPartnerInternal(clearSavedGuid: true);
                node.OnPartnerUnpairedOrDestroyed();
                return;
            }

            if (!string.Equals(candidate.PairedGuid, node.NodeGuid, StringComparison.Ordinal))
            {
                return;
            }

            node.BindPartnerInternal(candidate);
            candidate.BindPartnerInternal(node);

            WirelessSignalNode sender = node.isSender ? node : candidate;
            sender.PushCurrentSignalToPartner();
            node.RefreshPresentation();
            candidate.RefreshPresentation();
        }

        /// <summary>
        /// 读档完成后校验孤立断链、跨星体或火箭舱室非法链接，自动清理并归零接收端。
        /// </summary>
        public static void ValidateOrphanLink(WirelessSignalNode node)
        {
            if (node == null || node.IsNullOrDestroyed())
            {
                return;
            }

            if (node.PairedNode != null)
            {
                if (!AreOnSameValidPlanet(node, node.PairedNode))
                {
                    Unpair(node);
                }

                return;
            }

            if (!string.IsNullOrEmpty(node.PairedGuid))
            {
                TryRestoreSavedPair(node);
                if (node.PairedNode == null)
                {
                    node.ClearPartnerInternal(clearSavedGuid: true);
                    node.OnPartnerUnpairedOrDestroyed();
                    NotifyChanged();
                }
            }
        }

        /// <summary>
        /// 严格一对一 + 同星球校验：仅当双方位于同一有效星球（非火箭舱室）、异构且均未配对时才允许建立连接。
        /// </summary>
        public static bool TryPair(WirelessSignalNode a, WirelessSignalNode b)
        {
            if (a == null || b == null || a.IsNullOrDestroyed() || b.IsNullOrDestroyed())
            {
                return false;
            }

            if (a == b || a.isSender == b.isSender)
            {
                return false;
            }

            if (!AreOnSameValidPlanet(a, b))
            {
                return false;
            }

            // 严格 1-to-1：任一方已配对则拒绝
            if (a.IsPaired || b.IsPaired)
            {
                return false;
            }

            a.BindPartnerInternal(b);
            b.BindPartnerInternal(a);

            WirelessSignalNode sender = a.isSender ? a : b;
            sender.PushCurrentSignalToPartner();

            a.RefreshPresentation();
            b.RefreshPresentation();
            NotifyChanged();
            return true;
        }

        /// <summary>
        /// 显式解除配对，接收端立即恢复输出红色信号（0）。
        /// </summary>
        public static void Unpair(WirelessSignalNode node)
        {
            if (node == null || node.IsNullOrDestroyed())
            {
                return;
            }

            WirelessSignalNode partner = node.PairedNode;
            bool hadLink = partner != null || !string.IsNullOrEmpty(node.PairedGuid);
            if (!hadLink)
            {
                return;
            }

            node.ClearPartnerInternal(clearSavedGuid: true);
            node.OnPartnerUnpairedOrDestroyed();

            if (partner != null && !partner.IsNullOrDestroyed())
            {
                partner.ClearPartnerInternal(clearSavedGuid: true);
                partner.OnPartnerUnpairedOrDestroyed();
            }

            NotifyChanged();
        }

        /// <summary>
        /// 仅返回与当前节点位于同一有效星球（同 worldId 且非火箭舱室）的对端节点列表。
        /// </summary>
        public static List<WirelessSignalNode> GetOppositeNodesOnSamePlanet(WirelessSignalNode forNode)
        {
            List<WirelessSignalNode> result = new List<WirelessSignalNode>();
            if (!IsOnValidPlanetWorld(forNode))
            {
                return result;
            }

            bool targetIsSender = !forNode.isSender;
            int worldId = forNode.GetMyWorldId();

            for (int i = 0; i < OrderedNodes.Count; i++)
            {
                WirelessSignalNode candidate = OrderedNodes[i];
                if (candidate != null
                    && !candidate.IsNullOrDestroyed()
                    && candidate.isSender == targetIsSender
                    && candidate.GetMyWorldId() == worldId
                    && IsOnValidPlanetWorld(candidate))
                {
                    result.Add(candidate);
                }
            }

            return result;
        }

        public static void NotifyChanged()
        {
            OnChanged?.Invoke();
        }
    }
}
