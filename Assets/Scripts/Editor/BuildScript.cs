using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>WebGL과 Windows 빌드를 메뉴와 배치 모드에서 실행하는 빌드 스크립트입니다.</summary>
public static class BuildScript
{
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string WebGLOutput = "Build/WebGL";
    private const string WindowsOutput = "Build/Windows/LineDefense.exe";

    /// <summary>WebGL 플레이어를 Build/WebGL에 빌드합니다. 실패하면 배치 모드에서 종료 코드 1로 끝납니다.</summary>
    [MenuItem("Build/WebGL")]
    public static void BuildWebGL() => Build("WebGL", BuildTarget.WebGL, WebGLOutput);

    /// <summary>
    /// 1920x1080 Windows 실행 파일을 Build/Windows에 빌드합니다. 실패하면 배치 모드에서 종료 코드 1로 끝납니다.
    /// 편집기의 빌드 대상이 Windows로 바뀝니다.
    /// </summary>
    [MenuItem("Build/Windows (1920x1080)")]
    public static void BuildWindows() => Build("Windows", BuildTarget.StandaloneWindows64, WindowsOutput);

    private static void Build(string label, BuildTarget target, string output)
    {
        try
        {
            ConfigurePlayerSettings();
            string root = Path.GetDirectoryName(Application.dataPath);
            string location = Path.Combine(root, output);
            // Windows는 실행 파일 경로를, WebGL은 폴더 경로를 받음
            Directory.CreateDirectory(target == BuildTarget.WebGL ? location : Path.GetDirectoryName(location));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = location,
                target = target,
                options = BuildOptions.None,
            };
            // 콘텐츠 팩을 먼저 빌드해 StreamingAssets에 넣음. 플레이어 빌드 콜백 안에서 번들을 빌드하면 Unity가 멈춤
            var report = H.ContentsLoader.Editor.ContentsBuilder.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"{label} 빌드 실패: {report.summary.result}, 오류 {report.summary.totalErrors}개");
                Fail();
                return;
            }
            Debug.Log($"{label} 빌드 완료: {location} ({report.summary.totalSize} bytes)");
        }
        catch (Exception e)
        {
            Debug.LogError($"{label} 빌드 예외: {e}");
            Fail();
        }
    }

    private static void Fail()
    {
        if (Application.isBatchMode)
        {
            EditorApplication.Exit(1);
        }
    }

    private static void ConfigurePlayerSettings()
    {
        PlayerSettings.companyName = "BeautyfullCastle";
        PlayerSettings.productName = "요새 노선도";
        PlayerSettings.colorSpace = ColorSpace.Gamma;
        PlayerSettings.runInBackground = true;
        DisplaySettings.Apply();
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.decompressionFallback = false;
        PlayerSettings.WebGL.template = "PROJECT:Fullscreen";
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);
    }
}
