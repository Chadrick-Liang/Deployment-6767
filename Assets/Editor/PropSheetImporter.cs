using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Imports a generated prop sheet (colour + _normalmap + _glow + .json slice data) and builds prefabs.
/// Folder layout: Assets/Sprites/Generation/[Category]/[sheet].png|_normalmap.png|_glow.png|.json
/// Prefabs go to Assets/Prefabs/Props/[Category]/.
/// </summary>
public static class PropSheetImporter
{
    [System.Serializable] public class LightDef { public float x, y, r; public int[] color; }
    [System.Serializable] public class SpriteDef { public string name; public int x, y, w, h; public bool glow; public LightDef[] lights; }
    [System.Serializable] public class SheetDef { public string sheet; public int w, h; public SpriteDef[] sprites; }

    const float PPU = 32f;
    const string UnlitMat = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

    public static string Import(string folder, string sheet, bool makePrefabs = true, bool collider = true)
    {
        var def = JsonUtility.FromJson<SheetDef>(File.ReadAllText(Path.Combine(folder, sheet + ".json")));
        string colPath = $"{folder}/{sheet}.png", nrmPath = $"{folder}/{sheet}_normalmap.png", glwPath = $"{folder}/{sheet}_glow.png";
        AssetDatabase.ImportAsset(colPath); AssetDatabase.ImportAsset(nrmPath); AssetDatabase.ImportAsset(glwPath);

        // normal map: linear, no sprite needed
        var ni = (TextureImporter)AssetImporter.GetAtPath(nrmPath);
        ni.textureType = TextureImporterType.Default; ni.sRGBTexture = false; Pixel(ni); ni.SaveAndReimport();

        Slice(colPath, def, "");
        var ci = (TextureImporter)AssetImporter.GetAtPath(colPath);
        ci.secondarySpriteTextures = new[] { new SecondarySpriteTexture { name = "_NormalMap", texture = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath) } };
        ci.SaveAndReimport();
        Slice(glwPath, def, "_glow");

        if (!makePrefabs) return $"{sheet}: sliced {def.sprites.Length}";
        string cat = Path.GetFileName(folder);
        string pf = $"Assets/Prefabs/Props/{cat}";
        Directory.CreateDirectory(pf);
        var sprites = AssetDatabase.LoadAllAssetsAtPath(colPath).OfType<Sprite>().ToDictionary(s => s.name);
        var glows = AssetDatabase.LoadAllAssetsAtPath(glwPath).OfType<Sprite>().ToDictionary(s => s.name);
        var unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMat);
        int n = 0;
        foreach (var sd in def.sprites)
        {
            var go = new GameObject(sd.name);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprites[sd.name]; sr.sortingOrder = 5;
            if (sd.glow && glows.TryGetValue(sd.name + "_glow", out var gs))
            {
                var g = new GameObject("Glow"); g.transform.SetParent(go.transform, false);
                var gr = g.AddComponent<SpriteRenderer>(); gr.sprite = gs; gr.sortingOrder = 6; gr.sharedMaterial = unlit;
            }
            if (sd.lights != null)
                for (int i = 0; i < sd.lights.Length; i++)
                {
                    var L = sd.lights[i];
                    var lg = new GameObject("Light" + i); lg.transform.SetParent(go.transform, false);
                    lg.transform.localPosition = new Vector3(L.x / PPU, L.y / PPU, 0);
                    AddPointLight(lg, new Color(L.color[0] / 255f, L.color[1] / 255f, L.color[2] / 255f), GlowRadius(L.r));
                }
            if (collider) { var bc = go.AddComponent<BoxCollider2D>(); bc.size = new Vector2(sd.w / PPU, sd.h / PPU); }
            PrefabUtility.SaveAsPrefabAsset(go, $"{pf}/{sd.name}.prefab");
            Object.DestroyImmediate(go); n++;
        }
        AssetDatabase.SaveAssets();
        return $"{sheet}: sliced {def.sprites.Length}, prefabs {n} -> {pf}";
    }

    public static void AddPointLight(GameObject go, Color c, float radius, float intensity = 1.5f)
    {
        var l = go.AddComponent<Light2D>();
        var so = new SerializedObject(l);
        so.FindProperty("m_LightType").intValue = 3; // Point
        so.FindProperty("m_Color").colorValue = c;
        so.FindProperty("m_Intensity").floatValue = intensity;
        so.FindProperty("m_PointLightOuterRadius").floatValue = radius;
        so.FindProperty("m_PointLightInnerRadius").floatValue = 0f;
        so.FindProperty("m_FalloffIntensity").floatValue = 0.6f;
        so.FindProperty("m_NormalMapQuality").intValue = 1;   // Accurate — uses the normal maps
        so.FindProperty("m_NormalMapDistance").floatValue = 3f;
        var layers = so.FindProperty("m_ApplyToSortingLayers");
        var ids = SortingLayer.layers.Select(s => s.id).ToArray();
        layers.arraySize = ids.Length; for (int i = 0; i < ids.Length; i++) layers.GetArrayElementAtIndex(i).intValue = ids[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Light reach in world units: spreads across several tiles like the chest glow (2.5–5 tiles).</summary>
    public static float GlowRadius(float px) => Mathf.Clamp(px / PPU * 4f, 2.5f, 5f);

    static void Pixel(TextureImporter ti)
    {
        ti.filterMode = FilterMode.Point; ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false; ti.npotScale = TextureImporterNPOTScale.None; ti.alphaIsTransparency = true;
    }

    static void Slice(string path, SheetDef def, string suffix)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Multiple;
        ti.spritePixelsPerUnit = PPU; Pixel(ti);
        ti.SaveAndReimport();
        var factory = new SpriteDataProviderFactories(); factory.Init();
        var dp = factory.GetSpriteEditorDataProviderFromObject(ti); dp.InitSpriteEditorDataProvider();
        var old = dp.GetSpriteRects().ToDictionary(r => r.name);
        var rects = new List<SpriteRect>();
        foreach (var s in def.sprites)
        {
            string nm = s.name + suffix;
            var r = old.TryGetValue(nm, out var keep) ? keep : new SpriteRect { name = nm, spriteID = GUID.Generate() };
            r.rect = new Rect(s.x, s.y, s.w, s.h); r.alignment = SpriteAlignment.Center; r.pivot = new Vector2(.5f, .5f);
            rects.Add(r);
        }
        dp.SetSpriteRects(rects.ToArray());
        var names = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
        if (names != null) names.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
        dp.Apply();
        ti.SaveAndReimport();
    }
}
