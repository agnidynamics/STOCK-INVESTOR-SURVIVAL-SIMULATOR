using System;
using System.Collections.Generic;
using System.Reflection;
using SISS.UI.HUD;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class InspectAndTestHud
{
    public static string CheckLayoutSizes()
    {
        Canvas.ForceUpdateCanvases();
        var results = new List<string>();
        var canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
        var es = UnityEngine.Object.FindObjectsByType<EventSystem>();
        results.Add($"Canvas={canvas.pixelRect.width}x{canvas.pixelRect.height}, ScaleFactor={canvas.scaleFactor:F3}, EventSystems={es.Length}");

        var bar = GameObject.Find("BottomHudBar")?.GetComponent<RectTransform>();
        if (bar != null)
        {
            results.Add($"BottomHudBar: {bar.rect.width:F1}x{bar.rect.height:F1}");
            for (int i = 0; i < bar.childCount; i++)
            {
                var child = bar.GetChild(i) as RectTransform;
                if (child != null)
                {
                    results.Add($"  {child.name}: {child.rect.width:F1}x{child.rect.height:F1}");
                }
            }
        }

        var sub = GameObject.Find("SubtitleStrip")?.GetComponent<RectTransform>();
        if (sub != null)
        {
            results.Add($"SubtitleStrip: {sub.rect.width:F1}x{sub.rect.height:F1}");
        }

        return string.Join("\n", results);
    }

    public static string SetGameViewResolution(int width, int height, string label)
    {
        var gvType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        var gv = EditorWindow.GetWindow(gvType);
        if (gv == null) return "ERROR: GameView window not found";

        var sizesType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizes");
        var singletonBase = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
        var instanceProp = singletonBase.GetProperty("instance", BindingFlags.Public | BindingFlags.Static);
        var sizesInstance = instanceProp.GetValue(null);

        var currentGroupProp = sizesType.GetProperty("currentGroup", BindingFlags.Public | BindingFlags.Instance);
        var group = currentGroupProp.GetValue(sizesInstance);

        var getTotalCount = group.GetType().GetMethod("GetTotalCount");
        var getGameViewSize = group.GetType().GetMethod("GetGameViewSize");
        int count = (int)getTotalCount.Invoke(group, null);

        int foundIdx = -1;
        for (int i = 0; i < count; i++)
        {
            var sz = getGameViewSize.Invoke(group, new object[] { i });
            int w = (int)sz.GetType().GetProperty("width").GetValue(sz);
            int h = (int)sz.GetType().GetProperty("height").GetValue(sz);
            if (w == width && h == height)
            {
                foundIdx = i;
                break;
            }
        }

        if (foundIdx < 0)
        {
            var gvSizeType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSize");
            var gvSizeTypeEnum = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizeType");
            var fixedRes = Enum.Parse(gvSizeTypeEnum, "FixedResolution");
            var newSize = Activator.CreateInstance(gvSizeType, fixedRes, width, height, label);
            group.GetType().GetMethod("AddCustomSize").Invoke(group, new object[] { newSize });
            foundIdx = (int)getTotalCount.Invoke(group, null) - 1;
        }

        var prop = gvType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        prop.SetValue(gv, foundIdx);
        gv.Repaint();
        Canvas.ForceUpdateCanvases();

        return $"OK: Set GameView to {width}x{height} (index {foundIdx})";
    }

    public static string TestInteractions(bool openMood, int tabIndex)
    {
        var hud = UnityEngine.Object.FindAnyObjectByType<PlayerHudController>();
        if (hud == null) return "ERROR: PlayerHudController not found";

        var moodPopup = UnityEngine.Object.FindAnyObjectByType<FamilyMoodPopupView>();
        if (moodPopup != null)
        {
            moodPopup.SetOpen(openMood, true);
        }

        hud.SetActiveNavTab((HudNavTab)tabIndex);
        return $"OK: moodOpen={openMood}, activeTab={(HudNavTab)tabIndex}";
    }

    public static string VerifyButtonWiring()
    {
        var hud = UnityEngine.Object.FindAnyObjectByType<PlayerHudController>();
        if (hud == null) return "ERROR: PlayerHudController not found";

        var moodBtn = GameObject.Find("MoodPillButton")?.GetComponent<Button>();
        var homeBtn = GameObject.Find("HomeNavButton")?.GetComponent<Button>();
        var shopBtn = GameObject.Find("ShopNavButton")?.GetComponent<Button>();
        var sleepBtn = GameObject.Find("SleepNavButton")?.GetComponent<Button>();
        var moodPopup = UnityEngine.Object.FindAnyObjectByType<FamilyMoodPopupView>();

        if (moodBtn == null || homeBtn == null || shopBtn == null || sleepBtn == null || moodPopup == null)
            return "ERROR: Missing button or popup reference";

        bool beforeOpen = moodPopup.IsOpen;
        moodBtn.onClick.Invoke();
        bool afterOpen = moodPopup.IsOpen;
        moodBtn.onClick.Invoke(); // restore

        shopBtn.onClick.Invoke();
        var afterShop = hud.ActiveTab;
        sleepBtn.onClick.Invoke();
        var afterSleep = hud.ActiveTab;
        homeBtn.onClick.Invoke();
        var afterHome = hud.ActiveTab;

        return $"OK: moodToggle=({beforeOpen}->{afterOpen}), nav=({afterShop},{afterSleep},{afterHome})";
    }

    public static string VerifyAudio()
    {
        var hud = UnityEngine.Object.FindAnyObjectByType<PlayerHudController>();
        if (hud == null) return "ERROR: PlayerHudController not found";

        var src = hud.GetComponent<AudioSource>();
        var so = new SerializedObject(hud);
        var wiredSource = so.FindProperty("sfxAudioSource").objectReferenceValue as AudioSource;
        var wiredClip = so.FindProperty("buttonClickClip").objectReferenceValue as AudioClip;
        var listeners = UnityEngine.Object.FindObjectsByType<AudioListener>();

        return $"AudioSource={(src != null)}, wiredSource={(wiredSource == src)}, spatialBlend={(src != null ? src.spatialBlend : -1f)}, playOnAwake={(src != null && src.playOnAwake)}, clip={(wiredClip != null ? wiredClip.name : "null")}, length={(wiredClip != null ? wiredClip.length : 0f):F3}s, freq={(wiredClip != null ? wiredClip.frequency : 0)}Hz, channels={(wiredClip != null ? wiredClip.channels : 0)}, loadType={(wiredClip != null ? wiredClip.loadType.ToString() : "none")}, listeners={listeners.Length}";
    }
}
