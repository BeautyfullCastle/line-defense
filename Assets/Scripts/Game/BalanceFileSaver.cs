using System;
using System.IO;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace LineDefense.View
{
    /// <summary>파일 작업 결과입니다.</summary>
    public readonly struct FileResult
    {
        public readonly bool Ok;
        public readonly string Message;
        /// <summary>저장한 폴더입니다. 열 수 있는 폴더가 없으면 null입니다.</summary>
        public readonly string Folder;

        public FileResult(bool ok, string message, string folder = null)
        {
            Ok = ok;
            Message = message;
            Folder = folder;
        }
    }

    /// <summary>
    /// 내보낸 xlsx를 저장합니다. 에디터는 저장 창을 열고, 웹 빌드는 브라우저로 내려받고,
    /// 그 밖의 빌드는 persistentDataPath의 BalanceExports 폴더에 씁니다.
    /// </summary>
    public static class BalanceFileSaver
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void BalanceDownloadFile(string fileName, string base64);
#endif

        /// <summary>에디터에서만 덮어쓸 수 있는 프로젝트의 기본 시트 경로입니다.</summary>
        public const string DefaultSheetAsset = "Assets/Game/Contents/Balance/BalanceSheet.bytes";

        public static bool CanOverwriteDefault =>
#if UNITY_EDITOR
            true;
#else
            false;
#endif

        /// <summary>안 이름과 시각으로 파일 이름을 만듭니다. 파일 이름에 못 쓰는 글자는 _로 바꿉니다.</summary>
        public static string FileName(string presetName, DateTime time)
        {
            string name = string.IsNullOrWhiteSpace(presetName) ? "시험값" : presetName.Trim();
            foreach (char invalid in "\\/:*?\"<>|")
            {
                name = name.Replace(invalid, '_');
            }

            return $"밸런스_{name}_{time:yyyyMMdd_HHmm}.xlsx";
        }

        public static FileResult Save(byte[] bytes, string fileName)
        {
            try
            {
#if UNITY_EDITOR
                string path = UnityEditor.EditorUtility.SaveFilePanel("밸런스 시트 내보내기", string.Empty, Path.GetFileNameWithoutExtension(fileName), "xlsx");
                if (string.IsNullOrEmpty(path))
                {
                    return new FileResult(false, "내보내기를 취소했습니다.");
                }

                File.WriteAllBytes(path, bytes);
                return new FileResult(true, "저장했습니다: " + path, Path.GetDirectoryName(path));
#elif UNITY_WEBGL
                BalanceDownloadFile(fileName, Convert.ToBase64String(bytes));
                return new FileResult(true, "브라우저 다운로드를 시작했습니다: " + fileName);
#else
                string folder = Path.Combine(Application.persistentDataPath, "BalanceExports");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, fileName);
                File.WriteAllBytes(path, bytes);
                return new FileResult(true, "저장했습니다: " + path, folder);
#endif
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return new FileResult(false, "파일을 저장하지 못했습니다: " + e.Message);
            }
        }
    }
}
