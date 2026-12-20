using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace PairedWirelessSignal
{
    /// <summary>
    /// 运行时克隆原版 1x1 自动化无线节点动画并做像素级去饱和重绘：
    /// - 发送端（paired_wireless_sender_kanim）：亮琥珀金 / 曜石黑金（Amber Gold &amp; Obsidian）
    /// - 接收端（paired_wireless_receiver_kanim）：天青蓝 / 曜石黑金（Azure Cyan &amp; Obsidian）
    /// - 首选克隆 inter_asteroid_automation_signal_sender/receiver_kanim；若无 DLC 缺失则自动回退本体 1x1 动画；
    /// - 原位等长替换 BILD 内部 buildName，100% 隔离原版贴图与动画，普通视图/自动化视图/建造预览/UI 图标零偏色。
    /// </summary>
    internal static class WirelessSignalAnimBuilder
    {
        public const string SenderCustomAnimName = "paired_wireless_sender_kanim";
        public const string ReceiverCustomAnimName = "paired_wireless_receiver_kanim";

        private const string SenderPrimarySource = "inter_asteroid_automation_signal_sender_kanim";
        private const string SenderFallbackSource = "alarm_sensor_kanim";

        private const string ReceiverPrimarySource = "inter_asteroid_automation_signal_receiver_kanim";
        private const string ReceiverFallbackSource = "switchdupecontrolledpower_kanim";

        private enum AccentTheme
        {
            AmberGold,
            AzureCyan
        }

        private enum SymbolStyle
        {
            ObsidianHousing,
            AccentMetallic,
            AccentGlow,
            CompositeUiOrPlace
        }

        private readonly struct SymbolUvRect
        {
            public readonly int ImageIndex;
            public readonly float UMin;
            public readonly float UMax;
            public readonly float VMinTopDown;
            public readonly float VMaxTopDown;
            public readonly SymbolStyle Style;

            public SymbolUvRect(int imageIndex, float u1, float v1, float u2, float v2, SymbolStyle style)
            {
                ImageIndex = imageIndex;
                UMin = Mathf.Min(u1, u2);
                UMax = Mathf.Max(u1, u2);
                VMinTopDown = Mathf.Min(v1, v2);
                VMaxTopDown = Mathf.Max(v1, v2);
                Style = style;
            }
        }

        private static bool senderRegistered;
        private static bool receiverRegistered;
        private static string senderFallbackResolved = SenderFallbackSource;
        private static string receiverFallbackResolved = ReceiverFallbackSource;

        public static string GetResolvedSenderAnimName()
        {
            if (senderRegistered && Assets.TryGetAnim(SenderCustomAnimName, out _))
            {
                return SenderCustomAnimName;
            }

            if (Assets.TryGetAnim(senderFallbackResolved, out _))
            {
                return senderFallbackResolved;
            }

            return SenderFallbackSource;
        }

        public static string GetResolvedReceiverAnimName()
        {
            if (receiverRegistered && Assets.TryGetAnim(ReceiverCustomAnimName, out _))
            {
                return ReceiverCustomAnimName;
            }

            if (Assets.TryGetAnim(receiverFallbackResolved, out _))
            {
                return receiverFallbackResolved;
            }

            return ReceiverFallbackSource;
        }

        public static void RegisterCustomKAnims(Dictionary<HashedString, KAnimFile> animTable)
        {
            senderRegistered = BuildAndRegister(
                animTable,
                SenderCustomAnimName,
                "pws_",
                SenderPrimarySource,
                SenderFallbackSource,
                AccentTheme.AmberGold,
                out senderFallbackResolved);

            receiverRegistered = BuildAndRegister(
                animTable,
                ReceiverCustomAnimName,
                "pwr_",
                ReceiverPrimarySource,
                ReceiverFallbackSource,
                AccentTheme.AzureCyan,
                out receiverFallbackResolved);
        }

        private static bool BuildAndRegister(
            Dictionary<HashedString, KAnimFile> animTable,
            string customAnimName,
            string buildNamePrefix,
            string primarySource,
            string fallbackSource,
            AccentTheme theme,
            out string resolvedSourceName)
        {
            resolvedSourceName = fallbackSource;

            if (animTable == null)
            {
                return false;
            }

            KAnimFile sourceAnim = null;
            if (animTable.TryGetValue(primarySource, out KAnimFile primary) && HasValidPayload(primary))
            {
                sourceAnim = primary;
                resolvedSourceName = primarySource;
            }
            else if (animTable.TryGetValue(fallbackSource, out KAnimFile fallback) && HasValidPayload(fallback))
            {
                sourceAnim = fallback;
                resolvedSourceName = fallbackSource;
            }

            if (sourceAnim == null)
            {
                Debug.LogWarning($"[PairedWirelessSignal] Neither '{primarySource}' nor '{fallbackSource}' found in animTable.");
                return false;
            }

            try
            {
                if (Assets.ModLoadedKAnims != null)
                {
                    for (int i = Assets.ModLoadedKAnims.Count - 1; i >= 0; i--)
                    {
                        KAnimFile existing = Assets.ModLoadedKAnims[i];
                        if (existing != null && existing.name == customAnimName)
                        {
                            Assets.ModLoadedKAnims.RemoveAt(i);
                        }
                    }
                }

                byte[] clonedBuildBytes = (byte[])sourceAnim.buildBytes.Clone();
                List<SymbolUvRect> uvRects = ParseAndPatchBuildBytes(clonedBuildBytes, buildNamePrefix, customAnimName);

                List<Texture2D> sourceTextures = sourceAnim.textureList;
                List<Texture2D> repaintedTextures = new List<Texture2D>(sourceTextures.Count);
                for (int imgIdx = 0; imgIdx < sourceTextures.Count; imgIdx++)
                {
                    repaintedTextures.Add(RepaintAtlasTexture(sourceTextures[imgIdx], imgIdx, uvRects, theme, customAnimName));
                }

                KAnimFile.Mod animMod = new KAnimFile.Mod
                {
                    build = clonedBuildBytes,
                    anim = (byte[])sourceAnim.animBytes.Clone(),
                    textures = repaintedTextures
                };

                ModUtil.AddKAnimMod(customAnimName, animMod);
                Debug.Log($"[PairedWirelessSignal] Registered KAnim '{customAnimName}' from '{resolvedSourceName}' ({uvRects.Count} symbol frames repainted).");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PairedWirelessSignal] Failed to build custom KAnim '{customAnimName}' from '{resolvedSourceName}': {ex}");
                return false;
            }
        }

        private static bool HasValidPayload(KAnimFile anim)
        {
            return anim != null
                && anim.buildBytes != null && anim.buildBytes.Length > 0
                && anim.animBytes != null && anim.animBytes.Length > 0
                && anim.textureList != null && anim.textureList.Count > 0;
        }

        private static List<SymbolUvRect> ParseAndPatchBuildBytes(byte[] buildBytes, string buildNamePrefix, string customAnimName)
        {
            List<SymbolUvRect> rects = new List<SymbolUvRect>(48);

            using (MemoryStream ms = new MemoryStream(buildBytes, writable: false))
            using (BinaryReader br = new BinaryReader(ms))
            {
                string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
                if (magic != "BILD")
                {
                    throw new InvalidDataException($"Unexpected BILD header: {magic}");
                }

                int version = br.ReadInt32();
                int numSymbols = br.ReadInt32();
                br.ReadInt32(); // numFrames

                int nameLen = br.ReadInt32();
                long nameStartPos = ms.Position;
                string originalBuildName = Encoding.ASCII.GetString(br.ReadBytes(nameLen));

                if (nameLen > 0)
                {
                    string patchedName = MakeExactLengthBuildName(originalBuildName, buildNamePrefix, nameLen);
                    byte[] patchedBytes = Encoding.ASCII.GetBytes(patchedName);
                    Buffer.BlockCopy(patchedBytes, 0, buildBytes, (int)nameStartPos, nameLen);
                }

                var rawSymbols = new List<(int hash, List<(int imgIdx, float u1, float v1, float u2, float v2)> frames)>(numSymbols);

                for (int s = 0; s < numSymbols; s++)
                {
                    int hash = br.ReadInt32();
                    br.ReadInt32(); // pathHash
                    br.ReadInt32(); // colourChannel
                    br.ReadInt32(); // flags
                    int symFrames = br.ReadInt32();

                    var frameList = new List<(int, float, float, float, float)>(symFrames);
                    for (int f = 0; f < symFrames; f++)
                    {
                        br.ReadInt32(); // sourceFrameNum
                        br.ReadInt32(); // duration
                        int imgIdx = br.ReadInt32();
                        br.ReadSingle(); // x
                        br.ReadSingle(); // y
                        br.ReadSingle(); // w
                        br.ReadSingle(); // h
                        float u1 = br.ReadSingle();
                        float v1 = br.ReadSingle();
                        float u2 = br.ReadSingle();
                        float v2 = br.ReadSingle();
                        frameList.Add((imgIdx, u1, v1, u2, v2));
                    }

                    rawSymbols.Add((hash, frameList));
                }

                Dictionary<int, string> hashNames = new Dictionary<int, string>(numSymbols);
                if (ms.Position + 4 <= ms.Length)
                {
                    int numHashes = br.ReadInt32();
                    for (int h = 0; h < numHashes; h++)
                    {
                        int hash = br.ReadInt32();
                        int len = br.ReadInt32();
                        string str = Encoding.ASCII.GetString(br.ReadBytes(len));
                        hashNames[hash] = str;
                    }
                }

                for (int s = 0; s < rawSymbols.Count; s++)
                {
                    hashNames.TryGetValue(rawSymbols[s].hash, out string symbolName);
                    SymbolStyle style = ClassifySymbol(symbolName);
                    var frameList = rawSymbols[s].frames;

                    for (int f = 0; f < frameList.Count; f++)
                    {
                        var fr = frameList[f];
                        rects.Add(new SymbolUvRect(fr.imgIdx, fr.u1, fr.v1, fr.u2, fr.v2, style));
                    }
                }

                if (version < 5)
                {
                    Debug.LogWarning($"[PairedWirelessSignal] Unexpected BILD version {version} while parsing '{customAnimName}'.");
                }
            }

            return rects;
        }

        private static string MakeExactLengthBuildName(string originalName, string prefix, int targetLen)
        {
            string combined = prefix + originalName;
            string candidate = combined.Length >= targetLen
                ? combined.Substring(0, targetLen)
                : combined.PadRight(targetLen, '_');

            if (string.Equals(candidate, originalName, StringComparison.Ordinal))
            {
                char[] chars = candidate.ToCharArray();
                chars[0] = chars[0] == 'z' ? 'x' : 'z';
                candidate = new string(chars);
            }

            return candidate;
        }

        private static SymbolStyle ClassifySymbol(string symbolName)
        {
            if (string.IsNullOrEmpty(symbolName))
            {
                return SymbolStyle.CompositeUiOrPlace;
            }

            string lower = symbolName.ToLowerInvariant();
            if (lower == "ui" || lower == "place")
            {
                return SymbolStyle.CompositeUiOrPlace;
            }

            if (lower.Contains("glow") || lower.Contains("bloom") || lower.Contains("light")
                || lower.Contains("beam") || lower.Contains("wave") || lower.Contains("fx")
                || lower.Contains("signal") || lower.Contains("bulb"))
            {
                return SymbolStyle.AccentGlow;
            }

            if (lower.Contains("dish") || lower.Contains("antenna") || lower.Contains("radar")
                || lower.Contains("emit") || lower.Contains("ring") || lower.Contains("top")
                || lower.Contains("head") || lower.Contains("cap") || lower.Contains("switch")
                || lower.Contains("lever") || lower.Contains("arm") || lower.Contains("cone")
                || lower.Contains("panel") || lower.Contains("glass"))
            {
                return SymbolStyle.AccentMetallic;
            }

            if (lower.Contains("base") || lower.Contains("stand") || lower.Contains("mount")
                || lower.Contains("body") || lower.Contains("foot") || lower.Contains("back")
                || lower.Contains("housing") || lower.Contains("frame"))
            {
                return SymbolStyle.ObsidianHousing;
            }

            return SymbolStyle.CompositeUiOrPlace;
        }

        private static Texture2D RepaintAtlasTexture(
            Texture2D sourceTex,
            int imageIndex,
            List<SymbolUvRect> uvRects,
            AccentTheme theme,
            string customAnimName)
        {
            int width = sourceTex.width;
            int height = sourceTex.height;

            RenderTexture rt = RenderTexture.GetTemporary(
                width,
                height,
                0,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);

            RenderTexture previous = RenderTexture.active;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false, linear: false);

            try
            {
                RenderTexture.active = rt;
                GL.Clear(clearDepth: true, clearColor: true, Color.clear);
                Graphics.Blit(sourceTex, rt);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }

            Color[] pixels = tex.GetPixels();
            bool[] painted = new bool[pixels.Length];

            for (int r = 0; r < uvRects.Count; r++)
            {
                SymbolUvRect rect = uvRects[r];
                if (rect.ImageIndex != imageIndex)
                {
                    continue;
                }

                int xMin = Mathf.Clamp(Mathf.FloorToInt(rect.UMin * width), 0, width);
                int xMax = Mathf.Clamp(Mathf.CeilToInt(rect.UMax * width), 0, width);
                int yMin = Mathf.Clamp(Mathf.FloorToInt((1f - rect.VMaxTopDown) * height), 0, height);
                int yMax = Mathf.Clamp(Mathf.CeilToInt((1f - rect.VMinTopDown) * height), 0, height);

                for (int y = yMin; y < yMax; y++)
                {
                    int rowOffset = y * width;
                    for (int x = xMin; x < xMax; x++)
                    {
                        int idx = rowOffset + x;
                        if (painted[idx])
                        {
                            continue;
                        }

                        Color p = pixels[idx];
                        if (p.a <= 0.01f)
                        {
                            continue;
                        }

                        pixels[idx] = RepaintPixel(p, rect.Style, theme);
                        painted[idx] = true;
                    }
                }
            }

            for (int i = 0; i < pixels.Length; i++)
            {
                if (!painted[i] && pixels[i].a > 0.01f)
                {
                    pixels[i] = RepaintPixel(pixels[i], SymbolStyle.CompositeUiOrPlace, theme);
                }
            }

            tex.SetPixels(pixels);
            tex.name = $"{customAnimName}_{imageIndex}";
            tex.filterMode = sourceTex.filterMode;
            tex.wrapMode = sourceTex.wrapMode;
            tex.anisoLevel = sourceTex.anisoLevel;
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

            return tex;
        }

        private static Color RepaintPixel(Color p, SymbolStyle style, AccentTheme theme)
        {
            float lum = 0.299f * p.r + 0.587f * p.g + 0.114f * p.b;
            float maxC = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
            float minC = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
            float chroma = maxC - minC;

            switch (style)
            {
                case SymbolStyle.AccentMetallic:
                    return MapToAccent(lum, p.a, theme);

                case SymbolStyle.AccentGlow:
                    return MapToGlow(lum, p.a, theme);

                case SymbolStyle.ObsidianHousing:
                    // 保留底座上的高亮指示灯/着色点缀为对应主题高光色
                    if (chroma > 0.16f && lum > 0.36f)
                    {
                        return MapToAccent(lum, p.a, theme);
                    }
                    return MapToObsidian(lum, p.a);

                case SymbolStyle.CompositeUiOrPlace:
                default:
                    if (lum < 0.14f)
                    {
                        return new Color(lum * 0.65f, lum * 0.68f, lum * 0.72f, p.a);
                    }

                    // 有明显色度或较高亮度的天线/指示灯/面板部位 -> 亮琥珀金（发送端）或天青蓝（接收端）
                    // 中性暗灰/米灰底座外壳 -> 深邃曜石炭黑
                    bool isAccentRegion = chroma > 0.09f || lum > 0.62f;
                    if (isAccentRegion)
                    {
                        return MapToAccent(lum, p.a, theme);
                    }

                    return MapToObsidian(lum, p.a);
            }
        }

        private static Color MapToAccent(float lum, float alpha, AccentTheme theme)
        {
            if (theme == AccentTheme.AmberGold)
            {
                return MapToAmberGold(lum, alpha);
            }

            return MapToAzureCyan(lum, alpha);
        }

        private static Color MapToGlow(float lum, float alpha, AccentTheme theme)
        {
            if (theme == AccentTheme.AmberGold)
            {
                return new Color(
                    Mathf.Clamp01(0.30f + lum * 0.70f),
                    Mathf.Clamp01(0.20f + lum * 0.68f),
                    Mathf.Clamp01(0.03f + lum * 0.28f),
                    alpha);
            }

            return new Color(
                Mathf.Clamp01(0.05f + lum * 0.36f),
                Mathf.Clamp01(0.28f + lum * 0.68f),
                Mathf.Clamp01(0.38f + lum * 0.62f),
                alpha);
        }

        /// <summary>
        /// 彻底去饱和后重建纯正「亮琥珀金」（发送端标志色，R > G >> B，零泛绿/泛褐）。
        /// </summary>
        private static Color MapToAmberGold(float lum, float alpha)
        {
            if (lum < 0.13f)
            {
                return new Color(lum * 0.85f, lum * 0.66f, lum * 0.32f, alpha);
            }

            float t = Mathf.Clamp01((lum - 0.11f) / 0.80f);
            float m = Mathf.Pow(t, 0.84f);

            Color shadowAmber = new Color(0.44f, 0.26f, 0.05f, alpha);
            Color midAmber = new Color(0.96f, 0.70f, 0.16f, alpha);
            Color highlightAmber = new Color(1.00f, 0.91f, 0.50f, alpha);

            if (m < 0.55f)
            {
                return Color.Lerp(shadowAmber, midAmber, m / 0.55f);
            }

            return Color.Lerp(midAmber, highlightAmber, (m - 0.55f) / 0.45f);
        }

        /// <summary>
        /// 彻底去饱和后重建纯正「天青蓝」（接收端标志色，B > G >> R，清透通亮、零偏绿/发灰）。
        /// </summary>
        private static Color MapToAzureCyan(float lum, float alpha)
        {
            if (lum < 0.13f)
            {
                return new Color(lum * 0.32f, lum * 0.66f, lum * 0.88f, alpha);
            }

            float t = Mathf.Clamp01((lum - 0.11f) / 0.80f);
            float m = Mathf.Pow(t, 0.84f);

            Color shadowAzure = new Color(0.06f, 0.28f, 0.48f, alpha);
            Color midAzure = new Color(0.14f, 0.72f, 0.96f, alpha);
            Color highlightAzure = new Color(0.62f, 0.94f, 1.00f, alpha);

            if (m < 0.55f)
            {
                return Color.Lerp(shadowAzure, midAzure, m / 0.55f);
            }

            return Color.Lerp(midAzure, highlightAzure, (m - 0.55f) / 0.45f);
        }

        /// <summary>
        /// 彻底去饱和后重建中性「深邃曜石炭黑」（保留锐利金属高光层次，绝不死黑糊团）。
        /// </summary>
        private static Color MapToObsidian(float lum, float alpha)
        {
            if (lum < 0.14f)
            {
                return new Color(lum * 0.65f, lum * 0.67f, lum * 0.72f, alpha);
            }

            float t = Mathf.Clamp01((lum - 0.12f) / 0.85f);

            Color deepCharcoal = new Color(0.11f, 0.12f, 0.14f, alpha);
            Color midObsidian = new Color(0.24f, 0.25f, 0.29f, alpha);
            Color gunmetalHighlight = new Color(0.46f, 0.48f, 0.54f, alpha);

            if (t < 0.55f)
            {
                return Color.Lerp(deepCharcoal, midObsidian, t / 0.55f);
            }

            return Color.Lerp(midObsidian, gunmetalHighlight, (t - 0.55f) / 0.45f);
        }
    }
}
