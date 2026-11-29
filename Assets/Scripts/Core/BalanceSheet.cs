using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;

namespace LineDefense.Core
{
    /// <summary>밸런스 시트 파일에서 읽은 값입니다.</summary>
    public sealed class BalanceSheetData
    {
        /// <summary>값 시트들의 코드 상수 → 값입니다.</summary>
        public Dictionary<string, float> Values;

        /// <summary>이름처럼 글자를 담는 상수("_NAME"으로 끝남) → 글자입니다.</summary>
        public readonly Dictionary<string, string> Names = new Dictionary<string, string>();

        /// <summary>"보급 선택지" 시트의 ID → 행입니다. 시트가 없거나 읽지 못하면 null입니다.</summary>
        public Dictionary<string, SupplyRow> Supply;

        /// <summary>읽기는 됐지만 확인이 필요한 내용입니다(같은 ID가 두 번 있음 등).</summary>
        public readonly List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// 기획 밸런스 시트(xlsx, v2 형식)를 읽습니다. 값 시트의 "코드 상수"·"값" 표와 건물 업그레이드 표를,
    /// "보급 선택지" 시트에서 ID, 값, 등장 가중치, 최대 선택 횟수, 첫 등장 웨이브를 읽습니다.
    /// 머리글 이름으로 열을 찾으므로 열 순서가 바뀌어도 됩니다.
    /// </summary>
    public static partial class BalanceSheet
    {

        /// <summary>보급 선택지를 읽는 시트 이름입니다. 없으면 보급 선택지는 코드 기본 표를 씁니다.</summary>
        public const string SupplySheetName = "보급 선택지";

        /// <summary>밸런스 값을 읽는 시트 이름입니다. 첫 시트는 반드시 있어야 합니다.</summary>
        public static readonly string[] ValueSheetNames = { "공통", "마굿간·마차", "창고", "요새", "캐릭터", "포탈 구성", "몬스터 A", "몬스터 B", "몬스터 C" };

        private const string KeyHeader = "코드 상수", ValueHeader = "값";
        private const string StepHeader = "레벨당 변화", SideHeader = "부가 레벨당 변화", LevelHeader = "최대 레벨", CostHeader = "1레벨 비용", CostUpHeader = "레벨당 비용 증가";
        private const string IdHeader = "ID", WeightHeader = "등장 가중치", MaxHeader = "최대 선택 횟수", FirstHeader = "첫 등장 웨이브";

        private static readonly Regex s_keyPattern = new Regex("^[A-Z][A-Z0-9_]*$");

        /// <summary>xlsx 바이트를 읽습니다. 밸런스 값을 못 읽으면 false와 이유를 반환합니다.</summary>
        public static bool TryRead(byte[] xlsx, out BalanceSheetData data, out string error)
        {
            data = null;
            error = null;
            if (xlsx == null || xlsx.Length == 0)
            {
                error = "빈 파일입니다.";
                return false;
            }
            try
            {
                using (var archive = new ZipArchive(new MemoryStream(xlsx), ZipArchiveMode.Read))
                {
                    var book = new XlsxWorkbook(archive);
                    var sheetData = new BalanceSheetData { Values = new Dictionary<string, float>() };
                    foreach (string sheetName in ValueSheetNames)
                    {
                        var rows = book.Rows(sheetName, false);
                        if (rows == null)
                        {
                            // 첫 시트가 없으면 다른 형식의 파일로 봄
                            if (sheetName == ValueSheetNames[0])
                            {
                                error = sheetName + " 시트를 찾지 못했습니다.";
                                return false;
                            }

                            sheetData.Warnings.Add(sheetName + " 시트가 없어 그 값은 바꾸지 않습니다.");
                            continue;
                        }

                        int found = ExtractValues(rows, sheetData) + ExtractUpgrades(rows, sheetData);
                        if (found == 0)
                        {
                            error = Missing(sheetName, KeyHeader, ValueHeader);
                            return false;
                        }
                    }

                    var supplyRows = book.Rows(SupplySheetName, false);
                    if (supplyRows != null)
                    {
                        sheetData.Supply = ExtractSupply(supplyRows, sheetData.Warnings);
                    }

                    data = sheetData;
                    return true;
                }
            }
            catch (Exception e) when (e is InvalidDataException || e is XmlException || e is IOException)
            {
                error = "xlsx 파일을 읽지 못했습니다: " + e.Message;
                return false;
            }
        }

