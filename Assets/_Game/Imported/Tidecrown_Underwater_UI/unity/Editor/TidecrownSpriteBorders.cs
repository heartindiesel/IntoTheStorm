// Tidecrown UI - applies sprite import settings and 9-slice borders from manifest.json.
// Put this file in any folder named "Editor" in your Unity project, then import (or reimport)
// the Tidecrown_Underwater_UI folder. Works for both 1x/ and 2x/.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class TidecrownSpriteBorders : AssetPostprocessor
{
    [System.Serializable] class Border { public int l, t, r, b; }
    [System.Serializable] class Entry { public string path; public bool sliced; public Border nine_slice_1x; public Border nine_slice_2x; }
    [System.Serializable] class Manifest { public List<Entry> sprites; }

    static readonly Dictionary<string, Dictionary<string, Entry>> Cache = new Dictionary<string, Dictionary<string, Entry>>();

    static Dictionary<string, Entry> Load(string manifestPath)
    {
        if (Cache.TryGetValue(manifestPath, out var map)) return map;
        map = new Dictionary<string, Entry>();
        if (File.Exists(manifestPath))
        {
            var m = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
            if (m != null && m.sprites != null)
                foreach (var e in m.sprites) map[e.path] = e;
        }
        Cache[manifestPath] = map;
        return map;
    }

    void OnPreprocessTexture()
    {
        string p = assetPath.Replace('\\', '/');
        string scale = p.Contains("/1x/") ? "1x" : (p.Contains("/2x/") ? "2x" : null);
        if (scale == null) return;
        int i = p.LastIndexOf("/" + scale + "/");
        string root = p.Substring(0, i);
        string rel = p.Substring(i + scale.Length + 2);
        var map = Load(root + "/manifest.json");
        if (!map.TryGetValue(rel, out var e)) return;

        var ti = (TextureImporter)assetImporter;
        if (rel.StartsWith("cursor/"))
        {
            // Cursors are textures for Cursor.SetCursor, not sprites: readable, uncompressed, no mips.
            ti.textureType = TextureImporterType.Cursor;
            ti.isReadable = true;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = TextureWrapMode.Clamp;
            return;
        }
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.filterMode = FilterMode.Bilinear;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.maxTextureSize = 8192;

        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteAlignment = (int)SpriteAlignment.Center;
        ti.SetTextureSettings(s);

        var b = scale == "1x" ? e.nine_slice_1x : e.nine_slice_2x;
        // Unity's border order is (left, bottom, right, top).
        ti.spriteBorder = (e.sliced && b != null) ? new Vector4(b.l, b.b, b.r, b.t) : Vector4.zero;
    }

    [MenuItem("Tools/Tidecrown/Reapply Sprite Borders")]
    static void Reapply()
    {
        Cache.Clear();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("Tidecrown_Underwater_UI/1x/") || path.Contains("Tidecrown_Underwater_UI/2x/"))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }
    }
}
