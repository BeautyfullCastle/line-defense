using UnityEditor;

/// <summary>
/// PC 기준 해상도 1920x1080을 맞춥니다. 플레이어 설정을 기본 해상도로 고정하고,
/// 편집기에서 플레이할 때 Game 뷰의 렌더 해상도도 같게 합니다.
/// </summary>
[InitializeOnLoad]
public static class DisplaySettings
{
    public const int Width = 1920, Height = 1080;

    static DisplaySettings()
    {
        EditorApplication.delayCall += Apply;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                ApplyGameView();
            }
        };
    }

    /// <summary>값이 다른 플레이어 설정만 바꿉니다.</summary>
    public static void Apply()
    {
        // 켜져 있으면 기본 해상도를 무시하고 모니터 해상도로 실행됨
        if (PlayerSettings.defaultIsNativeResolution)
        {
            PlayerSettings.defaultIsNativeResolution = false;
        }

        if (PlayerSettings.defaultScreenWidth != Width || PlayerSettings.defaultScreenHeight != Height)
        {
            PlayerSettings.defaultScreenWidth = Width;
            PlayerSettings.defaultScreenHeight = Height;
        }

        if (PlayerSettings.defaultWebScreenWidth != Width || PlayerSettings.defaultWebScreenHeight != Height)
        {
            PlayerSettings.defaultWebScreenWidth = Width;
            PlayerSettings.defaultWebScreenHeight = Height;
        }
    }

    private static void ApplyGameView()
    {
        if (!UnityEngine.Application.isBatchMode)
        {
            PlayModeWindow.SetCustomRenderingResolution(Width, Height, "PC 1920x1080");
        }
    }
}
