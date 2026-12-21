using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace BotanicalGarden.EditorTools
{
    /// <summary>
    /// Non-destructive import setup for the provided artwork: only importer settings change (sprite mode, pivots,
    /// PPU, slicing rectangles, no compression, no resize). The PNG files themselves are never modified.
    /// </summary>
    public static class AssetImportSetup
    {
        public const string ArtRoot = "Assets/Art";
        const string SlicesPath = "Assets/Art/SpriteSlices.json";

        [Serializable] class Cell { public int x, y, w, h; }
        [Serializable] class Row { public Cell[] cells; }
        [Serializable] class Sheet { public string file; public int width, height; public Row[] rows; }
        [Serializable] class SheetList { public Sheet[] sheets; }

        [MenuItem("Botanical Garden/Steps/A. Configure Art Import Settings")]
        public static void Run()
        {
            var sheets = JsonUtility.FromJson<SheetList>(File.ReadAllText(SlicesPath)).sheets.ToDictionary(s => s.file);
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot });
            AssetDatabase.StartAssetEditing();
            var toSlice = new List<(string, Sheet)>();
            try
            {
                foreach (var g in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(g);
                    var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (imp == null) continue;
                    string file = Path.GetFileName(path);
                    ConfigureCommon(imp, path);
                    if (sheets.TryGetValue(file, out var sheet))
                    {
                        imp.spriteImportMode = SpriteImportMode.Multiple;
                        toSlice.Add((path, sheet));
                    }
                    else
                    {
                        imp.spriteImportMode = SpriteImportMode.Single;
                    }
                    imp.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }

            foreach (var (path, sheet) in toSlice) Slice(path, sheet);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Botanical] Import settings applied to {guids.Length} textures, {toSlice.Count} sheets sliced.");
        }

        static void ConfigureCommon(TextureImporter imp, string path)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.sRGBTexture = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;          // painted high-res art; Point would alias when scaled
            imp.textureCompression = TextureImporterCompression.Uncompressed;  // visual fidelity first
            imp.maxTextureSize = 4096;                     // never downscale (largest source is 2172 px)
            imp.npotScale = TextureImporterNPOTScale.None;

            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.Tight;
            settings.spriteGenerateFallbackPhysicsShape = true;
            settings.spriteExtrude = 1;
            settings.spritePixelsPerUnit = 100;
            settings.spriteAlignment = (int)SpriteAlignment.Center;

            string file = Path.GetFileNameWithoutExtension(path);
            if (path.Contains("/Placeholders/"))
            {
                settings.spriteMeshType = SpriteMeshType.FullRect;
                if (file.Contains("White")) settings.spritePixelsPerUnit = 16;
                else if (file.Contains("UIRounded")) { settings.spritePixelsPerUnit = 100; settings.spriteBorder = new Vector4(22, 22, 22, 22); }   // must go through settings: SetTextureSettings overwrites spriteBorder
                else if (file.Contains("Furniture_")) settings.spritePixelsPerUnit = 100;   // yer tutucu mobilya: gerçek boyutunda çizildi
                else if (file.Contains("GridCell")) { settings.spritePixelsPerUnit = 100; settings.wrapMode = TextureWrapMode.Repeat; }   // 25 px = 1 hücre (0.25), Tiled çizilir
                else settings.spritePixelsPerUnit = 64;
                imp.filterMode = FilterMode.Bilinear;
            }
            if (path.Contains("/UI/Windows/"))
            {
                // Pieces cut from Arayuz.png. Frames / cells / tabs / rows are 9-sliced (border = painted rim), the rest drawn as-is.
                settings.spriteMeshType = SpriteMeshType.FullRect;
                var borders = new Dictionary<string, Vector4>   // left, bottom, right, top (pixels)
                {
                    { "WindowBody", new Vector4(26, 28, 26, 8) }, { "Cell", new Vector4(24, 24, 24, 24) },
                    { "Tab", new Vector4(22, 16, 22, 16) }, { "TabActive", new Vector4(22, 16, 22, 16) }, { "Row", new Vector4(26, 20, 26, 20) },
                };
                foreach (var kv in borders)
                    if (file == "WorkingCopy_UI_" + kv.Key) settings.spriteBorder = kv.Value;
            }
            imp.SetTextureSettings(settings);
        }

        static void Slice(string path, Sheet sheet)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dp = factory.GetSpriteEditorDataProviderFromObject(imp);
            dp.InitSpriteEditorDataProvider();

            string baseName = Path.GetFileNameWithoutExtension(path);
            bool isWalk = baseName.EndsWith("_Walk");
            bool bottomPivot = isWalk || baseName.StartsWith("Plants") || baseName.StartsWith("Characters_");
            string[] dirNames = { "down", "up", "left", "right" };

            var rects = new List<SpriteRect>();
            for (int r = 0; r < sheet.rows.Length; r++)
            {
                var cells = sheet.rows[r].cells;
                // Walk sheets: same box size for every frame of a row so the feet never jitter.
                int top = cells.Min(c => c.y), bottom = cells.Max(c => c.y + c.h);
                int maxW = cells.Max(c => c.w) + 6;
                for (int c = 0; c < cells.Length; c++)
                {
                    var cell = cells[c];
                    Rect rect;
                    if (isWalk)
                    {
                        float cx = cell.x + cell.w * 0.5f;
                        float x0 = Mathf.Clamp(cx - maxW * 0.5f, 0, sheet.width - maxW);
                        rect = new Rect(Mathf.Round(x0), sheet.height - bottom - 2, maxW, Mathf.Min(bottom - top + 4, sheet.height));
                        rect.y = Mathf.Max(0, rect.y);
                    }
                    else
                    {
                        rect = new Rect(Mathf.Max(0, cell.x - 2), Mathf.Max(0, sheet.height - (cell.y + cell.h) - 2), cell.w + 4, cell.h + 4);
                    }
                    rect.width = Mathf.Min(rect.width, sheet.width - rect.x);
                    rect.height = Mathf.Min(rect.height, sheet.height - rect.y);

                    string name = isWalk ? $"{baseName}_{(r < 4 ? dirNames[r] : "r" + r)}_{c}" : $"{baseName}_r{r}_c{c}";
                    rects.Add(new SpriteRect
                    {
                        name = name,
                        rect = rect,
                        alignment = bottomPivot ? SpriteAlignment.BottomCenter : SpriteAlignment.Center,
                        pivot = bottomPivot ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f),
                        spriteID = GUID.Generate()
                    });
                }
            }
            dp.SetSpriteRects(rects.ToArray());
            var names = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (names != null)
                names.SetNameFileIdPairs(rects.Select(x => new SpriteNameFileIdPair(x.name, x.spriteID)).ToList());
            dp.Apply();
            imp.SaveAndReimport();
        }

        // ---------- helpers for other setup steps ----------

        public static Sprite Single(string assetPath)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (s == null) Debug.LogError($"[Botanical] Sprite missing: {assetPath}");
            return s;
        }

        public static Sprite Sub(string assetPath, string spriteName)
        {
            foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(assetPath))
                if (o is Sprite s && s.name == spriteName) return s;
            Debug.LogError($"[Botanical] Sub-sprite missing: {assetPath} / {spriteName}");
            return null;
        }

        public static Sprite[] Frames(string assetPath, string prefix)
        {
            return AssetDatabase.LoadAllAssetRepresentationsAtPath(assetPath).OfType<Sprite>()
                .Where(s => s.name.StartsWith(prefix))
                .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1)))
                .ToArray();
        }
    }
}
