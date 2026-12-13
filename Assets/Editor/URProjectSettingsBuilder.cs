using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [Tools > Unicorn Rogue > 0. PC 프로젝트 설정 적용]
///
/// PC(Windows/Mac) 기준 프로젝트 설정을 한 번에 맞춘다. 여러 번 실행해도 결과는 같다.
///   · 창: 기본 1920x1080, 전체화면(테두리 없는 창), Alt+Enter 전환 허용, 창 크기 조절 허용
///   · 다른 창을 눌러도 게임 계속 실행
///   · 모든 품질 단계에서 수직동기화(VSync) 켜기
///   · 빌드 씬 목록: MainMenu → CampaignMap → WaveBattle → BattleTest
///   · 에디터 Game 창: "1920x1080" 고정 해상도 추가 후 선택
/// </summary>
public static class URProjectSettingsBuilder
{
    public const int Width = 1920;
    public const int Height = 1080;
    private const string GameViewSizeLabel = "Unicorn Rogue 1920x1080";

    private static readonly string[] BuildScenes =
    {
        "Assets/Scenes/MainMenu.unity",
        "Assets/Scenes/CampaignMap.unity",
        "Assets/Scenes/WaveBattle.unity",
        "Assets/Scenes/BattleTest.unity",
    };

    [MenuItem("Tools/Unicorn Rogue/0. PC 프로젝트 설정 적용", priority = 1)]
    public static void Apply()
    {
        ApplyPlayerSettings();
        ApplyQualitySettings();
        ApplyBuildScenes();
        bool gameViewOk = ApplyGameViewSize();
        AssetDatabase.SaveAssets();

        Debug.Log("[URProjectSettingsBuilder] PC 설정 적용 완료 — 1920x1080, 전체화면(창 전환 가능), 백그라운드 실행, VSync"
                  + (gameViewOk ? ", Game 창 1920x1080" : " (Game 창 해상도는 직접 골라주세요: 1920x1080)"));
    }

    private static void ApplyPlayerSettings()
    {
        PlayerSettings.defaultScreenWidth = Width;
        PlayerSettings.defaultScreenHeight = Height;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultIsNativeResolution = true; // 전체화면은 모니터 해상도로 선명하게, 비율은 AspectRatioKeeper가 16:9로 유지
        PlayerSettings.resizableWindow = true;
        PlayerSettings.allowFullscreenSwitch = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.visibleInBackground = true;
        PlayerSettings.macRetinaSupport = true;
        PlayerSettings.forceSingleInstance = true;
    }

    private static void ApplyQualitySettings()
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
        if (assets == null || assets.Length == 0) return;
        var so = new SerializedObject(assets[0]);
        var levels = so.FindProperty("m_QualitySettings");
        if (levels == null) return;
        for (int i = 0; i < levels.arraySize; i++)
        {
            var v = levels.GetArrayElementAtIndex(i).FindPropertyRelative("vSyncCount");
            if (v != null) v.intValue = 1;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ApplyBuildScenes()
    {
        var list = new List<EditorBuildSettingsScene>();
        foreach (var path in BuildScenes)
            if (File.Exists(path)) list.Add(new EditorBuildSettingsScene(path, true));
        if (list.Count == 0)
        {
            Debug.LogWarning("[URProjectSettingsBuilder] BattleTest 씬이 아직 없어서 빌드 씬 목록은 그대로 둡니다. 4번 메뉴 실행 후 다시 실행하세요.");
            return;
        }
        EditorBuildSettings.scenes = list.ToArray();
    }

    // Game 창 해상도 목록은 Unity 공개 API가 없어서 내부 기능을 사용한다. 실패해도 다른 설정에는 영향 없음.
    private static bool ApplyGameViewSize()
    {
        try
        {
            var asm = typeof(Editor).Assembly;
            var sizesType = asm.GetType("UnityEditor.GameViewSizes");
            var sizeType = asm.GetType("UnityEditor.GameViewSize");
            var sizeKindType = asm.GetType("UnityEditor.GameViewSizeType");
            var gameViewType = asm.GetType("UnityEditor.GameView");
            var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes = singleton.GetProperty("instance").GetValue(null);
            var group = sizesType.GetProperty("currentGroup").GetValue(sizes);
            var groupType = group.GetType();

            int total = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
            var getSize = groupType.GetMethod("GetGameViewSize");
            var wProp = sizeType.GetProperty("width");
            var hProp = sizeType.GetProperty("height");
            var kindProp = sizeType.GetProperty("sizeType");
            object fixedKind = Enum.Parse(sizeKindType, "FixedResolution");

            int index = -1;
            for (int i = 0; i < total; i++)
            {
                var s = getSize.Invoke(group, new object[] { i });
                if ((int)wProp.GetValue(s) == Width && (int)hProp.GetValue(s) == Height
                    && kindProp.GetValue(s).Equals(fixedKind)) { index = i; break; }
            }
            if (index < 0)
            {
                var ctor = sizeType.GetConstructor(new[] { sizeKindType, typeof(int), typeof(int), typeof(string) });
                var newSize = ctor.Invoke(new object[] { fixedKind, Width, Height, GameViewSizeLabel });
                groupType.GetMethod("AddCustomSize").Invoke(group, new[] { newSize });
                sizesType.GetMethod("SaveToHDD")?.Invoke(sizes, null);
                index = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null) - 1;
            }

            var gameView = EditorWindow.GetWindow(gameViewType, false, null, false);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var selProp = gameViewType.GetProperty("selectedSizeIndex", flags);
            if (selProp != null) selProp.SetValue(gameView, index);
            else gameViewType.GetMethod("SizeSelectionCallback", flags)?.Invoke(gameView, new object[] { index, null });
            gameView.Repaint();
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[URProjectSettingsBuilder] Game 창 해상도 자동 설정 실패: " + e.Message);
            return false;
        }
    }
}
