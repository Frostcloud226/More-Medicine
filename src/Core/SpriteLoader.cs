using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace more_medicine.Core
{
    /// <summary>
    /// 从插件嵌入资源加载 PNG 并转成 Sprite（32×32 像素画，PPU=32，Point 过滤）。
    /// 同时按瓶身内腔生成药液 fillSprite，供原版 LiquidFillMaterial 渲染。
    /// </summary>
    public static class SpriteLoader
    {
        public const float PixelsPerUnit = 32f;

        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Sprite> fillCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        /// <summary>加载贴图，如 "ampoule" / "ampoule_open" / "vial" / "vial_open"。</summary>
        public static Sprite Load(string key)
        {
            return Load(key, PixelsPerUnit);
        }

        /// <summary>
        /// 按指定 PPU 加载贴图。PPU 越小，同一张贴图在世界里占的尺寸越大
        /// （32px @ PPU 16 = 2×2 世界单位）。物品栏图标按纹理像素数归一化，
        /// 不受 PPU 影响；物品的 transform scale 会被游戏在拾取/丢弃时重置，
        /// 所以「世界尺寸」只能靠 PPU（或改纹理分辨率）调整。
        /// </summary>
        public static Sprite Load(string key, float pixelsPerUnit)
        {
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }

            string cacheKey = pixelsPerUnit == PixelsPerUnit
                ? key
                : $"{key}@{pixelsPerUnit}";
            if (cache.TryGetValue(cacheKey, out Sprite cached) && cached != null)
            {
                return cached;
            }

            byte[] png = ReadEmbeddedPng(key);
            if (png == null)
            {
                Plugin.Log?.LogError($"sprite '{key}' not found in embedded resources");
                return null;
            }

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
            if (!tex.LoadImage(png, markNonReadable: false))
            {
                Plugin.Log?.LogError($"failed to decode png for sprite '{key}'");
                UnityEngine.Object.Destroy(tex);
                return null;
            }

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = key;

            Sprite sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect);

            sprite.name = cacheKey;
            cache[cacheKey] = sprite;
            return sprite;
        }

        /// <summary>
        /// 生成与瓶身轮廓对齐的内腔药液蒙版（32×32，仅内腔不透明）。
        /// mainKey 决定用哪套内腔矩形；与 Load 的主贴图同坐标系。
        /// </summary>
        public static Sprite LoadFill(string mainKey)
        {
            if (string.IsNullOrEmpty(mainKey))
            {
                return null;
            }

            // 开/未开、50/100 mL 共用同一内腔（与 PNG 共用规则一致）。
            string shapeKey = mainKey;
            if (shapeKey.EndsWith("_open", StringComparison.Ordinal))
            {
                shapeKey = shapeKey.Substring(0, shapeKey.Length - "_open".Length);
            }

            if (shapeKey == "vial50")
            {
                shapeKey = "vial";
            }

            if (fillCache.TryGetValue(shapeKey, out Sprite cached) && cached != null)
            {
                return cached;
            }

            if (!TryGetInteriorRect(shapeKey, out RectInt interior))
            {
                Plugin.Log?.LogError($"no interior rect for fill '{shapeKey}' (from '{mainKey}')");
                return null;
            }

            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inside = x >= interior.x && x < interior.x + interior.width
                                  && y >= interior.y && y < interior.y + interior.height;
                    pixels[y * size + x] = inside ? Color.white : Color.clear;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = shapeKey + "_fill";

            Sprite sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit,
                0,
                SpriteMeshType.FullRect);

            sprite.name = shapeKey + "_fill";
            fillCache[shapeKey] = sprite;
            return sprite;
        }

        /// <summary>
        /// 内腔区域：SVG 顶向原点 → Unity 贴图底向原点（texY = 31 - svgY_bottom..）。
        /// ampoule 瓶身约 SVG x12–20 / y8–29；vial 瓶身约 x10–21 / y10–28。
        /// </summary>
        private static bool TryGetInteriorRect(string shapeKey, out RectInt rect)
        {
            switch (shapeKey)
            {
                case "ampoule":
                    // SVG y=8..29 → tex y=(31-29)..(31-8)=2..23，高 22；x=12..20 宽 9
                    rect = new RectInt(12, 2, 9, 22);
                    return true;
                case "vial":
                    // SVG y=10..28 → tex y=3..21，高 19；x=10..21 宽 12
                    rect = new RectInt(10, 3, 12, 19);
                    return true;
                default:
                    rect = default;
                    return false;
            }
        }

        private static byte[] ReadEmbeddedPng(string key)
        {
            string resource = $"more_medicine.assets.textures.{key}.png";
            var asm = typeof(SpriteLoader).Assembly;
            using Stream stream = asm.GetManifestResourceStream(resource);
            if (stream == null)
            {
                // 兜底：从插件旁 assets/textures 读（开发时未嵌入也能跑）。
                string onDisk = Path.Combine(Path.GetDirectoryName(asm.Location) ?? ".", "assets", "textures", key + ".png");
                if (File.Exists(onDisk))
                {
                    return File.ReadAllBytes(onDisk);
                }

                return null;
            }

            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }
    }
}