        /// <summary>
        /// 읽은 값을 balance에 덮어씁니다. 보급 선택지 행은 balance가 가진 행 위에 덮어씁니다.
        /// 결과에는 밸런스 값과 보급 선택지의 바뀐 값, 모르는 상수·ID, 경고가 들어갑니다.
        /// </summary>
        public static BalanceApplyResult ApplyTo(Balance balance, BalanceSheetData data)
        {
            var before = Supply.Build(balance.SupplyRows, out float growBefore);
            var result = balance.Apply(data.Values);
            ApplyNames(balance, data);
            if (data.Supply != null)
            {
                var merged = new Dictionary<string, SupplyRow>();
                if (balance.SupplyRows != null)
                {
                    foreach (var pair in balance.SupplyRows)
                    {
                        merged[pair.Key] = pair.Value;
                    }
                }

                foreach (var pair in data.Supply)
                {
                    merged[pair.Key] = pair.Value;
                }

                balance.SupplyRows = merged;
            }
            var after = Supply.Build(balance.SupplyRows, out float growAfter, result.Unknown);
            Supply.Diff(before, after, result.Changed);
            if (growBefore != growAfter)
            {
                result.Changed.Add((Supply.GoldGrowId, growBefore, growAfter));
            }

            result.Warnings.AddRange(data.Warnings);
            return result;
        }

        // 시트에 이름이 없는 종류는 지금 이름을 유지함
        private static void ApplyNames(Balance balance, BalanceSheetData data)
        {
            var names = (string[])balance.MonsterNames.Clone();
            for (int type = 0; type < PortalTypes.Count; type++)
            {
                if (data.Names.TryGetValue("MOB_" + PortalTypes.Letter(type) + "_NAME", out string name))
                {
                    names[type] = name;
                }
            }

            balance.MonsterNames = names;
        }

        // "코드 상수"·"값" 표를 읽고 읽은 개수를 돌려줌
        private static int ExtractValues(List<Dictionary<string, string>> rows, BalanceSheetData data)
        {
            var cols = FindColumns(rows, out int start, KeyHeader, ValueHeader);
            if (cols == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = start; i < rows.Count; i++)
            {
                // 계산값 행은 코드 상수 칸이 비어 있어 건너뜀
                if (!TryKey(rows[i], cols[KeyHeader], out string key))
                {
                    continue;
                }

                if (key.EndsWith("_NAME", StringComparison.Ordinal))
                {
                    if (rows[i].TryGetValue(cols[ValueHeader], out string name) && !data.Names.ContainsKey(key))
                    {
                        data.Names[key] = name;
                    }

                    continue;
                }

                float? value = Num(rows[i], cols[ValueHeader]);
                if (value != null)
                {
                    SetValue(data, key, value.Value);
                    count++;
                }
            }

            return count;
        }

        // 건물 업그레이드 표의 한 행(ID)을 ID_STEP, ID_SIDE, ID_MAX, ID_COST, ID_COSTUP 상수로 읽음
        private static int ExtractUpgrades(List<Dictionary<string, string>> rows, BalanceSheetData data)
        {
            var cols = FindColumns(rows, out int start, IdHeader, StepHeader, LevelHeader, CostHeader, CostUpHeader, SideHeader);
            if (cols == null)
            {
                return 0;
            }

            int count = 0;
            // 업그레이드 행은 머리글 바로 아래에 이어지고, ID가 아닌 행에서 끝남
            for (int i = start; i < rows.Count && TryKey(rows[i], cols[IdHeader], out string id); i++)
            {
                void Read(string header, string suffix)
                {
                    float? value = Num(rows[i], cols[header]);
                    if (value != null)
                    {
                        SetValue(data, id + suffix, value.Value);
                        count++;
                    }
                }

                Read(StepHeader, "_STEP");
                Read(LevelHeader, "_MAX");
                Read(CostHeader, "_COST");
                Read(CostUpHeader, "_COSTUP");
                Read(SideHeader, "_SIDE");
            }

            return count;
        }

