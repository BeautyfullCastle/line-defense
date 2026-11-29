using System;
using System.Collections.Generic;
using System.IO;
using LineDefense.Core;
using UnityEngine;

namespace LineDefense.View
{
    // 레벨툴의 파일 작업: 시트 내보내기와 기본 시트 반영
    public sealed partial class GameController
    {
        private void WireLevelTool()
        {
            _ui.Proto.OnNewGame = StartNewGame;
            _ui.Proto.OnToggleAuto = () => _auto = !_auto;
            _ui.Proto.IsAuto = () => _auto;
            _ui.Proto.OnTestCommand = command =>
            {
                command(_game);
                ProcessEvents();
            };
            _ui.Proto.OnImportSheet = PickBalance;
            _ui.Proto.OnExportSheet = ExportSheet;
            _ui.Proto.OnOverwriteDefaultSheet = OverwriteDefaultSheet;
        }

        private Dictionary<string, float> TunedValues(IEnumerable<string> keys)
        {
            var values = new Dictionary<string, float>();
            foreach (string key in keys)
            {
                values[key] = _tuner.Value(key);
            }

            return values;
        }

        // 지금 쓰는 시트(불러온 시트가 있으면 그것)를 복사해 고른 값만 바꿔 저장함
        private FileResult ExportSheet(List<string> keys, string presetName)
        {
            var source = BalanceStore.ActiveSheet(out string sourceName);
            if (source == null)
            {
                return new FileResult(false, "바탕이 될 밸런스 시트를 읽지 못했습니다.");
            }

            if (!BalanceSheet.TryWrite(source, TunedValues(keys), out var written, out string error))
            {
                return new FileResult(false, error);
            }

            var saved = BalanceFileSaver.Save(written.Bytes, BalanceFileSaver.FileName(presetName, DateTime.Now));
            if (!saved.Ok)
            {
                return saved;
            }

            string summary = $"{sourceName} 기준으로 {written.Written.Count}개 값을 바꿨습니다.";
            if (written.Skipped.Count > 0)
            {
                summary += $" 시트에 칸이 없어 빠진 값: {string.Join(", ", written.Skipped)}.";
            }

            return new FileResult(true, summary + "\n" + saved.Message, saved.Folder);
        }

        // 프로젝트의 기본 시트를 고쳐 씀. 에디터에서만 됨
        private FileResult OverwriteDefaultSheet(List<string> keys)
        {
            if (!BalanceFileSaver.CanOverwriteDefault)
            {
                return new FileResult(false, "기본 시트 반영은 Unity 편집기에서만 됩니다.");
            }

#if UNITY_EDITOR
            try
            {
                string path = BalanceFileSaver.DefaultSheetAsset;
                if (!BalanceSheet.TryWrite(File.ReadAllBytes(path), TunedValues(keys), out var written, out string error))
                {
                    return new FileResult(false, error);
                }

                File.WriteAllBytes(path, written.Bytes);
                UnityEditor.AssetDatabase.ImportAsset(path);
                _tuner.AcceptAsBaseline(written.Written);
                string message = $"기본 시트에 {written.Written.Count}개 값을 반영했습니다. 커밋은 따로 해 주세요.";
                if (written.Skipped.Count > 0)
                {
                    message += $" 빠진 값: {string.Join(", ", written.Skipped)}.";
                }

                if (BalanceStore.ImportedName != null)
                {
                    message += " 불러온 시트가 켜져 있어, 다시 실행하면 그 시트의 값이 기본 시트를 덮습니다.";
                }

                return new FileResult(true, message, Path.GetDirectoryName(Path.GetFullPath(path)));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return new FileResult(false, "기본 시트를 쓰지 못했습니다: " + e.Message);
            }
#else
            return new FileResult(false, "기본 시트 반영은 Unity 편집기에서만 됩니다.");
#endif
        }
    }
}
