using System;
using System.Collections.Generic;

namespace PairedWirelessSignal
{
    /// <summary>
    /// 全局一对一无线信号注册表与严格 1-to-1 配对管理器：
    /// - 按持久化 nodeGuid 管理当前存档内全部发送端与接收端（天然跨星体/跨火箭舱室）；
    /// - 严格维护双向 1-to-1 不变量：任意节点最多绑定 1 个对端，绝不允许第三方静默抢占覆盖；
    /// - 兼容读档时发送端与接收端任意先后 OnSpawn，自动重连并同步信号；
    /// - 场景销毁/读新档时彻底清空，零跨存档残留。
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

            // 尝试按持久化 pairedGuid 恢复双向 1-to-1 配对（兼容任意读档先后顺序）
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

            if (!NodesByGuid.TryGetValue(node.PairedGuid, out WirelessSignalNode candidate)
                || candidate == null
                || candidate.IsNullOrDestroyed()
                || candidate == node
                || candidate.isSender == node.isSender)
            {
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
        /// 读档完成后校验孤立断链（如对端所在火箭舱室已销毁），自动清理并归零接收端。
        /// </summary>
        public static void ValidateOrphanLink(WirelessSignalNode node)
        {
            if (node == null || node.IsNullOrDestroyed())
            {
                return;
            }

            if (node.PairedNode != null)
            {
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
        /// 严格一对一配对：仅当双方异构（一发一收）且均未配对时才允许建立连接，绝不静默抢占已有配对。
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

        public static List<WirelessSignalNode> GetOppositeNodes(bool forSender)
        {
            List<WirelessSignalNode> result = new List<WirelessSignalNode>(OrderedNodes.Count);
            bool targetIsSender = !forSender;

            for (int i = 0; i < OrderedNodes.Count; i++)
            {
                WirelessSignalNode node = OrderedNodes[i];
                if (node != null && !node.IsNullOrDestroyed() && node.isSender == targetIsSender)
                {
                    result.Add(node);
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
