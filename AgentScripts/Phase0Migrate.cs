using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class Phase0Migrate
{
    private static readonly string[] UnityFolders =
    {
        "Assets/Data Sets/Companies",
        "Assets/Data Sets/News",
        "Assets/Data Sets/Sectors",
        "Assets/Data Sets/Other",
        "Assets/_Project/Art/Environment/Home_1BHK",
        "Assets/_Project/Art/Environment/Backyard",
        "Assets/_Project/Art/Environment/Furniture_Upgrades",
        "Assets/_Project/Art/Characters",
        "Assets/_Project/Art/UI/HUD/Sprites",
        "Assets/_Project/Art/UI/Workstation/Icons",
        "Assets/_Project/Art/UI/Workstation/Cursor",
        "Assets/_Project/Art/UI/Workstation/NewsBanners",
        "Assets/_Project/Art/OutingPhotos",
        "Assets/_Project/Art/Materials",
        "Assets/_Project/Art/Shaders",
        "Assets/_Project/Audio/Ambience",
        "Assets/_Project/Audio/Music",
        "Assets/_Project/Audio/SFX/Workstation",
        "Assets/_Project/Audio/SFX/UI",
        "Assets/_Project/Audio/SFX/Family",
        "Assets/_Project/Localization/UI_Workstation",
        "Assets/_Project/Localization/UI_Household",
        "Assets/_Project/Localization/Data_NewsAndCompanies",
        "Assets/_Project/Localization/Dialogue_Narrative",
        "Assets/_Project/Prefabs/Core",
        "Assets/_Project/Prefabs/Player",
        "Assets/_Project/Prefabs/Workstation",
        "Assets/_Project/Prefabs/Environment",
        "Assets/_Project/Prefabs/Characters",
        "Assets/_Project/Prefabs/UI",
        "Assets/_Project/Scenes",
        "Assets/_Project/Scripts/Core/Clock",
        "Assets/_Project/Scripts/Core/Market",
        "Assets/_Project/Scripts/Core/News",
        "Assets/_Project/Scripts/Core/Portfolio",
        "Assets/_Project/Scripts/Core/Household",
        "Assets/_Project/Scripts/Core/Persistence",
        "Assets/_Project/Scripts/Data",
        "Assets/_Project/Scripts/Runtime/Session",
        "Assets/_Project/Scripts/Runtime/Player",
        "Assets/_Project/Scripts/Runtime/Workstation/Cursor",
        "Assets/_Project/Scripts/Runtime/Workstation/Graph",
        "Assets/_Project/Scripts/Runtime/Workstation/Views",
        "Assets/_Project/Scripts/Runtime/Household",
        "Assets/_Project/Scripts/Runtime/Audio",
        "Assets/_Project/Scripts/Editor",
        "Assets/_Project/UI/PanelSettings",
        "Assets/_Project/UI/UXML",
        "Assets/_Project/UI/USS",
        "Assets/_Project/Tests/EditMode",
        "Assets/ThirdParty"
    };

    public static string CreateFoldersAndMigrate()
    {
        foreach (string folder in UnityFolders)
        {
            Directory.CreateDirectory(folder);
        }
        AssetDatabase.Refresh();

        var moved = new List<string>();
        var errors = new List<string>();

        // 1. Move HUD Sprites
        if (Directory.Exists("Assets/UI/HUD/Sprites"))
        {
            foreach (string file in Directory.GetFiles("Assets/UI/HUD/Sprites", "*.png"))
            {
                string src = file.Replace("\\", "/");
                string dst = "Assets/_Project/Art/UI/HUD/Sprites/" + Path.GetFileName(src);
                MoveSafe(src, dst, moved, errors);
            }
        }

        // 2. Move PlayerHUD.prefab
        MoveSafe("Assets/UI/HUD/PlayerHUD.prefab", "Assets/_Project/Prefabs/UI/PlayerHUD.prefab", moved, errors);

        // 3. Move Audio
        MoveSafe("Assets/Audio/UI/UI_Click.wav", "Assets/_Project/Audio/SFX/UI/UI_Click.wav", moved, errors);

        // 4. Move HUD Scripts -> Assets/_Project/Scripts/Runtime/Household/
        if (Directory.Exists("Assets/Scripts/UI/HUD"))
        {
            foreach (string file in Directory.GetFiles("Assets/Scripts/UI/HUD", "*.cs"))
            {
                string src = file.Replace("\\", "/");
                string dst = "Assets/_Project/Scripts/Runtime/Household/" + Path.GetFileName(src);
                MoveSafe(src, dst, moved, errors);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 5. Delete legacy folders ONLY if empty of non-.meta files
        DeleteIfEmpty("Assets/UI", moved);
        DeleteIfEmpty("Assets/Audio", moved);
        DeleteIfEmpty("Assets/Scripts", moved);

        AssetDatabase.Refresh();

        if (errors.Count > 0)
        {
            return "ERRORS:\n" + string.Join("\n", errors) + "\nMOVED:\n" + string.Join("\n", moved);
        }

        return $"OK: Created {UnityFolders.Length} folders, moved {moved.Count} items cleanly.";
    }

    public static string VerifyPrefabIntegrity()
    {
        string prefabPath = "Assets/_Project/Prefabs/UI/PlayerHUD.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) return "ERROR: Could not load " + prefabPath;

        int missingScripts = 0;
        int nullSprites = 0;
        var allTransforms = prefab.GetComponentsInChildren<Transform>(true);
        foreach (var t in allTransforms)
        {
            var comps = t.GetComponents<Component>();
            foreach (var c in comps)
            {
                if (c == null) missingScripts++;
            }

            var img = t.GetComponent<UnityEngine.UI.Image>();
            if (img != null && img.sprite == null && t.name != "Line")
            {
                nullSprites++;
            }
        }

        return $"PrefabOK: objects={allTransforms.Length}, missingScripts={missingScripts}, nullSprites={nullSprites}";
    }

    private static void MoveSafe(string src, string dst, List<string> moved, List<string> errors)
    {
        if (!File.Exists(src)) return;
        string err = AssetDatabase.MoveAsset(src, dst);
        if (string.IsNullOrEmpty(err))
        {
            moved.Add($"{src} -> {dst}");
        }
        else
        {
            errors.Add($"Move failed ({src} -> {dst}): {err}");
        }
    }

    private static void DeleteIfEmpty(string folder, List<string> log)
    {
        if (!Directory.Exists(folder)) return;
        var remaining = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
        foreach (var f in remaining)
        {
            if (!f.EndsWith(".meta"))
            {
                log.Add($"Kept non-empty folder {folder} (contains {f})");
                return;
            }
        }
        AssetDatabase.DeleteAsset(folder);
        log.Add($"Deleted empty legacy folder {folder}");
    }
}
