using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace LineDefense.Core
{
    /// <summary>시트를 고쳐 쓴 결과입니다.</summary>
    public sealed class BalanceSheetWriteResult
    {
        public byte[] Bytes;

        /// <summary>값을 넣은 상수입니다.</summary>
        public readonly List<string> Written = new List<string>();

        /// <summary>시트에 칸이 없거나 수식 칸이라 넣지 못한 상수입니다.</summary>
        public readonly List<string> Skipped = new List<string>();
    }

    public static partial class BalanceSheet
    {
        private static readonly string[] s_upgradeHeaders = { IdHeader, StepHeader, LevelHeader, CostHeader, CostUpHeader, SideHeader };
        private static readonly (string Header, string Suffix)[] s_upgradeColumns =
        {
            (StepHeader, "_STEP"), (LevelHeader, "_MAX"), (CostHeader, "_COST"), (CostUpHeader, "_COSTUP"), (SideHeader, "_SIDE"),
        };

        /// <summary>
        /// xlsx를 복사해 값 시트의 해당 상수 칸만 바꿉니다. 서식, 설명, 수식, 다른 시트는 그대로 둡니다.
        /// 쓴 파일을 다시 읽어 값이 맞는지 확인하고, 파일을 읽지 못하거나 확인에 실패하면 false입니다.
        /// 계산 표의 저장된 값은 Excel이 파일을 열 때 다시 계산합니다.
        /// </summary>
        public static bool TryWrite(byte[] xlsx, IReadOnlyDictionary<string, float> changes, out BalanceSheetWriteResult result, out string error)
        {
            result = null;
            if (!TryRead(xlsx, out _, out error))
            {
                return false;
            }

            try
            {
                var written = new BalanceSheetWriteResult();
                var stream = new MemoryStream();
                stream.Write(xlsx, 0, xlsx.Length);
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, true))
                {
                    var book = new XlsxWorkbook(archive);
                    // 읽을 때처럼 먼저 나온 칸만 씀
                    var found = new HashSet<string>();
                    var edited = new Dictionary<string, XmlDocument>();
                    foreach (string sheetName in ValueSheetNames)
                    {
                        string path = book.SheetPath(sheetName);
                        if (path == null)
                        {
                            continue;
                        }

                        var rows = book.Rows(sheetName, false);
                        var (document, cells) = book.Elements(path);
                        foreach (var (key, row, column) in Locate(rows))
                        {
                            if (!found.Add(key) || !changes.TryGetValue(key, out float value))
                            {
                                continue;
                            }

                            if (cells[row].TryGetValue(column, out var cell) && SetNumber(cell, value))
                            {
                                written.Written.Add(key);
                                edited[path] = document;
                            }
                            else
                            {
                                written.Skipped.Add(key);
                            }
                        }
                    }

                    foreach (string key in changes.Keys)
                    {
                        if (!found.Contains(key))
                        {
                            written.Skipped.Add(key);
                        }
                    }

                    foreach (var pair in edited)
                    {
                        archive.GetEntry(pair.Key).Delete();
                        using (var entryStream = archive.CreateEntry(pair.Key).Open())
                        using (var writer = XmlWriter.Create(entryStream, new XmlWriterSettings { Encoding = new UTF8Encoding(false) }))
                        {
                            pair.Value.Save(writer);
                        }
                    }
                }

                written.Bytes = stream.ToArray();
                if (!TryRead(written.Bytes, out var check, out error))
                {
                    return false;
                }

                foreach (string key in written.Written)
                {
                    if (!check.Values.TryGetValue(key, out float read) || Math.Abs(read - changes[key]) > 1e-4f)
                    {
                        error = "내보낸 파일을 다시 읽으니 " + key + " 값이 다릅니다.";
                        return false;
                    }
                }

                result = written;
                return true;
            }
            catch (Exception e) when (e is InvalidDataException || e is XmlException || e is IOException)
            {
                error = "xlsx 파일을 쓰지 못했습니다: " + e.Message;
                return false;
            }
        }

        // 값이 들어 있는 칸의 (상수, 행 순번, 열). ExtractValues, ExtractUpgrades와 같은 규칙으로 찾음
        private static IEnumerable<(string Key, int Row, string Column)> Locate(List<Dictionary<string, string>> rows)
        {
            var columns = FindColumns(rows, out int start, KeyHeader, ValueHeader);
            if (columns != null)
            {
                for (int i = start; i < rows.Count; i++)
                {
                    if (TryKey(rows[i], columns[KeyHeader], out string key) && Num(rows[i], columns[ValueHeader]) != null)
                    {
                        yield return (key, i, columns[ValueHeader]);
                    }
                }
            }

            var upgrades = FindColumns(rows, out int first, s_upgradeHeaders);
            if (upgrades == null)
            {
                yield break;
            }

            for (int i = first; i < rows.Count && TryKey(rows[i], upgrades[IdHeader], out string id); i++)
            {
                foreach (var (header, suffix) in s_upgradeColumns)
                {
                    if (Num(rows[i], upgrades[header]) != null)
                    {
                        yield return (id + suffix, i, upgrades[header]);
                    }
                }
            }
        }

        // 수식 칸은 덮어쓰면 기획 시트의 계산이 끊기므로 건드리지 않음
        private static bool SetNumber(XmlElement cell, float value)
        {
            foreach (XmlNode child in cell.ChildNodes)
            {
                if (child.LocalName == "f")
                {
                    return false;
                }
            }

            cell.RemoveAttribute("t");
            while (cell.FirstChild != null)
            {
                cell.RemoveChild(cell.FirstChild);
            }

            var number = cell.OwnerDocument.CreateElement(cell.Prefix, "v", cell.NamespaceURI);
            number.InnerText = Math.Round((double)value, 4).ToString("0.####", CultureInfo.InvariantCulture);
            cell.AppendChild(number);
            return true;
        }
    }
}