        private static void SetValue(BalanceSheetData data, string key, float value)
        {
            if (data.Values.ContainsKey(key))
            {
                data.Warnings.Add("상수 " + key + "가 두 번 있습니다. 첫 값만 씁니다.");
                return;
            }

            data.Values[key] = value;
        }

        private static Dictionary<string, SupplyRow> ExtractSupply(List<Dictionary<string, string>> rows, List<string> warnings)
        {
            var cols = FindColumns(rows, out int start, IdHeader, ValueHeader, WeightHeader, MaxHeader, FirstHeader);
            if (cols == null)
            {
                warnings.Add(Missing(SupplySheetName, IdHeader, ValueHeader, WeightHeader, MaxHeader, FirstHeader) + " 보급 선택지는 기본 표를 씁니다.");
                return null;
            }
            var supply = new Dictionary<string, SupplyRow>();
            for (int i = start; i < rows.Count; i++)
            {
                // 구분 제목 행과 아래쪽 계산 표는 ID 칸이 비어 있거나 ID 모양이 아니라 건너뜀
                if (!TryKey(rows[i], cols[IdHeader], out string id))
                {
                    continue;
                }

                // 아래쪽 "목록에서 뺀 선택지" 표는 ID만 있고 값과 가중치가 없음
                if (Num(rows[i], cols[ValueHeader]) == null && Num(rows[i], cols[WeightHeader]) == null)
                {
                    continue;
                }

                if (supply.ContainsKey(id))
                {
                    warnings.Add(SupplySheetName + " 시트에 ID " + id + "가 두 번 있습니다. 첫 행만 씁니다.");
                    continue;
                }
                var row = rows[i];
                supply[id] = new SupplyRow
                {
                    Value = Num(row, cols[ValueHeader]),
                    Weight = Num(row, cols[WeightHeader]),
                    MaxPicks = Int(Num(row, cols[MaxHeader])),
                    FirstWave = Int(Num(row, cols[FirstHeader])),
                };
            }
            return supply;
        }

        // 머리글 이름이 모두 있는 첫 행을 찾아 머리글 → 열 문자를 돌려줌. "코드 상수 (프로토 연동)"처럼 뒤에 붙은 설명은 무시
        private static Dictionary<string, string> FindColumns(List<Dictionary<string, string>> rows, out int start, params string[] headers)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var found = new Dictionary<string, string>();
                foreach (var cell in rows[i])
                {
                    string header = Array.Find(headers, x => cell.Value == x || cell.Value.StartsWith(x + " ", StringComparison.Ordinal));
                    if (header != null && !found.ContainsKey(header))
                    {
                        found[header] = cell.Key;
                    }
                }
                start = i + 1;
                if (found.Count == headers.Length)
                {
                    return found;
                }
            }
            start = 0;
            return null;
        }

        private static string Missing(string sheet, params string[] headers) =>
            sheet + " 시트 머리글에서 " + string.Join(", ", headers) + " 열을 찾지 못했습니다.";

        private static bool TryKey(Dictionary<string, string> row, string column, out string key) =>
            row.TryGetValue(column, out key) && s_keyPattern.IsMatch(key);

        private static float? Num(Dictionary<string, string> row, string column) =>
            row.TryGetValue(column, out string raw) && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) ? parsed : (float?)null;

        private static int? Int(float? value) => value == null ? (int?)null : Game.RoundToInt(value.Value);
    }
}
